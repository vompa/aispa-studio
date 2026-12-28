using System.Net;
using System.Security.Cryptography;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Abschluss von „Spa einrichten“ im Einzelplatz (ADR 0104, Nachtrag T-430): Schlüssel notieren oder „Später“, danach der Assistent.</summary>
public sealed partial class ViewTests
{
    /// <summary>Rot, wenn nach der Einrichtung im Einzelplatz sofort der Assistent aufgeht oder die Shell hinter der Maske bedienbar bleibt.</summary>
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Nach_Spa_einrichten_steht_im_Einzelplatz_der_Abschluss_ueber_der_gesperrten_Shell(string theme)
    {
        var stub = Api()
            .On("GET /api/auth/me", null, HttpStatusCode.Unauthorized)
            .On("GET /api/system/modules", StandaloneModules)
            .On("GET /api/auth/standalone/setup", new StandaloneSetupState(true))
            .OnSignIn("POST /api/auth/standalone/setup", TestData.Owner());
        return Render(theme, "einrichten-abschluss", async (window, main) =>
        {
            await main.StartAsync();
            var login = Assert.IsType<LoginViewModel>(main.Content);
            login.SpaName = "Spa am See";
            login.LocationName = "Wien";
            login.OwnerName = "Eva Huber";
            login.UserName = "eva";
            login.Password = login.NewPasswordRepeat = "seeblick-2026";
            await login.CompleteSetupCommand.ExecuteAsync(null);
            await Pump(Settling);

            var shell = Assert.IsType<ShellViewModel>(main.Content);
            Assert.Null(shell.SetupWizard);
            Assert.Equal("„Spa am See“ ist angelegt", shell.SetupDone!.Title);
            Assert.Same(Named<Button>(window, "NoteKeyButton"), window.FocusManager?.GetFocusedElement());
            Assert.False(Named<ListBox>(window, "NavList").IsEffectivelyEnabled);
            Assert.False(Named<ContentControl>(window, "PageHost").IsEffectivelyEnabled);
            var done = window.GetVisualDescendants().OfType<SetupDoneView>().Single();
            Assert.Equal(window.Width, done.Bounds.Width);

            // Tab bleibt in der Maske, auch über den letzten Knopf hinaus.
            for (var i = 0; i < 4; i++)
            {
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
                Assert.True(done.IsVisualAncestorOf((Control)window.FocusManager!.GetFocusedElement()!));
            }

            return shell;
        }, stub, local: new SampleLocal());
    }

    /// <summary>Rot, wenn ein gezeigter Schlüssel unbestätigt verschwinden kann oder „Notiert“ nicht zum Assistenten führt.</summary>
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Abschluss_zeigt_den_Schluessel_bis_er_notiert_ist_und_oeffnet_dann_den_Assistenten(string theme) => Render(theme, "einrichten-abschluss-notiert", async (window, main) =>
    {
        var shell = await SetupDoneShell(main);
        await Pump(Settling);
        // Doppelklick und danach zweimal Enter: der Schlüssel bleibt stehen.
        var noteKey = Named<Button>(window, "NoteKeyButton");
        var spot = noteKey.TranslatePoint(new Point(noteKey.Bounds.Width / 2, noteKey.Bounds.Height / 2), window)!.Value;
        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(spot, MouseButton.Left);
            window.MouseUp(spot, MouseButton.Left);
            await Pump();
        }

        await Pump(Settling);
        Assert.False(shell.SetupDone!.IsKeyNoted);

        var key = Named<SelectableTextBlock>(window, "RecoveryKeyText");
        Assert.Equal("K7QM-2XRT-H9PW-4CNE-YB3D-ZF6A", key.Text);
        Assert.Same(key, window.FocusManager?.GetFocusedElement());

        // Dasselbe genau auf dem Häkchen: der zweite Klick setzt es nicht zurück und nicht neu.
        var check = Named<CheckBox>(window, "KeyNotedCheck");
        var box = check.TranslatePoint(new Point(8, check.Bounds.Height / 2), window)!.Value;
        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(box, MouseButton.Left);
            window.MouseUp(box, MouseButton.Left);
        }

        Assert.True(check.IsChecked);
        check.IsChecked = false;
        key.Focus();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.True(shell.Backup!.HasNewCode);
        Assert.False(Named<Button>(window, "ContinueButton").IsEffectivelyEnabled);

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.NotNull(shell.SetupDone);
        SaveFrame(window, "einrichten-abschluss-schluessel", theme);

        Named<CheckBox>(window, "KeyNotedCheck").IsChecked = true;
        Assert.True(Named<Button>(window, "ContinueButton").IsEffectivelyEnabled);
        Named<Button>(window, "ContinueButton").Command!.Execute(null);
        await Pump(Settling);
        Assert.Null(shell.SetupDone);
        Assert.NotNull(shell.SetupWizard);
        Assert.False(shell.Backup.HasNewCode);
        Assert.True(Named<ListBox>(window, "NavList").IsEffectivelyEnabled);
        return shell;
    }, local: new SampleLocal());

    /// <summary>Rot, wenn ein Fehler beim Erzeugen still bleibt, „Später“ dann nicht weiterführt oder der Hinweis zur Sicherung verschwindet.</summary>
    [Fact]
    public Task Abschluss_nennt_den_Fehler_und_Esc_fuehrt_ohne_Schluessel_zum_Assistenten() => Render("hell", "einrichten-abschluss-spaeter", async (window, main) =>
    {
        var shell = await SetupDoneShell(main);
        await Pump(Settling);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await Pump(Settling);
        var done = window.GetVisualDescendants().OfType<SetupDoneView>().Single();
        Assert.Contains(done.GetVisualDescendants().OfType<InfoBar>(), b => b.IsEffectivelyVisible && b.Message == "Kein Zugriff auf den Ordner.");
        SaveFrame(window, "einrichten-abschluss-fehler", "hell");

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);
        Assert.Null(shell.SetupDone);
        Assert.NotNull(shell.SetupWizard);
        Assert.True(shell.Backup!.HasReminder);
        return shell;
    }, local: new SampleLocal { KeyFailure = new CryptographicException("Kein Zugriff auf den Ordner.") });

    private static async Task<ShellViewModel> SetupDoneShell(MainViewModel main)
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.FinishSetupAsync("Spa am See", Task.CompletedTask);
        return shell;
    }
}
