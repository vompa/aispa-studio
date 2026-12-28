using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Posteingang aus Sicht der Rezeption (Auftraggeber, 29.10.2026, ADR 0083): freie Zeit rechts, vormerken und vorschlagen, bestätigen, Erinnerung im Kalender.</summary>
public sealed class InboxHoldTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    private static readonly AvailableSlot Slot = new(TestData.At(14), TestData.At(14, 50), TestData.Anna.Id, TestData.Room.Id, null);

    /// <summary>Offene Terminanfrage ohne Termin am Teststandort, ohne Vorschläge der KI.</summary>
    private static InboundMailDto Request() => SpaSample.InboxMail() with
    {
        LocationId = TestData.LocationId,
        TreatmentId = TestData.MassageTreatment.Id,
        Status = InboundMailStatus.NeedsReview,
        Proposals = [],
        CanRepropose = true,
    };

    private static InboundMailDto Held() => Request() with
    {
        Status = InboundMailStatus.Proposed,
        AppointmentId = Guid.NewGuid(),
        HeldStart = Slot.Start,
        CanRepropose = false,
    };

    private static StubApi Api() => new StubApi()
        .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
        .On($"GET /api/locations/{TestData.LocationId}/availability?treatmentId={TestData.MassageTreatment.Id}&date=2027-03-01&minSlots=3&days=14",
            new List<AvailableSlot> { Slot });

    private static InboxDetailViewModel Detail(StubApi api, InboundMailDto mail) =>
        new(api.Client(), mail, Vienna, TimeSpan.Zero, () => Task.CompletedTask, () => { }, [TestData.Location], new FixedTime());

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task Rechts_steht_die_freie_Zeit_und_ein_Klick_merkt_vor_und_schlaegt_vor()
    {
        var api = Api().On($"POST /api/inbox/{SpaSample.InboxMailId}/hold", Held());
        var detail = Detail(api, Request());

        Assert.True(detail.ShowFreeTime);
        Assert.False(detail.HasLocationChoice);
        Assert.Equal(TestData.LocationId, detail.FreeTimeLocation?.Id);
        await Until(() => detail.FreeTime is { HasSlots: true });
        var freeTime = detail.FreeTime!;
        Assert.Equal(InboxDetailViewModel.HoldLabel(), freeTime.BookText);
        Assert.False(freeTime.ShowGuest);
        Assert.Equal(TestData.MassageTreatment.Id, freeTime.Treatment?.Id);

        await freeTime.BookActiveCommand.ExecuteAsync(null);

        var call = Assert.Single(api.Calls, c => c.Route == $"POST /api/inbox/{SpaSample.InboxMailId}/hold");
        Assert.Contains(TestData.MassageTreatment.Id.ToString(), call.Body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(TestData.Anna.Id.ToString(), call.Body, StringComparison.OrdinalIgnoreCase);
        Assert.False(detail.ShowFreeTime);
        Assert.Null(detail.FreeTime);
        Assert.True(detail.HasHold);
        Assert.StartsWith("Vorgemerkt: ", detail.HoldText, StringComparison.Ordinal);
        Assert.Equal("Vorgemerkt. Der Vorschlag steht im Entwurf: prüfen und senden.", detail.Notice);
    }

    [Fact]
    public async Task Portal_Buchung_als_Vorschlag_wird_mit_einem_Klick_auf_die_freie_Zeit_eingetragen()
    {
        var portal = Request() with
        {
            Channel = BookingChannel.Platform,
            Kind = InboundMailKind.TreatwellBooking,
            CanRepropose = false,
            Proposals = [Slot, Slot with { Start = TestData.At(15) }, Slot with { Start = TestData.At(16) }, Slot with { Start = TestData.At(17) }],
        };
        var api = Api().On($"POST /api/inbox/{SpaSample.InboxMailId}/accept", portal with { Status = InboundMailStatus.Booked, AppointmentId = Guid.NewGuid(), Proposals = [] });
        var detail = Detail(api, portal);

        Assert.Equal(3, detail.AcceptOptions.Count);
        Assert.Equal("Mo. 1.3. 14:00 eintragen", detail.AcceptOptions[0].Text);
        Assert.Empty(Detail(api, portal with { Channel = BookingChannel.Email }).AcceptOptions);

        await detail.AcceptProposalCommand.ExecuteAsync(detail.AcceptOptions[0]);

        var call = Assert.Single(api.Calls, c => c.Route == $"POST /api/inbox/{SpaSample.InboxMailId}/accept");
        Assert.Equal(new AcceptProposalRequest(Slot.Start, Slot.EmployeeId, Slot.RoomId, Slot.EquipmentId),
            JsonSerializer.Deserialize<AcceptProposalRequest>(call.Body!, ApiClient.Json));
        Assert.Equal("Eingetragen", detail.StatusText);
        Assert.Empty(detail.AcceptOptions);
    }

    [Fact]
    public async Task Bestaetigen_bucht_fest_und_danach_gibt_es_nichts_mehr_zu_entscheiden()
    {
        var held = Held();
        var appointment = held.AppointmentId!.Value;
        var api = Api()
            .On($"POST /api/appointments/{appointment}/hold/confirm", SpaSample.Selected)
            .On($"GET /api/inbox/{SpaSample.InboxMailId}", held with { Status = InboundMailStatus.Booked, HeldStart = null });
        var detail = Detail(api, held);
        Assert.True(detail.HasHold);
        Assert.Equal("Die Zeit ist für den Gast reserviert, bis Sie bestätigen oder freigeben.", detail.HoldDetail);
        Assert.True(detail.ConfirmHoldCommand.CanExecute(null));

        await detail.ConfirmHoldCommand.ExecuteAsync(null);

        Assert.Contains(api.Calls, c => c.Route == $"POST /api/appointments/{appointment}/hold/confirm");
        Assert.False(detail.HasHold);
        Assert.Equal("Fest gebucht. Die Bestätigung an den Gast wird entworfen.", detail.Notice);
        Assert.False(detail.ConfirmHoldCommand.CanExecute(null));
        Assert.False(detail.ReleaseHoldCommand.CanExecute(null));
    }

    [Fact]
    public void Die_Antwort_des_Gastes_auf_eine_Vormerkung_sagt_was_zu_tun_ist()
    {
        var answer = Held() with { PreviousMailId = Guid.NewGuid(), Status = InboundMailStatus.NeedsReview };
        var detail = Detail(Api(), answer);
        Assert.True(detail.HasHold);
        Assert.False(detail.ShowFreeTime);
        Assert.Equal("Der Gast hat geantwortet. Passt es, bestätigen; sonst freigeben.", detail.HoldDetail);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Kalender_meldet_ein_gestoertes_Postfach_und_fuehrt_nur_mit_Recht_dorthin(bool owner)
    {
        var mailbox = Guid.NewGuid();
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day())
            .On("GET /api/intake/mailboxes/alerts", new List<MailboxAlertDto> { new(mailbox, true, "Postfach „Empfang“ wird nicht abgerufen.", CanManage: owner) });
        var calendar = new CalendarViewModel(api.Client(), owner ? TestData.Owner() : TestData.Reception(), null, new FixedTime());
        var opened = new List<(string, string?, Guid?)>();
        calendar.AdminRequested = (page, tab, id) => opened.Add((page, tab, id));
        await calendar.InitializeAsync();
        await calendar.LoadAsync();

        var messages = calendar.Messages.Where(m => m.Kind == MessageKind.Mailbox).ToList();

        var message = Assert.Single(messages);
        Assert.Equal(owner, message.ActionCommand is not null);
        if (owner)
        {
            message.ActionCommand!.Execute(null);
            Assert.Equal(("masterData", "intake", (Guid?)mailbox), Assert.Single(opened));
        }
    }

    [Fact]
    public async Task Kalender_meldet_eine_gestoerte_WhatsApp_Verbindung_mit_eigenem_Titel_und_fuehrt_dorthin()
    {
        var account = Guid.NewGuid();
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day())
            .On("GET /api/intake/mailboxes/alerts", new List<MailboxAlertDto> { new(account, true, "WhatsApp „Empfang“ weist Nachrichten ab.", IsWhatsApp: true) });
        var calendar = new CalendarViewModel(api.Client(), TestData.Owner(), null, new FixedTime());
        var opened = new List<(string, string?, Guid?)>();
        calendar.AdminRequested = (page, tab, id) => opened.Add((page, tab, id));
        await calendar.InitializeAsync();
        await calendar.LoadAsync();

        var message = Assert.Single(calendar.Messages, m => m.Kind == MessageKind.WhatsApp);

        Assert.Equal(("WhatsApp gestört", "WhatsApp", "WhatsApp öffnen"), (message.Title, message.KindText, message.ActionLabel));
        message.ActionCommand!.Execute(null);
        Assert.Equal(("masterData", "intake", (Guid?)account), Assert.Single(opened));
    }

    [Fact]
    public async Task Kalender_meldet_wartende_und_dringende_Nachrichten_und_fuehrt_zur_Anfrage()
    {
        var waiting = Guid.NewGuid();
        var urgent = Guid.NewGuid();
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day())
            .On("GET /api/inbox/alerts", new InboxAlerts(2, waiting,
                [new UrgentInboundMail(urgent, "Petra Haas", InboundMailKind.Cancellation, new DateOnly(2027, 3, 1))]));
        var calendar = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime());
        var opened = new List<Guid>();
        calendar.InboxRequested = id =>
        {
            opened.Add(id);
            return Task.CompletedTask;
        };
        await calendar.InitializeAsync();
        await calendar.LoadAsync();

        var late = Assert.Single(calendar.Messages, m => m.Kind == MessageKind.InboxAwaitingAi);
        Assert.StartsWith("2 ", late.Text, StringComparison.Ordinal);
        var cancel = Assert.Single(calendar.Messages, m => m.Kind == MessageKind.InboxUrgent);
        Assert.Contains("Petra Haas", cancel.Text, StringComparison.Ordinal);
        late.ActionCommand!.Execute(null);
        cancel.ActionCommand!.Execute(null);
        Assert.Equal([waiting, urgent], opened);
    }

    [Fact]
    public async Task Kalender_erinnert_ab_dem_Zeitpunkt_des_Servers_und_fuehrt_zur_Anfrage()
    {
        var mailId = Guid.NewGuid();
        var due = new AppointmentHoldDto(Guid.NewGuid(), mailId, "Petra Haas", "Massage", TestData.At(17).AddDays(1), TestData.At(9));
        var later = new AppointmentHoldDto(Guid.NewGuid(), Guid.NewGuid(), "Lukas Berg", "Massage", TestData.At(17).AddDays(3), TestData.At(12));
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day())
            .On($"GET /api/locations/{TestData.LocationId}/appointment-holds", new List<AppointmentHoldDto> { due, later });
        var calendar = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime());
        Guid? opened = null;
        calendar.InboxRequested = id =>
        {
            opened = id;
            return Task.CompletedTask;
        };
        await calendar.InitializeAsync();
        await calendar.LoadAsync();

        var hold = Assert.Single(calendar.Messages, m => m.Kind == MessageKind.Hold);
        Assert.Equal(MessageSeverity.Warning, hold.Severity);
        Assert.Equal("Gast hat sich nicht gemeldet", hold.Title);
        Assert.StartsWith("Petra Haas: Massage, ", hold.Text, StringComparison.Ordinal);
        Assert.Equal("Vormerkung", hold.KindText);
        Assert.Equal("Zur Anfrage", hold.ActionLabel);
        hold.ActionCommand!.Execute(null);
        Assert.Equal(mailId, opened);
    }
}
