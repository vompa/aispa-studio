using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kassa nach Storno und beim Verlust der Verbindung: die Listen zeigen sofort den Stand (T-255).</summary>
public sealed class PosReconnectTests
{
    private sealed class SampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private static string DayListRoute => $"GET /api/pos/locations/{SpaSample.LocationId}/day-list?date=2026-10-19";

    private static string BillsRoute => $"GET /api/pos/registers/{SpaSample.Register.Id}/bills";

    private static StubApi Api(PosDayListDto day) => new StubApi()
        .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
        .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
        .On("GET /api/pos/articles", SpaSample.Articles)
        .On(DayListRoute, day)
        .On(BillsRoute, new List<BillDto>());

    [Fact]
    public async Task Nach_dem_Storno_steht_die_wieder_offene_Rechnung_sofort_da()
    {
        var original = SpaSample.Receipt();
        var stub = Api(SpaSample.DayList())
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date=2026-10-19", new List<ReceiptDto> { original })
            .On($"POST /api/pos/receipts/{original.Id}/void", original with { Id = Guid.NewGuid(), Kind = ReceiptKind.Void, VoidsReceiptId = original.Id });
        var pos = new PosViewModel(stub.Client(), new SampleTime());
        await pos.InitializeAsync(SpaSample.LocationId);
        await pos.LoadReceiptsAsync();
        Assert.Empty(pos.OpenBills);

        stub.On(BillsRoute, new List<BillDto> { SpaSample.Bill() });
        pos.VoidReasonInput = "Falsche Behandlung";
        await pos.VoidReceiptCommand.ExecuteAsync(null);

        Assert.Single(pos.OpenBills);
    }

    [Fact]
    public async Task Der_Hinweis_nennt_alle_vorgemerkten_Gaeste_solange_die_Rechnung_steht()
    {
        // Given zwei gebuchte Termine und dazwischen ein schon eingecheckter; der Server ist weg
        var first = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var checkedIn = first with { Id = Guid.NewGuid(), CustomerName = "Eva Eingecheckt", Status = AppointmentStatus.CheckedIn };
        var second = first with { Id = Guid.NewGuid(), CustomerName = "Zoe Zweite" };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(first), SpaSample.DayEntry(checkedIn), SpaSample.DayEntry(second)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed).Answer(ConfirmChoice.Confirmed);
        var pos = new PosViewModel(stub.Client(cache), new SampleTime()) { Dialogs = dialogs };
        await pos.InitializeAsync(SpaSample.LocationId);
        var rows = pos.Unbilled.ToDictionary(r => r.Appointment!.Id);
        stub.Down = true;

        // When alle drei nacheinander auf dieselbe Rechnung kommen
        await pos.AddUnbilledCommand.ExecuteAsync(rows[first.Id]);
        await pos.AddUnbilledCommand.ExecuteAsync(rows[checkedIn.Id]);
        Assert.Contains(first.CustomerName, pos.CheckInNotice ?? "", StringComparison.Ordinal);
        await pos.AddUnbilledCommand.ExecuteAsync(rows[second.Id]);

        // Then nennt die Leiste beide vorgemerkten Gäste
        Assert.Equal(2, cache.Pending.Count);
        Assert.Contains(first.CustomerName, pos.CheckInNotice!, StringComparison.Ordinal);
        Assert.Contains(second.CustomerName, pos.CheckInNotice!, StringComparison.Ordinal);
        Assert.StartsWith(pos.CheckInNotice!, pos.SubstituteMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Verbindung_wird_das_Einchecken_vorgemerkt_und_der_bezahlte_Termin_steht_unter_Erledigt()
    {
        // Given ein gebuchter Termin in „Heute abzurechnen“; der Server fällt weg, bevor die App es bemerkt hat
        var booked = SpaSample.Paying with { Status = AppointmentStatus.Booked };
        var stub = Api(new PosDayListDto([], [SpaSample.DayEntry(booked)], []));
        var cache = new OfflineCache(new MemoryOfflineStore(), new SampleTime()) { Tenant = TestData.Owner().Access!.TenantId };
        var api = stub.Client(cache);
        var pos = new PosViewModel(api, new SampleTime()) { Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed) };
        await pos.InitializeAsync(SpaSample.LocationId);
        var row = Assert.Single(pos.Unbilled);
        stub.Down = true;
        Assert.False(api.IsOffline);

        // When „Einchecken und kassieren“
        await pos.AddUnbilledCommand.ExecuteAsync(row);

        // Then ist das Einchecken vorgemerkt, die Rechnung liegt da, ohne Fehlerleiste
        Assert.Equal($"api/appointments/{booked.Id}/status", Assert.Single(cache.Pending).Path);
        Assert.Null(pos.Error);
        Assert.True(pos.IsSubstitute);
        Assert.StartsWith(pos.CheckInNotice!, pos.SubstituteMessage, StringComparison.Ordinal);
        Assert.Contains(booked.CustomerName, pos.CheckInNotice, StringComparison.Ordinal);

        // When bar bezahlt wird, Then steht der Termin sofort unter „Erledigt“
        pos.FillRestCommand.Execute(pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await pos.PayCommand.ExecuteAsync(null);
        Assert.Empty(pos.Unbilled);
        Assert.Equal(booked.CustomerName, Assert.Single(pos.Done).Customer);

        // And auch das Neuladen aus dem lokalen Stand holt ihn nicht zurück
        await pos.LoadDayAsync();
        Assert.Empty(pos.Unbilled);
        Assert.Single(pos.Done);
    }
}
