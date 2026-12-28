using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Hinweis in der Storno-Rückfrage (L3): Liegt die Absage nach Ablauf der Stornofrist, nennt die Rückfrage Frist und Gebühr laut Regel des Standorts
/// und belegt den Grund mit „Kurzfristig an der Rezeption storniert“ vor; außerhalb der Frist oder ohne Regel bleibt alles wie bisher.
/// </summary>
public sealed class AppointmentCancelNoticeTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    /// <summary>Montag 07:00 Ortszeit; der Termin um 10:00 steht bevor.</summary>
    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(7);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static async Task<(AppointmentViewModel Panel, FakeDialogs Dialogs)> OpenAsync(CardRequestOffer offer, CurrentUser? user = null, DepositStaffDto? deposit = null, StubApi? stub = null)
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var api = (stub ?? new StubApi())
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(appointment))
            .On($"GET /api/appointments/{appointment.Id}/card-guarantee/offer", offer);
        if (deposit is not null)
        {
            api.On($"GET /api/appointments/{appointment.Id}/deposit", deposit);
        }

        var dialogs = new FakeDialogs();
        var vm = new CalendarViewModel(api.Client(), user ?? TestData.Reception(), null, new FixedTime()) { Dialogs = dialogs };
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.OpenAppointment(appointment);
        var panel = vm.Selected!;
        await panel.Loads;
        return (panel, dialogs);
    }

    /// <summary>Angebot des Servers: Frist 24 Stunden vor dem Termin um 10:00, also Sonntag 10:00 und damit schon vorbei.</summary>
    private static CardRequestOffer Offer(int feePercent, int deadlineHoursBefore = 24) =>
        new(false, 39.50m, "EUR", feePercent, "Für den Gast ist keine E-Mail-Adresse hinterlegt.", TestData.At(10).AddHours(-deadlineHoursBefore));

    [Fact]
    public async Task Innerhalb_der_Frist_nennt_die_Rueckfrage_Frist_und_Gebuehr_und_belegt_den_Grund_vor()
    {
        var (panel, dialogs) = await OpenAsync(Offer(50));

        await panel.AskCancelCommand.ExecuteAsync(null);

        var request = Assert.Single(dialogs.Asked);
        Assert.Equal("Absage nach Ablauf der Stornofrist (28.02. 10:00). Laut Regel fallen 50 % Ausfallgebühr an; belasten können Inhaberin, Managerin oder Standortleitung.", request.Notice);
        Assert.Equal("Kurzfristig an der Rezeption storniert", request.InputText);
        Assert.Equal("Termin stornieren?", request.Title);
        dialogs.AssertRules();
    }

    [Fact]
    public async Task Mit_Kassenaufsicht_nennt_der_Hinweis_den_Weg_zum_Belasten()
    {
        var (panel, dialogs) = await OpenAsync(Offer(50), TestData.Owner());

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.EndsWith("Laut Regel fallen 50 % Ausfallgebühr an. Belasten unter „Ausfallgebühr belasten …“ nach dem Stornieren.", Assert.Single(dialogs.Asked).Notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Innerhalb_der_Frist_ohne_Gebuehr_nennt_die_Rueckfrage_nur_die_Frist()
    {
        var (panel, dialogs) = await OpenAsync(Offer(0));

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Equal("Absage nach Ablauf der Stornofrist (28.02. 10:00).", Assert.Single(dialogs.Asked).Notice);
    }

    [Fact]
    public async Task Ausserhalb_der_Frist_gibt_es_keine_Zeile_und_den_gewohnten_Grund()
    {
        var (panel, dialogs) = await OpenAsync(Offer(50, deadlineHoursBefore: 1));

        await panel.AskCancelCommand.ExecuteAsync(null);

        var request = Assert.Single(dialogs.Asked);
        Assert.Null(request.Notice);
        Assert.Equal("An der Rezeption storniert", request.InputText);
    }

    private static DepositStaffDto Deposit(OnlineDepositStatus status, bool voided = false) =>
        new(Guid.NewGuid(), status, 30m, "EUR", 30, TestData.At(8), TestData.At(8), null, false, null, false, voided, null, null, null);

    [Theory]
    [InlineData(OnlineDepositStatus.Paid)]
    [InlineData(OnlineDepositStatus.Receipted)]
    public async Task Mit_bezahlter_Anzahlung_kuendigt_die_Rueckfrage_die_Frage_an_wer_absagt(OnlineDepositStatus status)
    {
        var (panel, dialogs) = await OpenAsync(Offer(50, deadlineHoursBefore: 1), deposit: Deposit(status));

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Equal("Die Anzahlung von 30,00 € ist bezahlt. Als Nächstes fragt AISPA Studio, wer absagt.", Assert.Single(dialogs.Asked).Notice);
    }

    [Fact]
    public async Task Innerhalb_der_Frist_und_mit_Anzahlung_stehen_beide_Saetze_untereinander()
    {
        var (panel, dialogs) = await OpenAsync(Offer(0), deposit: Deposit(OnlineDepositStatus.Receipted));

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Equal("Absage nach Ablauf der Stornofrist (28.02. 10:00).\nDie Anzahlung von 30,00 € ist bezahlt. Als Nächstes fragt AISPA Studio, wer absagt.", Assert.Single(dialogs.Asked).Notice);
    }

    [Theory]
    [InlineData(OnlineDepositStatus.Pending, false)]
    [InlineData(OnlineDepositStatus.Failed, false)]
    [InlineData(OnlineDepositStatus.Refunded, false)]
    [InlineData(OnlineDepositStatus.Receipted, true)]
    public async Task Ohne_bezahlte_Anzahlung_keine_Zeile_dazu(OnlineDepositStatus status, bool voided)
    {
        var (panel, dialogs) = await OpenAsync(Offer(50, deadlineHoursBefore: 1), deposit: Deposit(status, voided));

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Null(Assert.Single(dialogs.Asked).Notice);
    }

    [Fact]
    public async Task Bei_bezahlter_Anzahlung_fragt_die_App_wer_absagt_und_sendet_die_Wahl_Spa()
    {
        var stub = new StubApi();
        var (panel, dialogs) = await OpenAsync(Offer(50, deadlineHoursBefore: 1), deposit: Deposit(OnlineDepositStatus.Receipted), stub: stub);
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Alternative);

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Equal(2, dialogs.Asked.Count);
        var who = dialogs.Asked[1];
        Assert.Equal(("Wer sagt ab?", "Gast sagt ab", "Spa sagt ab"), (who.Title, who.ConfirmText, who.AlternativeText));
        Assert.Contains("Sie geht selbst an den Gast zurück, ohne Gebühr.", who.Message, StringComparison.Ordinal);
        var sent = Assert.Single(stub.Calls, c => c.Route.EndsWith("/cancel", StringComparison.Ordinal));
        Assert.Contains("\"byBusiness\":true", sent.Body, StringComparison.Ordinal);
        dialogs.AssertRules();
    }

    [Fact]
    public async Task Ganz_ohne_Anzahlung_bleibt_die_Rueckfrage_wie_sie_war()
    {
        var (panel, dialogs) = await OpenAsync(Offer(50, deadlineHoursBefore: 1));

        await panel.AskCancelCommand.ExecuteAsync(null);

        Assert.Null(Assert.Single(dialogs.Asked).Notice);
    }

    [Fact]
    public async Task Bei_einer_Serie_nennt_die_Rueckfrage_die_Anzahlungen_der_folgenden_Termine()
    {
        var appointment = TestData.Appointment(10, TestData.Anna) with { SeriesId = Guid.NewGuid() };
        var stub = new StubApi().On($"GET /api/appointments/{appointment.Id}/series/following-deposits", new PaidDepositSummary(2, 60m, "EUR"));
        var dialogs = new FakeDialogs();
        var panel = new AppointmentViewModel(stub.Client(), appointment, "Anna", "Lotus", Vienna, true, true, _ => Task.CompletedTask, () => { },
            seriesChanged: _ => Task.CompletedTask)
        {
            Dialogs = dialogs,
        };

        await panel.AskCancelAsync();
        stub.On($"GET /api/appointments/{appointment.Id}/series/following-deposits", null, System.Net.HttpStatusCode.InternalServerError);
        await panel.AskCancelAsync();

        // Am geöffneten Termin ist nichts angezahlt, an zwei folgenden schon.
        Assert.Equal("Bei „Diesen und alle folgenden“: 2 Anzahlungen (zusammen 60,00 €) sind bezahlt und werden nicht erstattet. "
            + "Zurückgeben geht danach am jeweiligen stornierten Termin mit „Anzahlung retournieren“ (Inhaber und Manager).", dialogs.Asked[0].Notice);
        Assert.Equal("Ob Anzahlungen bezahlt sind, ließ sich nicht laden. Beim Stornieren mehrerer Termine werden sie nicht erstattet.", dialogs.Asked[1].Notice);
    }

    private static AppointmentViewModel BarePanel(StubApi stub, AppointmentDto appointment, FakeDialogs dialogs, Func<Guid?> shown) =>
        new AppointmentViewModel(stub.Client(), appointment, "Anna", "Lotus", Vienna, true, true, _ => Task.CompletedTask, () => { })
        {
            Dialogs = dialogs,
            ShownAppointment = shown,
        };

    [Fact]
    public async Task Die_Rueckfrage_wartet_nicht_auf_das_Nachfragen_der_Anzahlung()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = new StubApi().On($"GET /api/appointments/{appointment.Id}/deposit", Deposit(OnlineDepositStatus.Paid));
        var dialogs = new FakeDialogs();
        var panel = BarePanel(stub, appointment, dialogs, () => appointment.Id);
        panel.Loads = panel.LoadDepositAsync();

        var ask = panel.AskCancelAsync();

        Assert.Same(ask, await Task.WhenAny(ask, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)));
        Assert.Single(dialogs.Asked);
    }

    [Fact]
    public async Task Zeigt_das_Panel_inzwischen_einen_anderen_Termin_fragt_die_App_nicht_und_sagt_nicht_ab()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var gate = new TaskCompletionSource();
        var stub = new StubApi().Hold($"GET /api/appointments/{appointment.Id}/deposit", gate.Task);
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
        Guid? shown = appointment.Id;
        var panel = BarePanel(stub, appointment, dialogs, () => shown);
        panel.Loads = panel.LoadDepositAsync();

        var ask = panel.AskCancelAsync();
        shown = Guid.NewGuid();
        gate.SetResult();
        await ask;

        Assert.Empty(dialogs.Asked);
        Assert.DoesNotContain(stub.Calls, c => c.Route.EndsWith("/cancel", StringComparison.Ordinal));
    }
}
