using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Sperre der App (Design-Brief 5.37, T-472) am echten Fenster: Auslöser, PIN-Abfrage, Abschirmung und Schnellwechsel.</summary>
public sealed partial class ViewTests
{
    private const string VerifyPin = "POST /api/auth/pin/verify";

    /// <summary>Kürzel der App, die während der Sperre nichts auslösen dürfen.</summary>
    private static readonly (PhysicalKey Key, RawInputModifiers Modifiers)[] KeysOfTheApp =
    [
        (PhysicalKey.N, RawInputModifiers.Control), (PhysicalKey.F, RawInputModifiers.Control), (PhysicalKey.Space, RawInputModifiers.Control),
        (PhysicalKey.F1, RawInputModifiers.None), (PhysicalKey.F6, RawInputModifiers.None), (PhysicalKey.ArrowRight, RawInputModifiers.None),
        (PhysicalKey.N, RawInputModifiers.None),
    ];

    private static CurrentUser OwnerWithPin() => Owner() with { HasPin = true, PinLength = 6 };

    private static StubApi LockApi() => Api().On("GET /api/auth/me", OwnerWithPin()).On(VerifyPin, null, HttpStatusCode.NoContent);

    private static async Task LockByKeyAsync(Window window)
    {
        Press(window, PhysicalKey.L, RawInputModifiers.Control);
        await Pump(Settling);
    }

    /// <summary>Was auf dem PC liegen bleibt, wenn die App schließt.</summary>
    private sealed class SavedOnThisPc
    {
        public SavedOnThisPc() => SignIn.Save("test-session");

        public MemorySessionStore SignIn { get; } = new();

        public MemorySessionStore Lock { get; } = new();

        private MemoryOfflineStore Offline { get; } = new();

        /// <summary>Die App frisch geöffnet, noch vor <see cref="MainViewModel.StartAsync"/>.</summary>
        public MainViewModel NewApp(StubApi stub, TimeProvider? clock = null)
        {
            var time = clock ?? new SampleTime();
            return new(stub.Client(new OfflineCache(Offline, time), SignIn), time: time) { LockStore = Lock };
        }

