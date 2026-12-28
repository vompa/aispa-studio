using AispaStudio.Api.Stock;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Ablaufliste (T-291): Ein gebuchter Abgang geht von der Charge ab, die zuerst abläuft; die Liste zeigt den Rest je Charge.</summary>
public sealed class StockExpiryRestTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // Die alte Rechnung verteilte den Gesamtbestand auf die zuletzt ablaufenden Eingänge: Die neue, früher ablaufende Lieferung fehlte.
    [Theory]
    [InlineData(StockMovementKind.Correction, -8)]
    [InlineData(StockMovementKind.Count, 2)]
    public async Task Neue_frueher_ablaufende_Lieferung_steht_nach_einem_Abgang_in_der_Ablaufliste(StockMovementKind kind, int quantity)
    {
        var (spa, item, today, main) = await SetUpAsync();
        await ReceiveAsync(spa, item, 10m, "SPAET", today.AddDays(200));
        await MoveAsync(spa, new StockMovementInput(item, kind, quantity, Reason: "Bruch", StoragePlaceId: main));
        await ReceiveAsync(spa, item, 5m, "FRUEH", today.AddDays(20));

        Assert.Equal([("FRUEH", 5m, main), ("SPAET", 2m, main)], await RestAsync(spa));
    }

    [Fact]
    public async Task Umbuchung_zwischen_Lagerorten_nimmt_die_zuerst_ablaufende_Charge_mit()
    {
        var (spa, item, today, main) = await SetUpAsync();
        var shelf = (await spa.PostAsync<StoragePlaceDto>($"/api/stock/locations/{spa.Location.Id}/storage-places",
            new StoragePlaceInput("Regal", null, StoragePlaceKind.Other, null), Ct)).Id;
        await ReceiveAsync(spa, item, 10m, "SPAET", today.AddDays(200));
        await ReceiveAsync(spa, item, 5m, "FRUEH", today.AddDays(20));
        await MoveAsync(spa, new StockMovementInput(item, StockMovementKind.Transfer, 6m, StoragePlaceId: main, TargetStoragePlaceId: shelf));
        await ReceiveAsync(spa, item, 3m, "NEU", today.AddDays(30));

        Assert.Equal([("FRUEH", 5m, shelf), ("NEU", 3m, main), ("SPAET", 9m, main), ("SPAET", 1m, shelf)], await RestAsync(spa));
    }

    [Fact]
    public async Task Ruecknahme_eines_Verbrauchs_geht_in_die_Charge_ohne_Nummer_zurueck()
    {
        var (spa, item, today, main) = await SetUpAsync();
        await ReceiveAsync(spa, item, 10m, null, today.AddDays(40));
        await spa.PutAsync<List<MaterialLine>>($"/api/costs/treatments/{spa.MassageTreatment.Id}/materials",
            new[] { new MaterialLine("", 4m, "", 0, item) }, Ct);
        var appointment = await spa.BookOkAsync(TestSpa.At(10), Ct, spa.Anna.Id);

        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.Completed, Ct);
        await WaitForRestAsync(spa, 6m);
        await spa.SetStatusAsync(appointment.Id, AppointmentStatus.NoShow, Ct);

        await WaitForRestAsync(spa, 10m);
    }

    [Fact]
    public async Task Ausbuchen_nimmt_genau_die_gewaehlte_Charge_und_hoechstens_ihren_Rest()
    {
        var (spa, item, today, main) = await SetUpAsync();
        await ReceiveAsync(spa, item, 10m, "ALT", today.AddDays(-20));
        await ReceiveAsync(spa, item, 5m, "JUNG", today.AddDays(-2));
        StockMovementInput WriteOff(decimal quantity, string batch) => new(item, StockMovementKind.Correction, -quantity,
            Reason: "Abgelaufen", Batch: batch, ExpiresOn: today.AddDays(-2), StoragePlaceId: main);
        var url = $"/api/stock/locations/{spa.Location.Id}/movements";

        using var tooMuch = await spa.Client.PostAsJsonAsync(url, WriteOff(6m, "JUNG"), TestSpa.Json, Ct);
        using var unknown = await spa.Client.PostAsJsonAsync(url, WriteOff(1m, "FEHLT"), TestSpa.Json, Ct);
        Assert.Contains("Höchstens der Rest der Charge: 5 Tiegel.", await tooMuch.Content.ReadAsStringAsync(Ct));
        Assert.Contains("Diese Charge liegt nicht an diesem Lagerort.", await unknown.Content.ReadAsStringAsync(Ct));

        await MoveAsync(spa, WriteOff(5m, "JUNG"));

        Assert.Equal([("ALT", 10m, main)], await RestAsync(spa));
    }

    // Reine Rechnung: rückdatierter Verbrauch, Inventur vor der nächsten Lieferung, Fund und Minusbestand.
    [Fact]
    public void Chargenreste_ziehen_nichts_aus_spaeteren_Lieferungen_und_uebersteigen_nie_den_Bestand()
    {
        var item = Guid.NewGuid();
        var day = new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);
        StockService.Booking Receipt(string batch, decimal quantity, int at, int expires) =>
            new(item, quantity, day.AddDays(at), batch, new DateOnly(2027, 6, 1).AddDays(expires), IsReceipt: true);
        StockService.Booking Unnamed(decimal quantity, int at) => new(item, quantity, day.AddDays(at), null, null);
        IEnumerable<(string?, decimal)> Rest(decimal stock, params StockService.Booking[] bookings) =>
            StockService.SharesOf(bookings, new Dictionary<Guid, decimal> { [item] = stock }).Select(s => (s.Batch, s.Quantity));

        // Der Verbrauch aus B liegt zeitlich vor dem Eingang von B und trifft trotzdem B.
        Assert.Equal([("B", 2m), ("A", 10m)], Rest(12m, Receipt("A", 10m, 0, 200), Receipt("B", 5m, 5, 20), new(item, -3m, day.AddDays(1), "B", new DateOnly(2027, 6, 21))));
        // Die Inventur vor der zweiten Lieferung trifft nur die erste; ein späterer Fund gibt dorthin zurück.
        Assert.Equal([("B", 5m), ("A", 2m)], Rest(7m, Receipt("A", 10m, 0, 200), Unnamed(-8m, 1), Receipt("B", 5m, 2, 20)));
        Assert.Equal([("B", 5m), ("A", 10m)], Rest(15m, Receipt("A", 10m, 0, 200), Unnamed(-8m, 1), Receipt("B", 5m, 2, 20), Unnamed(8m, 3)));
        // Ein früheres Minus deckt die nächste Lieferung: Mehr als der Bestand steht nie in der Liste.
        Assert.Equal([("A", 6m)], Rest(6m, Unnamed(-4m, 0), Receipt("A", 10m, 1, 200)));
        Assert.Empty(Rest(-2m, Receipt("A", 3m, 0, 200), Unnamed(-5m, 1)));
    }

    private async Task<(TestSpa Spa, Guid Item, DateOnly Today, Guid Main)> SetUpAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var item = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Gesichtscreme", "Tiegel", 8m, 0m, null), Ct);
        var places = await spa.GetAsync<List<StoragePlaceDto>>($"/api/stock/locations/{spa.Location.Id}/storage-places", Ct);
        var today = (await spa.GetAsync<StockBatchesDto>($"/api/stock/locations/{spa.Location.Id}/batches", Ct)).Today;
        return (spa, item.Id, today, places.Single(p => p.Kind == StoragePlaceKind.Main).Id);
    }

    private static Task<List<StockMovementDto>> ReceiveAsync(TestSpa spa, Guid item, decimal quantity, string? batch, DateOnly expiresOn) =>
        MoveAsync(spa, new StockMovementInput(item, StockMovementKind.GoodsReceipt, quantity, Batch: batch, ExpiresOn: expiresOn));

    private static Task<List<StockMovementDto>> MoveAsync(TestSpa spa, StockMovementInput input) =>
        spa.PostAsync<List<StockMovementDto>>($"/api/stock/locations/{spa.Location.Id}/movements", input, Ct);

    /// <summary>Die Ablaufliste, zuerst ablaufend zuerst.</summary>
    private static async Task<IEnumerable<(string? Batch, decimal Quantity, Guid Place)>> RestAsync(TestSpa spa) =>
        (await spa.GetAsync<StockBatchesDto>($"/api/stock/locations/{spa.Location.Id}/batches", Ct)).Batches
            .Select(b => (b.Batch, b.Quantity, b.StoragePlaceId)).ToList();

    private static async Task WaitForRestAsync(TestSpa spa, decimal expected)
    {
        for (var i = 0; ; i++)
        {
            var rest = (await RestAsync(spa)).Sum(b => b.Quantity);
            if (rest == expected || i == 100)
            {
                Assert.Equal(expected, rest);
                return;
            }

            await Task.Delay(100, Ct);
        }
    }
}
