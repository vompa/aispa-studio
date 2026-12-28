using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Das gemeinsame PIN-Feld (Design-Brief 5.16, T-472), allein und in den Ansichten.</summary>
public sealed partial class ViewTests
{
    private static TextBox VisiblePinBox(Window window) =>
        window.GetVisualDescendants().OfType<TextBox>().Single(b => b.PasswordChar != default && b.IsEffectivelyVisible);

    private static FormField FrameOf(Control field) => field.GetVisualAncestors().OfType<FormField>().First();

    [Fact]
    public Task PIN_Feld_nimmt_nur_Ziffern_und_schickt_bei_bekannter_Laenge_nach_der_letzten_genau_einmal_sonst_erst_mit_Enter_ab() => Session.Dispatch(async () =>
    {
        var sent = new List<string?>();
        PinField field = null!;
        field = new PinField { SubmitCommand = new RelayCommand(() => sent.Add(field.Text)), ExpectedLength = 4 };
        var byDefaultButton = 0;
        var window = await ShowAsync("hell", field, new Button { IsDefault = true, Command = new RelayCommand(() => byDefaultButton++) });
        field.Focus();

        window.KeyTextInput("1a2");
        window.KeyTextInput(" x");
        Assert.Equal(("12", 0), (field.Text, sent.Count));

        // Eingefügt zählt wie getippt: Trennzeichen fallen weg, bevor die Länge begrenzt wird; weitere Ziffern im vollen Feld schicken nicht noch einmal ab.
        field.Text = "";
        await window.Clipboard!.SetTextAsync("12-34 5");
        field.Paste();
        await Pump();
        window.KeyTextInput("6");
        Assert.Equal("1234", field.Text);
        Assert.Equal(["1234"], sent);

        // Von außen geleert (abgelehnte PIN): Esc holt die alte PIN nicht zurück, der Fokus bleibt.
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(2, sent.Count);
        field.Text = "";
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Equal("", field.Text ?? "");
        Assert.Same(field, Focused(window));

        // Zu kurz für die bekannte Länge: Enter schickt nicht ab, auch nicht über den Standardknopf der Maske; der Server zählte es als Fehlversuch.
        sent.Clear();
        field.ExpectedLength = 6;
        window.KeyTextInput("12345");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(("12345", 0, 0), (field.Text, sent.Count, byDefaultButton));
        window.KeyTextInput("6");
        Assert.Equal(["123456"], sent);
        field.Text = "";

        // Länge unbekannt (PIN von früher): bis 8 Ziffern, erst Enter schickt ab, und nicht unter 4 Ziffern.
        sent.Clear();
        field.ExpectedLength = null;
        window.KeyTextInput("123");
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyTextInput("456789");
        Assert.Equal(("12345678", 0), (field.Text, sent.Count));
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.Equal(["12345678"], sent);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task PIN_Feld_zeigt_die_Ziffern_nur_solange_das_Auge_gedrueckt_ist_und_nennt_sie_nie_dem_Screenreader() => Session.Dispatch(async () =>
    {
        var field = new PinField { Text = "4711" };
        var window = await ShowAsync("hell", field, new Button { Content = "Danach" });
        var eye = Assert.Single(field.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible);
        string? Spoken() => ControlAutomationPeer.CreatePeerForElement(field).GetProvider<IValueProvider>()?.Value;
        var hidden = (field.RevealPassword, field.PasswordChar != default, Spoken());

        // Maus: gedrückt zeigt, losgelassen verbirgt; danach tippt man im Feld weiter.
        var at = eye.TranslatePoint(new Point(eye.Bounds.Width / 2, eye.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        var pressed = (field.RevealPassword, Spoken());
        window.MouseUp(at, MouseButton.Left);
        var released = (field.RevealPassword, Focused(window));

        // Tastatur: das Auge kommt in der Tab-Folge nach dem Feld, die Leertaste zeigt, solange sie gedrückt ist.
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        var afterTab = Focused(window);
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        var spaceDown = field.RevealPassword;
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        var spaceUp = field.RevealPassword;
        window.Close();

        Assert.Equal((false, true, "••••"), hidden);
        Assert.Equal((true, "••••"), pressed);
        Assert.Equal((false, (IInputElement)field), released);
        Assert.Same(eye, afterTab);
        Assert.Equal((true, false), (spaceDown, spaceUp));
        Assert.False(HasUnreadableName(eye, out _));
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Empfangsgeraet_meldet_nach_der_letzten_Ziffer_an_und_zeigt_eine_falsche_PIN_am_geleerten_Feld() => Session.Dispatch(async () =>
    {
        List<QuickSwitchPerson> people = [new("u1", "Rita", StaffRole.Reception, 4), new("u2", "Nina Kovač", StaffRole.Reception, 6)];
        var stub = new StubApi()
            .On("GET /api/system/status", new SystemStatus("0.9.0", "Production", DateTimeOffset.UtcNow))
            .OnDeviceCheck(QuickSwitchTests.Device, people)
            .On("POST /api/auth/quick-switch", null, HttpStatusCode.Unauthorized);
        CurrentUser? signedIn = null;
        var login = new LoginViewModel(stub.Client(), user =>
        {
            signedIn = user;
            return Task.CompletedTask;
        })
        { JoinPoll = TimeSpan.Zero, StartupPoll = TimeSpan.Zero };
        await login.LoadAsync();
        var window = await Show(new LoginView { DataContext = login });
        ClickCenter(window, PersonTile(window, "Rita"));
        await Pump(Settling);

        // Die Wahl der Person setzt den Fokus ins PIN-Feld; die vierte Ziffer schickt ab.
        window.KeyTextInput("9999");
        await Pump(Settling);
        var pin = VisiblePinBox(window);
        var frame = FrameOf(pin);
        Assert.Equal(("", FieldMessageKind.Error, (IInputElement?)pin, (string?)null), (pin.Text ?? "", frame.MessageKind, Focused(window), login.Error));
        Assert.Contains("PIN falsch", frame.Message, StringComparison.Ordinal);
        Assert.Null(signedIn);

        stub.OnSignIn("POST /api/auth/quick-switch", TestData.Reception());
        window.KeyTextInput("1234");
        await Pump(Settling);
        window.Close();

        Assert.NotNull(signedIn);
        Assert.Equal(2, stub.Calls.Count(c => c.Route == "POST /api/auth/quick-switch"));
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Kassa_Rabattfreigabe_uebernimmt_nach_der_letzten_Ziffer_und_leert_das_Feld_bei_abgelehnter_PIN()
    {
        var route = $"PUT /api/pos/bills/{SpaSample.BillId}/lines/{SpaSample.TreatmentLineId}/discount";
        var stub = Api()
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On($"GET /api/pos/approvers?locationId={SpaSample.LocationId}", new List<QuickSwitchPerson> { new("u-leitung", "Maria Leitner", StaffRole.Manager, 6) })
            .On(route, new { detail = "Name oder PIN der Freigabe stimmt nicht." }, HttpStatusCode.Forbidden);
        return Render("hell", "kassa-rabatt-pin", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            await Pump();
            pos.EditDiscountCommand.Execute(pos.Lines[0]);
            pos.DiscountInput = "25";
            for (var i = 0; i < 50 && pos.Approver is null; i++)
            {
                await Pump();
            }

            await Pump(Settling);
            Assert.True(pos.NeedsApproval);
            var pin = VisiblePinBox(window);
            await TypeInto(window, pin, "11111");
            Assert.DoesNotContain(stub.Calls, c => c.Route == route);
            window.KeyTextInput("1");
            await Pump(Settling);

            var call = Assert.Single(stub.Calls, c => c.Route == route);
            Assert.Contains("\"pin\":\"111111\"", call.Body, StringComparison.Ordinal);
            Assert.Equal(("", (IInputElement?)pin, (string?)null), (pin.Text ?? "", Focused(window), pos.Error));
            Assert.Equal("Name oder PIN der Freigabe stimmt nicht.", FrameOf(pin).Message);
            return shell;
        }, stub);
    }
}
