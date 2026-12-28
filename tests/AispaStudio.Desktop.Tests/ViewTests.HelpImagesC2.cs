using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Handbuchbilder zu Anfragen, Anmeldung, Kalender, Kassa, Standorte, Behandlungen, Hygiene, Netz, Team und Kunden; die Bilder entstehen nur mit AISPA_SCREENSHOTS.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Anfragen_Absage_zeigt_Termin_stornieren_und_Erledigt_ohne_Termin_und_Antwort()
    {
        var found = Guid.NewGuid();
        var mail = SpaSample.InboxMail() with
        {
            Subject = "Termin absagen",
            Body = "Liebes Spa-Team,\n\nleider muss ich meinen Termin am Donnerstag um 17 Uhr absagen.\n\nViele Grüße\nClaudia Haider",
            Summary = "Absage: Hot-Stone-Massage Do. 22.10. um 17 Uhr",
            ReplySubject = "Re: Termin absagen",
            ReplyBody = "Liebe Frau Haider,\n\nwir haben Ihre Absage erhalten und Ihren Termin am Donnerstag um 17:00 storniert.\n\nHerzliche Grüße\nIhr Spa-Team Wien Innere Stadt",
            Status = InboundMailStatus.NeedsReview,
            Kind = InboundMailKind.Cancellation,
            Proposals = [],
            AppointmentId = found,
            CanRepropose = false,
            CanCancelAppointment = true,
            Note = "Gast möchte absagen. Nächster Termin: Hot-Stone-Massage am 22.10.2026 um 17:00 Uhr, Wien.",
        };
        var summary = SpaSample.Inbox()[0] with { Subject = mail.Subject, Status = mail.Status, Kind = mail.Kind, Summary = mail.Summary };
        var api = Api()
            .On("GET /api/inbox", new List<InboundMailSummary>([summary, .. SpaSample.Inbox().Skip(1)]))
            .On($"GET /api/inbox/{SpaSample.InboxMailId}", mail)
            .On($"GET /api/inbox/{SpaSample.InboxMailId}/cancellable-appointments", new List<InboxAppointmentOption>
            {
                new(found, SpaSample.At(17), "Hot-Stone-Massage", "Wien", "Europe/Vienna", true),
            });
        return Render("hell", "anfragen-absage-gesamt", async (window, main) =>
        {
            var (shell, _) = await OpenInboxMail(main);
            ButtonWithText(window, "Termin stornieren").BringIntoView();
            await Pump(Settling);
            Assert.True(ButtonWithText(window, "Termin stornieren").IsEffectivelyVisible);
            SaveShot(window, "anfragen-absage-stornieren", "hell");
            Named<Button>(window, "DismissButton").BringIntoView();
            await Pump(Settling);
            Assert.True(Named<Button>(window, "DismissButton").IsEffectivelyVisible);
            SaveShot(window, "anfragen-erledigen", "hell");
            return shell.Inbox;
        }, api);
    }

    [Fact]
    public Task Anmeldung_Profilmenue_zeigt_Name_Rolle_PIN_und_Abmelden() => Render("hell", "anmeldung-profilmenue", async (window, main) =>
    {
        await SignedInCalendar(main);
        await Pump(Settling);
        var shell = (ShellViewModel)main.Content!;
        var profile = window.GetVisualDescendants().OfType<Button>().First(b => b.Flyout is not null && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == shell.Initials && t.IsEffectivelyVisible));
        ClickCenter(window, profile);
        await Pump(Settling);
        Assert.True(profile.Flyout!.IsOpen);
        var menu = (Control)((Flyout)profile.Flyout!).Content!;
        Assert.False(menu.GetVisualDescendants().OfType<StackPanel>().First(p => p.Name == "PinPanel").IsVisible);
        SaveShot(window, "anmeldung-abmelden", "hell");
        ClickCenter(window, menu.GetVisualDescendants().OfType<ToggleButton>().First(t => t.Name == "PinRow"));
        await Pump(Settling);
        await TypeInto(window, menu.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "PinBox"), "482913");
        await TypeInto(window, menu.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "PinRepeatBox"), "482913");
        await Pump(Settling);
        SaveShot(window, "anmeldung-pin-festlegen", "hell");
        return shell;
    });

    [Fact]
    public Task Anmeldung_Einzelplatz_Passwort_vergessen_zeigt_das_Formular_mit_Wiederherstellungsschluessel() => Session.Dispatch(async () =>
    {
        // Wie LoginIn(„Wiederherstellung“), aber als Betriebsumgebung: ohne die Testkonto-Fläche der Entwicklung.
        var stub = new StubApi()
            .On("GET /api/system/status", new SystemStatus("0.9.0", "Production", DateTimeOffset.UtcNow))
            .On("GET /api/system/modules", StandaloneModules)
            .On("GET /api/auth/standalone/setup", new StandaloneSetupState(false))
            .OnSignIn("POST /api/auth/standalone/login", StartPasswordUser());
        var local = new SampleLocal();
        var login = new LoginViewModel(stub.Client(), _ => Task.CompletedTask)
        {
            Restore = new RestoreViewModel(local, () => Task.CompletedTask),
            Join = new JoinViewModel(local, () => Task.CompletedTask),
            JoinPoll = TimeSpan.Zero,
            StartupPoll = TimeSpan.Zero,
        };
        await login.LoadAsync();
        login.ToggleRecoveryCommand.Execute(null);
        var window = await Show(new LoginView { DataContext = login });
        window.Height = 900;
        await Pump(Settling);
        Assert.False(login.HasTestAccounts);
        Assert.True(login.ShowRecovery);
        Assert.True(window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Passwort setzen und anmelden").IsEffectivelyVisible);
        SaveShot(window, "anmeldung-passwort-vergessen", "hell");
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Kassa_Offene_Rechnung_zeigt_den_Knopf_Parken() => Render("hell", "kassa-rechnung-parken-gesamt", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        await Pump(Settling);
        var page = window.GetVisualDescendants().OfType<PosView>().First();
        var park = page.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Parken");
        park.BringIntoView();
        await Pump(Settling);
        Assert.True(park.IsEffectivelyVisible);
        SaveShot(window, "kassa-rechnung-parken", "hell");
        return shell.Pos;
    }, Api().On($"POST /api/locations/{SpaSample.LocationId}/calendar-request", SpaSample.CalendarRequest()));

    [Fact]
    public Task Hygiene_Raum_mit_Haken_zeigt_Tagesstart_abnehmen() => Render("hell", "hygiene-abnehmen-gesamt", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.HygieneTab);
        var approve = window.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == "Tagesstart abnehmen");
        approve.BringIntoView();
        await Pump(Settling);
        Assert.True(approve.IsEffectivelyVisible);
        SaveShot(window, "hygiene-abnehmen", "hell");
        return shell.AdminPage;
    }, ReportsApi().On(ReportSample.RoomStartRoute, ReportSample.RoomStart(RoomStartState.Checked, done: true)));
}