        public (Window Window, MainViewModel Main) OpenApp(StubApi stub, TimeProvider? clock = null)
        {
            var main = NewApp(stub, clock);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };
            window.Show();
            return (window, main);
        }
    }

    /// <summary>Alle Namen, die ein Screenreader im Fenster findet.</summary>
    private static List<string> SpokenNames(AutomationPeer peer) => [peer.GetName(), .. peer.GetChildren().SelectMany(SpokenNames)];

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Sperre_per_Taste_und_Knopf_behaelt_Eingabe_und_Fokus_und_die_letzte_Ziffer_gibt_die_App_frei(string theme)
    {
        var stub = LockApi();
        return Render(theme, "sperre-frei", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            calendar.HandleKey(Key.K, KeyModifiers.Control);
            await Pump(Settling);
            var box = Named<TextBox>(window, "RequestBox");
            box.Focus();
            window.KeyTextInput("heute ab 17 Uhr");

            await LockByKeyAsync(window);
            Assert.True(main.Lock?.IsLocked);
            Assert.True(Named<Button>(window, "LockCover").IsEffectivelyVisible);
            Assert.False(box.IsEffectivelyVisible);
            SaveShot(window, "sperre-bild", theme);

            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.Same(VisiblePinBox(window), Focused(window));
            SaveShot(window, "sperre-pin", theme);
            window.KeyTextInput("12345");
            await Pump();
            Assert.True(main.Lock?.IsLocked);
            window.KeyTextInput("6");
            await Pump(Settling);
            Assert.Null(main.Lock);
            Assert.Same(box, Focused(window));

            // Der Knopf in der Leiste nimmt den Fokus an sich; zurück geht er trotzdem ins Feld. Eine Ziffer auf dem Sperrbild ist die erste der PIN.
            ClickCenter(window, Named<Button>(window, "LockButton"));
            await Pump(Settling);
            Assert.True(main.Lock?.IsLocked);
            window.KeyTextInput("6");
            window.KeyTextInput("54321");
            await Pump(Settling);
            Assert.Null(main.Lock);
            Assert.Equal(["{\"pin\":\"123456\"}", "{\"pin\":\"654321\"}"], stub.Calls.Where(c => c.Route == VerifyPin).Select(c => c.Body));
            Assert.Same(box, Focused(window));
            Assert.Equal("heute ab 17 Uhr", box.Text);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Sperre_bleibt_bei_falscher_und_gesperrter_PIN_und_endet_bei_abgelaufener_Anmeldung_auf_der_Anmeldeseite()
    {
        var stub = LockApi().On(VerifyPin, null, HttpStatusCode.Unauthorized);
        return Render("hell", "sperre-falsch", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            await Pump();
            await LockByKeyAsync(window);
            Press(window, PhysicalKey.Enter);

            window.KeyTextInput("999999");
            await Pump(Settling);
            var pin = VisiblePinBox(window);
            Assert.Equal((true, "", FieldMessageKind.Error, (IInputElement?)pin), (main.Lock?.IsLocked, pin.Text ?? "", FrameOf(pin).MessageKind, Focused(window)));

            stub.On(VerifyPin, new { title = "Gesperrt.", detail = "Zu viele Fehlversuche." }, HttpStatusCode.Locked);
            window.KeyTextInput("999999");
            await Pump(Settling);
            Assert.True(main.Lock?.IsLocked);
            // Ohne Restzeit vom Server bleibt das Feld bedienbar; einen Passkey gibt es an der Sperre nicht.
            Assert.Equal((UiText.T("controls.pinEntry.lockedUnknown"), false), (FrameOf(pin).Message, pin.IsReadOnly));

            // Dieselbe Antwort 401, aber die Anmeldung selbst gilt nicht mehr: Mit der PIN käme hier niemand mehr weiter.
            stub.On(VerifyPin, null, HttpStatusCode.Unauthorized).On("GET /api/auth/me", null, HttpStatusCode.Unauthorized);
            window.KeyTextInput("123456");
            await Pump(Settling);
            Assert.IsType<LoginViewModel>(main.Content);
            Assert.Null(main.Lock);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Sperre_laesst_keine_Taste_und_keinen_Klick_durch_und_Bedienungshilfen_finden_dahinter_nichts() => Render("hell", "sperre-dicht", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        await Pump();
        var guest = SpaSample.Selected.CustomerName;
        var peer = ControlAutomationPeer.CreatePeerForElement(window);
        _ = main.DialogHost.AskAsync(DeleteRequest);
        await Pump(Settling);
        var open = SpokenNames(peer);
        Assert.Contains(open, n => n.Contains(guest, StringComparison.Ordinal));
        Assert.Contains(open, n => n.Contains(DeleteRequest.Title, StringComparison.Ordinal));

        await LockByKeyAsync(window);
        Assert.True(main.Lock?.IsLocked);
        var locked = SpokenNames(peer);
        Assert.DoesNotContain(locked, n => n.Contains(guest, StringComparison.Ordinal) || n.Contains(DeleteRequest.Title, StringComparison.Ordinal) || n == "Kalender");
        Assert.Contains(locked, n => n.Contains("Katrin Aigner", StringComparison.Ordinal));
        Assert.Contains(UiText.T("shell.lock.unlock"), locked);

        var day = calendar.Date;
        for (var round = 0; round < 2; round++)
        {
            foreach (var (key, modifiers) in KeysOfTheApp)
            {
                if (round == 1)
                {
                    window.FocusManager!.Focus(null);
                }

                Press(window, key, modifiers);
            }

            await Pump();
        }

        Assert.Equal((day, false, false, false, true), (calendar.Date, calendar.HasPanel, calendar.ShowKeyHelp, shell.Companion.IsOpen, main.DialogHost.HasDialog));

        // Ein Buchstabe ohne Umschalttaste gehört nur der Personenwahl: Auf Sperrbild und PIN-Abfrage bleibt er ohne Wirkung.
        Press(window, PhysicalKey.N);
        Assert.Equal(LockStage.Cover, main.Lock?.Stage);

        // Esc in der PIN-Abfrage führt zum Sperrbild zurück und beantwortet nicht den Dialog dahinter.
        ClickCenter(window, window);
        await Pump();
        Press(window, PhysicalKey.N);
        await Pump();
        Assert.Equal((LockStage.Pin, "", false), (main.Lock?.Stage, main.Lock?.PinEntry.Pin, calendar.HasPanel));
        VisiblePinBox(window).Focus();
        window.KeyTextInput("12");
        Press(window, PhysicalKey.Escape);
        Press(window, PhysicalKey.Escape);
        await Pump();
        Assert.Equal((LockStage.Cover, true), (main.Lock?.Stage, main.DialogHost.HasDialog));
        return calendar;
    }, LockApi());

    [Fact]
    public Task Sperre_haelt_offene_und_spaeter_aufgehende_Karten_zu_und_zeigt_sie_nach_dem_Entsperren_wieder() => Render("hell", "sperre-karten", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        await Pump();
        var dayPlan = window.GetVisualDescendants().OfType<Popup>().Single(p => p.Child is Border { Name: "DayPlanPrintCard" });
        var hits = window.GetVisualDescendants().OfType<Popup>().Single(p => p.PlacementTarget is SearchField { Name: "SearchBox" });
        calendar.OpenDayPlanPrintCommand.Execute(null);
        await Pump(Settling);
        Assert.True(dayPlan.IsOpen);

        await LockByKeyAsync(window);
        // Die Suche war beim Sperren noch unterwegs; ihre Treffer kommen erst jetzt.
        await calendar.SearchAsync("mül");
        await Pump(Settling);
        Assert.True(calendar.HasSearchHits);
        Assert.Equal((false, false), (dayPlan.IsOpen, hits.IsOpen));

        window.KeyTextInput("1");
        window.KeyTextInput("23456");
        await Pump(Settling);
        Assert.Null(main.Lock);
        Assert.Equal((true, true, true), (dayPlan.IsOpen, calendar.HasSearchHits, hits.IsOpen));

        // Was hinter der Sperre endet, kommt nicht zurück.
        await LockByKeyAsync(window);
        calendar.DayPlanPrint!.CloseCommand.Execute(null);
        window.KeyTextInput("1");
        window.KeyTextInput("23456");
        await Pump(Settling);
        Assert.Null(main.Lock);
        Assert.Equal((false, true), (dayPlan.IsOpen, hits.IsOpen));
        return calendar;
    }, LockApi());

    [Fact]
    public Task Sperre_ohne_PIN_fragt_nach_einer_neuen_und_sperrt_nach_dem_Speichern_aber_nie_ohne_Verbindung()
    {
        var stub = Api().On("PUT /api/auth/pin", null, HttpStatusCode.NoContent);
        return Render("hell", "sperre-ohne-pin", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            var shell = Assert.IsType<ShellViewModel>(main.Content);
            await Pump();
            stub.Down = true;
            await shell.CheckConnectionCommand.ExecuteAsync(null);
            await LockByKeyAsync(window);
            Assert.Null(main.Lock);
            Assert.NotNull(shell.Toast);

            stub.Down = false;
            await shell.CheckConnectionCommand.ExecuteAsync(null);
            await LockByKeyAsync(window);
            Assert.Equal((LockStage.SetPin, false), (main.Lock?.Stage, main.Lock?.IsLocked));
            SaveShot(window, "sperre-pin-festlegen", "hell");

            // Abweichende Wiederholung: Fehler am zweiten Feld, nichts gesendet, nicht gesperrt.
            window.KeyTextInput("471113");
            Named<PinField>(window, "LockPinRepeat").Focus();
            window.KeyTextInput("471114");
            ClickCenter(window, Named<Button>(window, "LockSetPin"));
            await Pump(Settling);
            Assert.Equal(LockStage.SetPin, main.Lock?.Stage);
            Assert.Same(Named<PinField>(window, "LockPinRepeat"), Focused(window));
            Assert.DoesNotContain(stub.Calls, c => c.Route == "PUT /api/auth/pin");

            window.KeyTextInput("471113");
            ClickCenter(window, Named<Button>(window, "LockSetPin"));
            await Pump(Settling);
            Assert.True(main.Lock?.IsLocked);
            Assert.True(shell.HasPin);
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Sperre_am_Empfangsgeraet_meldet_eine_andere_Person_ueber_den_Schnellwechsel_an()
    {
        const string QuickSwitch = "POST /api/auth/quick-switch";
        List<QuickSwitchPerson> people = [new("u1", "Katrin Aigner", StaffRole.Owner, 6), new("u2", "Rita Steiner", StaffRole.Reception, 4)];
        var stub = LockApi().OnDeviceCheck(QuickSwitchTests.Device, people).On(QuickSwitch, null, HttpStatusCode.Unauthorized);
        return Render("hell", "sperre-andere-person", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            var shell = main.Content;
            await Pump();
            await LockByKeyAsync(window);
            Press(window, PhysicalKey.Enter);
            await Pump();
            ClickCenter(window, Named<Button>(window, "LockOther"));
            await Pump(Settling);
            ClickCenter(window, PersonTile(window, "Rita Steiner"));
            await Pump(Settling);

            // Falsche PIN der anderen Person: Die Arbeit der gesperrten bleibt, wie sie ist.
            window.KeyTextInput("9999");
            await Pump(Settling);
            SaveShot(window, "sperre-andere-person-falsche-pin", "hell");
            Assert.Equal((shell, true), (main.Content, main.Lock?.IsLocked));

            stub.OnSignIn(QuickSwitch, Reception()).On("GET /api/auth/me", Reception());
            window.KeyTextInput("1234");
            await Pump(Settling);
            Assert.Null(main.Lock);
            Assert.Equal("Rita Steiner", Assert.IsType<ShellViewModel>(main.Content).User.DisplayName);
            Assert.True(main.CanShowContent);
            Assert.DoesNotContain(stub.Calls, c => c.Route == "POST /api/auth/logout");
            return calendar;
        }, stub);
    }

    [Fact]
    public Task Sperre_uebersteht_den_Neustart_und_erst_nach_dem_Entsperren_startet_die_App_frei() => Session.Dispatch(async () =>
    {
        var stub = LockApi();
        var pc = new SavedOnThisPc();
        var (window, main) = pc.OpenApp(stub);
        await SignedInCalendar(main);
        await Pump();
        await LockByKeyAsync(window);
        Assert.True(main.IsLocked);
        window.Close();

        (window, main) = pc.OpenApp(stub);
        bool? lockedWhenWorkspaceAppears = null;
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Content) && main.Content is ShellViewModel)
            {
                lockedWhenWorkspaceAppears ??= main.IsLocked;
            }
        };
        var calendar = await SignedInCalendar(main);
        await Pump(Settling);
        Assert.True(lockedWhenWorkspaceAppears);
        Assert.False(Named<Panel>(window, "AppSurface").IsEffectivelyVisible);
        Assert.Same(Named<Button>(window, "LockCover"), Focused(window));
        Press(window, PhysicalKey.N, RawInputModifiers.Control);
        await Pump();
        Assert.False(calendar.HasPanel);

        window.KeyTextInput("1");
        window.KeyTextInput("23456");
        await Pump(Settling);
        Assert.False(main.IsLocked);
        Assert.True(Named<Panel>(window, "AppSurface").IsEffectivelyVisible);
        window.Close();

        (window, main) = pc.OpenApp(stub);
        await SignedInCalendar(main);
        await Pump();
        Assert.Null(main.Lock);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_bleibt_beim_Start_ohne_Verbindung_nennt_den_Grund_und_laesst_das_Abmelden_zu() => Session.Dispatch(async () =>
    {
        // Der gemerkte Stand der Person kennt ihre PIN noch nicht: Der Dialog „PIN festlegen“ ließe sich abbrechen, deshalb darf er hier nicht kommen.
        var stub = Api();
        var pc = new SavedOnThisPc();
        await SignedInCalendar(pc.NewApp(stub));
        pc.Lock.Save(Owner().Id);
        stub.Down = true;

        var (window, main) = pc.OpenApp(stub);
        await main.StartAsync();
        await Pump(Settling);
        Assert.IsType<ShellViewModel>(main.Content);
        Assert.Equal(LockStage.Cover, main.Lock?.Stage);
        Assert.True(Named<TextBlock>(window, "LockOffline").IsEffectivelyVisible);

        Press(window, PhysicalKey.Enter);
        await Pump();
        ClickCenter(window, Named<Button>(window, "LockSignOut"));
        await Pump(Settling);
        Assert.IsNotType<ShellViewModel>(main.Content);
        Assert.Equal((null, null), (pc.SignIn.Load(), pc.Lock.Load()));
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_ueberdauert_einen_Fehler_des_Servers_beim_Start_und_gilt_nicht_fuer_eine_andere_Person() => Session.Dispatch(async () =>
    {
        var pc = new SavedOnThisPc();
        pc.Lock.Save(Owner().Id);

        // Der Server scheitert an der Anmeldung, sie gilt aber weiter: Der nächste Start darf nicht frei sein.
        await pc.NewApp(LockApi().On("GET /api/auth/me", null, HttpStatusCode.InternalServerError)).StartAsync();
        var again = pc.NewApp(LockApi());
        await again.StartAsync();
        Assert.True(again.IsLocked);

        var other = pc.NewApp(LockApi().On("GET /api/auth/me", Reception()));
        await other.StartAsync();
        Assert.IsType<ShellViewModel>(other.Content);
        Assert.Equal((null, null), (other.Lock, pc.Lock.Load()));
        return true;
    }, CancellationToken.None);
}
