using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>„Anzahlung zurückgeben“ in der Storno-Rückfrage (T-274): nie vorausgewählt, erst absagen, dann zurückgeben, und nie still scheitern.</summary>
public sealed class CancelReturnTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private static ReceiptDto VoidReceipt() => new(Guid.NewGuid(), Guid.NewGuid(), "K1", 7, ReceiptKind.Void, TestData.At(8), "Test-Spa", null, null, [], [],
        [new PaymentDto(PaymentMethod.Cash, -20m, null, null)], -20m, 0m, Guid.NewGuid(), null, "", null, false, []);

    private static (AppointmentViewModel Panel, FakeDialogs Dialogs, List<string> Messages) Panel(StubApi stub, AppointmentDto appointment)
    {
        var messages = new List<string>();
        var dialogs = new FakeDialogs();
        var panel = new AppointmentViewModel(stub.Client(), appointment, "Anna", "Lotus", Vienna, true, true, _ => Task.CompletedTask, () => { },
            seriesChanged: _ => Task.CompletedTask)
        {
            Dialogs = dialogs,
            MayReturnDeposit = true,
            CollectDepositRequested = _ => Task.CompletedTask,
            ShowToast = messages.Add,
            ReportProblem = (title, message) => messages.Add($"Problem: {title}\n{message}"),
            ReportReturn = (title, message, severity) => messages.Add($"{severity}: {title}\n{message}"),
        };
        return (panel, dialogs, messages);
    }

    private static StubApi Stub(AppointmentDto appointment) => new StubApi()
        .On($"GET /api/appointments/{appointment.Id}/deposit-return",
            new DepositReturnInfo(Guid.NewGuid(), "K1 Nr. 3", 20m, "Bar", TestData.At(8), true, "EUR", InTime: true))
        .On($"GET /api/appointments/{appointment.Id}/deposit/register",
            new RegisterDepositDto(false, null, 100m, "EUR", new RegisterDepositPayment(20m, TestData.At(8), "K1 Nr. 3")))
        .On($"POST /api/appointments/{appointment.Id}/cancel", appointment with { Status = AppointmentStatus.Cancelled });

    private static IEnumerable<string> Sent(StubApi stub) =>
        stub.Calls.Where(c => c.Route.StartsWith("POST", StringComparison.Ordinal)).Select(c => c.Route[(c.Route.LastIndexOf('/') + 1)..]);

    [Theory]
    [InlineData(true, new[] { "cancel", "deposit-return" })]
    [InlineData(false, new[] { "cancel" })]
    public async Task Nur_mit_Haekchen_geht_nach_der_Absage_die_Anzahlung_zurueck(bool ticked, string[] expected)
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment).On($"POST /api/appointments/{appointment.Id}/deposit-return", VoidReceipt());
        var (panel, dialogs, messages) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: ticked));

        await panel.AskCancelAsync();

        Assert.Equal("Anzahlung zurückgeben: 20,00 €", dialogs.Asked[1].OptionText);
        Assert.Equal(expected, Sent(stub));
        Assert.Equal(ticked ? ["Success: Rückgabe der Anzahlung\n20,00 € zurückgegeben, Storno-Beleg K1 Nr. 7. Bar auszahlen."] : [], messages);
    }

    [Fact]
    public async Task Scheitert_die_Rueckgabe_bleibt_die_Absage_und_die_Meldung_nennt_Betrag_und_naechsten_Schritt()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment).On($"POST /api/appointments/{appointment.Id}/deposit-return",
            new { title = "Die Kasse ist außer Betrieb." }, HttpStatusCode.Conflict);
        var (panel, dialogs, messages) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();

        Assert.Equal(["cancel", "deposit-return"], Sent(stub));
        Assert.Equal("Warning: Rückgabe nach der Absage offen\n20,00 € nicht zurückgegeben. Die Kasse ist außer Betrieb. Nach dem Beheben am stornierten Termin „Anzahlung retournieren …“ wählen.",
            Assert.Single(messages));
    }

    [Fact]
    public async Task Bei_der_Serie_nennt_das_Ergebnis_je_Betrag_was_zurueckging_und_was_nicht()
    {
        var first = TestData.Appointment(10, TestData.Anna) with { SeriesId = Guid.NewGuid() };
        var second = first with { Id = Guid.NewGuid(), Start = first.Start.AddDays(7) };
        var stub = new StubApi()
            .On($"GET /api/appointments/{first.Id}/series/following-deposits", new PaidDepositSummary(4, 50m, "EUR",
                [new ReturnableDeposit(first.Id, first.Start, 20m, Guid.NewGuid()), new ReturnableDeposit(second.Id, second.Start, 15m, Guid.NewGuid()),
                    // Nicht unter den stornierten Terminen.
                    new ReturnableDeposit(Guid.NewGuid(), first.Start.AddDays(14), 5m, Guid.NewGuid())]))
            .On($"POST /api/appointments/{first.Id}/series/cancel-following", new SeriesResult(null!,
                [first with { Status = AppointmentStatus.Cancelled }, second with { Status = AppointmentStatus.Cancelled }], []))
            .On($"POST /api/appointments/{first.Id}/deposit-return", VoidReceipt())
            .On($"POST /api/appointments/{second.Id}/deposit-return", new { title = "Die Kasse ist außer Betrieb." }, HttpStatusCode.Conflict);
        var (panel, dialogs, messages) = Panel(stub, first);
        dialogs.Answer(ConfirmChoice.Alternative).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();

        Assert.Equal("3 Anzahlungen zurückgeben: 40,00 €", dialogs.Asked[1].OptionText);
        var lines = Assert.Single(messages).Split('\n');
        Assert.Equal(5, lines.Length);
        Assert.Contains("20,00 € zurückgegeben, Storno-Beleg K1 Nr. 7. Bar auszahlen.", lines[1], StringComparison.Ordinal);
        Assert.Contains("15,00 € nicht zurückgegeben.", lines[2], StringComparison.Ordinal);
        Assert.EndsWith("5,00 € nicht zurückgegeben: Dieser Termin wurde hier nicht storniert. Stand am Termin prüfen.", lines[3], StringComparison.Ordinal);
        Assert.StartsWith("10,00 € bleiben bezahlt.", lines[4], StringComparison.Ordinal);
    }

    private static ReceiptDto VoidReceipt(params PaymentDto[] payments) => VoidReceipt() with { Payments = payments, Total = payments.Sum(p => p.Amount) };

    [Fact]
    public async Task Bar_und_Karte_gemischt_nennt_den_Baranteil_und_den_bezahlten_Rest_als_Erfolg()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        // 50 € an der Kassa (30 bar, 20 Karte), dazu 10 € online bezahlt ohne Beleg.
        var stub = Stub(appointment)
            .On($"GET /api/appointments/{appointment.Id}/deposit",
                new DepositStaffDto(Guid.NewGuid(), OnlineDepositStatus.Paid, 10m, "EUR", 30, TestData.At(8), TestData.At(8), null, false, null, false, false, null, null, null))
            .On($"GET /api/appointments/{appointment.Id}/deposit/register",
                new RegisterDepositDto(false, null, 100m, "EUR", new RegisterDepositPayment(50m, TestData.At(8), "K1 Nr. 3")))
            .On($"GET /api/appointments/{appointment.Id}/deposit-return",
                new DepositReturnInfo(Guid.NewGuid(), "K1 Nr. 3", 50m, "Bar + Karte", TestData.At(8), true, "EUR", InTime: true))
            .On($"POST /api/appointments/{appointment.Id}/deposit-return",
                VoidReceipt(new PaymentDto(PaymentMethod.Cash, -30m, null, null), new PaymentDto(PaymentMethod.Card, -20m, null, null)));
        var (panel, dialogs, messages) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();

        // Die bisherige Warnung zur Online-Zahlung steht neben dem Kästchen.
        Assert.Contains("60,00 €", dialogs.Asked[1].Message, StringComparison.Ordinal);
        Assert.Equal("Success: Rückgabe der Anzahlung\nStorno-Beleg K1 Nr. 7. 20,00 € am Kartenterminal gutschreiben. 30,00 € bar auszahlen.\n10,00 € bleiben bezahlt. Am Termin und an der Kassa prüfen.",
            Assert.Single(messages));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "20,00 €: Stand unklar. Am Termin prüfen, ob ein Storno-Beleg da ist.", "Warning")]
    [InlineData(HttpStatusCode.NotFound, "20,00 € nicht zurückgegeben: keine offene Anzahlung gefunden. An der Kassa prüfen.", "Warning")]
    [InlineData(HttpStatusCode.Gone, "20,00 € war schon zurückgegeben.", "Success")]
    public async Task Ein_unklarer_oder_erledigter_Ausgang_wird_nie_verschwiegen(HttpStatusCode status, string line, string severity)
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment).On($"POST /api/appointments/{appointment.Id}/deposit-return", new { title = "x" }, status);
        var (panel, dialogs, messages) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();

        var message = Assert.Single(messages);
        Assert.StartsWith(severity + ":", message, StringComparison.Ordinal);
        Assert.EndsWith("\n" + line, message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Verstreicht_die_Frist_bei_offenem_Termin_bietet_die_Rueckfrage_nichts_mehr_an()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment);
        var (panel, dialogs, _) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        stub.On($"GET /api/appointments/{appointment.Id}/deposit-return",
            new DepositReturnInfo(Guid.NewGuid(), "K1 Nr. 3", 20m, "Bar", TestData.At(8), true, "EUR", InTime: false));
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);

        await panel.AskCancelAsync();

        Assert.Null(dialogs.Asked[1].OptionText);
        Assert.Equal(["cancel"], Sent(stub));
    }

    [Fact]
    public async Task Geht_die_Antwort_auf_die_Serienabsage_verloren_nennt_die_Meldung_die_offenen_Anzahlungen()
    {
        var first = TestData.Appointment(10, TestData.Anna) with { SeriesId = Guid.NewGuid() };
        var offer = new ReturnableDeposit(first.Id, first.Start, 20m, Guid.NewGuid());
        var stub = new StubApi()
            .On($"GET /api/appointments/{first.Id}/series/following-deposits", new PaidDepositSummary(1, 20m, "EUR", [offer]))
            .On($"POST /api/appointments/{first.Id}/series/cancel-following", new { title = "x" }, HttpStatusCode.InternalServerError);
        var (panel, dialogs, messages) = Panel(stub, first);
        dialogs.Answer(ConfirmChoice.Alternative).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();
        // Nur vorgemerkt: nennt den Schritt nach dem Abgleich.
        var queued = await new DepositReturnAfterCancel(stub.Client(), Translations.German, "EUR").RunAsync([offer], new HashSet<Guid> { first.Id }, queued: true);

        Assert.Equal("Warning: Rückgabe nach der Absage offen\n20,00 €: Ob storniert wurde, ist unklar. Termin und Anzahlung prüfen.", Assert.Single(messages));
        Assert.Equal("20,00 € nicht zurückgegeben: Die Absage ist vorgemerkt. Nach dem Abgleich am Termin „Anzahlung retournieren …“ wählen.", queued.Text);
        Assert.Equal(["cancel-following"], Sent(stub));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nach_einer_Rueckgabe_gibt_es_kein_Rueckgaengig(bool ticked)
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment)
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(appointment))
            .On($"POST /api/appointments/{appointment.Id}/deposit-return", VoidReceipt());
        var dialogs = new FakeDialogs();
        var vm = new CalendarViewModel(stub.Client(), TestData.Owner(), null, new FixedTime())
        {
            Dialogs = dialogs,
            CollectDepositRequested = _ => Task.CompletedTask,
        };
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.OpenAppointment(appointment);
        await vm.Selected!.Loads;
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: ticked));

        await vm.Selected.AskCancelCommand.ExecuteAsync(null);

        Assert.Equal(!ticked, vm.CanUndo);
    }

    [Fact]
    public async Task Im_Posteingang_geht_die_Anzahlung_nach_der_Absage_zurueck_und_die_Nachricht_nennt_es()
    {
        var id = Guid.NewGuid();
        var mail = SpaSample.InboxMail() with
        {
            Status = InboundMailStatus.NeedsReview,
            Kind = InboundMailKind.Cancellation,
            Proposals = [],
            AppointmentId = id,
            CanRepropose = false,
            CanCancelAppointment = true,
        };
        var receipt = Guid.NewGuid();
        var stub = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/inbox", new List<InboundMailSummary> { SpaSample.Inbox()[0] })
            .On($"GET /api/inbox/{SpaSample.InboxMailId}", mail)
            .On($"GET /api/inbox/{SpaSample.InboxMailId}/cancellable-appointments", new List<InboxAppointmentOption>
            {
                new(id, SpaSample.At(17), "Hot-Stone-Massage", "Wien", "Europe/Vienna", true,
                    new PaidDepositSummary(1, 30m, "EUR", [new ReturnableDeposit(id, SpaSample.At(17), 30m, receipt)])),
            })
            .On($"GET /api/appointments/{id}/deposit-return",
                new DepositReturnInfo(receipt, "K1 Nr. 3", 30m, "Bar", TestData.At(8), true, "EUR", InTime: true))
            .On($"POST /api/inbox/{SpaSample.InboxMailId}/cancel-appointment", mail with { Status = InboundMailStatus.Cancelled, CanCancelAppointment = false })
            .On($"POST /api/appointments/{id}/deposit-return", VoidReceipt());
        var vm = new InboxViewModel(stub.Client(), null, TimeProvider.System, poll: TimeSpan.Zero);
        await vm.InitializeAsync();
        vm.SelectedRow = vm.Mails[0];
        for (var i = 0; i < 200 && (vm.Detail is null || vm.Detail.CancelOptions.Count == 0); i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        var detail = vm.Detail!;
        detail.Dialogs = new FakeDialogs().Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await detail.AskCancelAppointmentCommand.ExecuteAsync(null);

        Assert.Equal(["cancel-appointment", "deposit-return"], Sent(stub));
        Assert.EndsWith("Storno-Beleg K1 Nr. 7. Bar auszahlen.", detail.Notice, StringComparison.Ordinal);
        Assert.False(detail.NoticeIsError);
    }

    [Theory]
    [InlineData(false, "Storno-Beleg K1 Nr. 7. 20,00 € am Kartenterminal gutschreiben.")]
    [InlineData(true, "Storno-Beleg K1 Nr. 7. Die Gutschrift von 20,00 € läuft am Kartenterminal und braucht die Karte des Gastes.")]
    public async Task Mit_Karte_an_der_Kassa_bezahlt_bleibt_der_naechste_Schritt_stehen(bool terminal, string line)
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment)
            .On($"GET /api/appointments/{appointment.Id}/deposit-return",
                new DepositReturnInfo(Guid.NewGuid(), "K1 Nr. 3", 20m, "Karte", TestData.At(8), true, "EUR", InTime: true, Terminal: terminal))
            .On($"POST /api/appointments/{appointment.Id}/deposit-return", VoidReceipt(new PaymentDto(PaymentMethod.Card, -20m, null, null)));
        var (panel, dialogs, messages) = Panel(stub, appointment);
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(new ConfirmResult(ConfirmChoice.Confirmed, Option: true));

        await panel.AskCancelAsync();

        Assert.Equal($"Success: Rückgabe der Anzahlung\n{line}", Assert.Single(messages));
    }

    [Fact]
    public async Task Erstattet_der_Server_nach_Spa_sagt_ab_selbst_gibt_es_kein_Rueckgaengig()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var stub = Stub(appointment).On($"GET /api/appointments/{appointment.Id}/deposit",
            new DepositStaffDto(Guid.NewGuid(), OnlineDepositStatus.Receipted, 20m, "EUR", 30, TestData.At(8), TestData.At(8), null, false, null, false, false, null, null, null));
        var noUndo = new List<Guid>();
        var messages = new List<string>();
        var dialogs = new FakeDialogs();
        // Ohne Recht zum Zurückgeben gibt es kein Kästchen; der Server erstattet trotzdem.
        var panel = new AppointmentViewModel(stub.Client(), appointment, "Anna", "Lotus", Vienna, true, true, _ => Task.CompletedTask, () => { },
            seriesChanged: _ => Task.CompletedTask)
        {
            Dialogs = dialogs,
            CollectDepositRequested = _ => Task.CompletedTask,
            ShowToast = messages.Add,
            DepositReturnedOnCancel = noUndo.Add,
        };
        await panel.LoadDepositAsync();
        dialogs.Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Alternative);

        await panel.AskCancelAsync();

        Assert.Equal([appointment.Id], noUndo);
        Assert.Equal("Erstattung von 20,00 € angestoßen", Assert.Single(messages));
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(7);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }
}
