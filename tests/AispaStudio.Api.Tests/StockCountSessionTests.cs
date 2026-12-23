using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Stock;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Lager: Zählung eines Lagerorts vom Handy, Abschluss durch die Leitung (Slice 116).</summary>
public sealed class StockCountSessionTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Given_Lena_zaehlt_den_Raumschrank_2_When_sie_die_Zaehlung_abschickt_Then_sieht_die_Managerin_sie_zum_Abschluss()
    {
        var shop = await ShopAsync();
        using var lena = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [shop.Spa.Location.Id]);

        var started = await StartAsync(lena, shop);
        await SetAsync(lena, shop, started.Id, shop.Masks, 7m);
        await SetAsync(lena, shop, started.Id, shop.Oil, 400m);
        var submitted = await PostAsync<StockCountSessionDto>(lena, $"{Base(shop)}/count-sessions/{started.Id}/submit");
        var waiting = await manager.GetFromJsonAsync<List<StockCountSessionDto>>($"{Base(shop)}/count-sessions?status=Submitted", TestSpa.Json, Ct);

        var session = Assert.Single(waiting!);
        Assert.Equal((started.Id, StockCountSessionStatus.Submitted, shop.Cabinet.Name), (session.Id, session.Status, session.StoragePlaceName));
        Assert.Equal([("Massageöl", 400m, 500m), ("Tuchmaske", 7m, 10m)], session.Lines.Select(l => (l.Name, l.Counted, l.Expected!.Value)).ToList());
        Assert.All(submitted.Lines, l => Assert.Null(l.Expected));
    }

    [Fact]
    public async Task Given_eine_abgeschickte_Zaehlung_When_die_Leitung_sie_schliesst_Then_steht_der_gezaehlte_Bestand_und_die_Bewegung_ist_eine_Inventur()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);

        var closed = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/close");
        var levels = await shop.Spa.GetAsync<StoragePlaceLevelsDto>($"{Base(shop)}/storage-places/{shop.Cabinet.Id}/levels", Ct);
        var counts = (await Movements(shop)).Where(m => m.Kind == StockMovementKind.Count).ToList();

        Assert.Equal(StockCountSessionStatus.Closed, closed.Status);
        Assert.Equal(7m, levels.Items.Single(l => l.ItemId == shop.Masks).Quantity);
        Assert.Equal(500m, levels.Items.Single(l => l.ItemId == shop.Oil).Quantity);
        var count = Assert.Single(counts);
        Assert.Equal((shop.Masks, -3m, shop.Cabinet.Id), (count.ItemId, count.Quantity, count.StoragePlaceId));
    }

    [Fact]
    public async Task Given_eine_abgeschickte_Zaehlung_When_Lena_close_ruft_Then_403()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        using var lena = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);

        var response = await lena.PostAsync($"{Base(shop)}/count-sessions/{submitted.Id}/close", null, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain(await Movements(shop), m => m.Kind == StockMovementKind.Count);
    }

    [Fact]
    public async Task Given_eine_abgeschickte_Zaehlung_When_close_zweimal_laeuft_Then_wird_nur_einmal_gebucht()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);

        var first = await shop.Spa.Client.PostAsync($"{Base(shop)}/count-sessions/{submitted.Id}/close", null, Ct);
        var second = await shop.Spa.Client.PostAsync($"{Base(shop)}/count-sessions/{submitted.Id}/close", null, Ct);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Single(await Movements(shop), m => m.Kind == StockMovementKind.Count);
    }

    [Fact]
    public async Task Given_eine_abgeschickte_Zaehlung_When_zwei_Leitungen_gleichzeitig_schliessen_Then_wird_nur_einmal_gebucht()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [shop.Spa.Location.Id]);
        var url = $"{Base(shop)}/count-sessions/{submitted.Id}/close";

        var responses = await Task.WhenAll(shop.Spa.Client.PostAsync(url, null, Ct), manager.PostAsync(url, null, Ct));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Single(await Movements(shop), m => m.Kind == StockMovementKind.Count);
    }

    [Fact]
    public async Task Given_eine_offene_Zaehlung_When_ein_zweites_Handy_startet_Then_bekommt_es_dieselbe_Zaehlung()
    {
        var shop = await ShopAsync();
        using var lena = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        using var other = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        var first = await StartAsync(lena, shop);
        await SetAsync(lena, shop, first.Id, shop.Masks, 7m);

        var second = await StartAsync(other, shop);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(7m, Assert.Single(second.Lines).Counted);
    }

    [Fact]
    public async Task Given_eine_abgeschickte_Zaehlung_When_Lena_eine_Zeile_aendert_Then_400()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);

        var response = await shop.Spa.Client.PutAsJsonAsync($"{Base(shop)}/count-sessions/{submitted.Id}/lines/{shop.Masks}", new StockCountLineInput(9m), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Given_keine_gezaehlte_Zeile_When_abgeschickt_Then_400()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);

        var response = await shop.Spa.Client.PostAsync($"{Base(shop)}/count-sessions/{started.Id}/submit", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("2.0001")]
    [InlineData("1000000")]
    public async Task Given_eine_ungueltige_Menge_When_die_Zeile_gespeichert_wird_Then_400_mit_Feldmeldung(string counted)
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);
        using var body = new StringContent($"{{\"counted\":{counted}}}", global::System.Text.Encoding.UTF8, "application/json");

        var response = await shop.Spa.Client.PutAsync($"{Base(shop)}/count-sessions/{started.Id}/lines/{shop.Masks}", body, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("counted", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Given_ein_Lagerort_eines_anderen_Standorts_When_die_Zaehlung_startet_Then_400()
    {
        var shop = await ShopAsync();
        var other = await shop.Spa.CreateLocationAsync("Zweiter Standort", [DayOfWeek.Monday], Ct);
        var otherPlace = (await shop.Spa.GetAsync<List<StoragePlaceDto>>($"/api/stock/locations/{other.Id}/storage-places", Ct)).Single(p => p.Kind == StoragePlaceKind.Main);

        var response = await shop.Spa.Client.PostAsync($"{Base(shop)}/storage-places/{otherPlace.Id}/count-sessions", null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Given_an_einem_Lagerort_des_zweiten_Standorts_laeuft_eine_Zaehlung_When_der_erste_Standort_sie_startet_Then_400_und_nichts_wird_herausgegeben()
    {
        var shop = await ShopAsync();
        var other = await shop.Spa.CreateLocationAsync("Zweiter Standort", [DayOfWeek.Monday], Ct);
        var otherPlace = (await shop.Spa.GetAsync<List<StoragePlaceDto>>($"/api/stock/locations/{other.Id}/storage-places", Ct)).Single(p => p.Kind == StoragePlaceKind.Main);
        var running = await shop.Spa.Client.PostAsync($"/api/stock/locations/{other.Id}/storage-places/{otherPlace.Id}/count-sessions", null, Ct);

        var response = await shop.Spa.Client.PostAsync($"{Base(shop)}/storage-places/{otherPlace.Id}/count-sessions", null, Ct);

        Assert.Equal(HttpStatusCode.OK, running.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Given_Lena_in_der_Mitarbeiter_App_When_sie_Material_sucht_zaehlt_und_abschickt_Then_lassen_die_Kanalregeln_alle_Aufrufe_durch()
    {
        var shop = await ShopAsync();
        var lena = await shop.Spa.CreateEmployeeAsync("Lena", [shop.Spa.Massage.Id], shop.Spa.Location.Id, Ct);
        using var app = await ChannelTests.StaffAppAsync(shop.Spa, StaffRole.Therapist, lena.Id, Ct);

        var items = await app.GetAsync("/api/stock/items", Ct);
        var places = await app.GetAsync($"{Base(shop)}/storage-places", Ct);
        var started = await StartAsync(app, shop);
        await SetAsync(app, shop, started.Id, shop.Masks, 7m);
        var submitted = await app.PostAsync($"{Base(shop)}/count-sessions/{started.Id}/submit", null, Ct);
        var seen = await items.Content.ReadFromJsonAsync<List<StockItemDto>>(TestSpa.Json, Ct);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        var levels = await therapist.GetFromJsonAsync<StoragePlaceLevelsDto>($"{Base(shop)}/storage-places/{shop.Cabinet.Id}/levels", TestSpa.Json, Ct);

        Assert.All(seen!, i => Assert.Equal((decimal?)null, i.UnitCost));
        Assert.Equal((decimal?)null, levels!.TotalValue);
        Assert.All(levels.Items, i => Assert.Equal((decimal?)null, i.Value));
        Assert.Equal(HttpStatusCode.OK, items.StatusCode);
        Assert.Equal(HttpStatusCode.OK, places.StatusCode);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
    }

    [Fact]
    public async Task Given_eine_verworfene_Zaehlung_When_sie_geschlossen_werden_soll_Then_400()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);

        var discarded = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/discard");
        var response = await shop.Spa.Client.PostAsync($"{Base(shop)}/count-sessions/{submitted.Id}/close", null, Ct);

        Assert.Equal(StockCountSessionStatus.Discarded, discarded.Status);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(await Movements(shop), m => m.Kind == StockMovementKind.Count);
    }

    // ---------- Buchungen nach dem Zählen bleiben erhalten (T-421) ----------

    [Fact]
    public async Task Given_eine_Lieferung_nach_dem_Zaehlen_When_die_Leitung_schliesst_Then_bleibt_sie_und_nur_die_gezaehlte_Differenz_wird_gebucht()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 5m);
        await MoveAsync(shop, shop.Oil, StockMovementKind.Correction, -40m);

        var waiting = await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{submitted.Id}", Ct);
        var closed = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/close");

        // 7 gezählt bei Soll 10, danach 5 geliefert: 12. Vom Öl stimmte alles, danach 40 ml verschüttet: 460.
        Assert.Equal([("Massageöl", 500m, 0m, 40m), ("Tuchmaske", 10m, 5m, 0m)], waiting.Lines.Select(l => (l.Name, l.Expected!.Value, l.BookedIn!.Value, l.BookedOut!.Value)));
        Assert.Equal((12m, 460m), (await QuantityAsync(shop, shop.Masks), await QuantityAsync(shop, shop.Oil)));
        Assert.Equal(-3m, Assert.Single(await Movements(shop), m => m.Kind == StockMovementKind.Count).Quantity);
        // Nach dem Abschluss stimmt das Soll noch, der Hinweis entfällt.
        Assert.Equal([(500m, null), (10m, (decimal?)null)], closed.Lines.Select(l => (l.Expected!.Value, l.BookedIn)));
    }

    [Fact]
    public async Task Given_eine_Lieferung_When_die_Menge_danach_neu_eingegeben_wird_Then_gilt_der_Bestand_mit_der_Lieferung()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 7m);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 5m);
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 12m);
        await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{started.Id}/submit");

        var closed = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{started.Id}/close");

        Assert.Equal(15m, Assert.Single(closed.Lines).Expected);
        Assert.Equal(12m, await QuantityAsync(shop, shop.Masks));
    }

    [Fact]
    public async Task Given_ohne_Netz_vor_der_Lieferung_gezaehlt_When_das_Handy_spaeter_sendet_Then_zaehlt_der_Zeitpunkt_des_Zaehlens_aber_nie_vor_dem_Start()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 5m);

        // Eine Stunde her, die Zählung läuft aber erst seit eben: Es gilt ihr Start, sonst wäre das Soll 0.
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 8m, ageSeconds: 3600);
        await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{started.Id}/submit");
        var closed = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{started.Id}/close");

        Assert.Equal(10m, Assert.Single(closed.Lines).Expected);
        Assert.Equal(13m, await QuantityAsync(shop, shop.Masks));
    }

    [Fact]
    public async Task Given_ein_negatives_Alter_When_die_Zeile_gespeichert_wird_Then_400()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);

        var response = await shop.Spa.Client.PutAsJsonAsync($"{Base(shop)}/count-sessions/{started.Id}/lines/{shop.Masks}", new StockCountLineInput(8m, -1), TestSpa.Json, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Given_eine_neuere_Inventur_am_PC_When_die_Zaehlung_vom_Handy_schliesst_Then_gilt_die_neuere_und_nichts_wird_doppelt_gebucht()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        await MoveAsync(shop, shop.Masks, StockMovementKind.Count, 6m);

        var waiting = await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{submitted.Id}", Ct);
        var closed = await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/close");
        using var export = await shop.Spa.Client.GetAsync($"{Base(shop)}/export?list=count&sessionId={submitted.Id}&format=xlsx", Ct);
        var sheet = await ExportResponses.SheetAsync(export, Ct);
        var pdf = PdfText.Text(await shop.Spa.Client.GetByteArrayAsync($"/api/locations/{shop.Spa.Location.Id}/stock-counts/{submitted.Id}/pdf", Ct));

        Assert.Equal([("Massageöl", false), ("Tuchmaske", true)], waiting.Lines.Select(l => (l.Name, l.RecountedSince)));
        // Auch danach ist zu sehen, dass die Zeile nicht gebucht ist: Export und Inventurliste nennen keine Differenz.
        Assert.Equal([false, true], closed.Lines.Select(l => l.RecountedSince));
        Assert.True(sheet.Row(3).Cell(7).IsEmpty());
        var words = string.Join(' ', pdf.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("neu gezählt", words, StringComparison.Ordinal);
        Assert.Contains("Summe der Differenzen (0 Positionen)", words, StringComparison.Ordinal);
        Assert.Equal(6m, await QuantityAsync(shop, shop.Masks));
        Assert.Single(await Movements(shop), m => m.Kind == StockMovementKind.Count);
    }

    [Fact]
    public async Task Given_mehr_verbraucht_als_gezaehlt_When_die_Leitung_schliesst_Then_scheitert_der_Abschluss_nicht_am_negativen_Bestand()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        await MoveAsync(shop, shop.Masks, StockMovementKind.Correction, -9m);

        await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/close");

        Assert.Equal(-2m, await QuantityAsync(shop, shop.Masks));
    }

    [Fact]
    public async Task Given_eine_Buchung_nach_dem_Zaehlen_When_das_Handy_weiterzaehlt_Then_bleibt_es_blind()
    {
        var shop = await ShopAsync();
        using var lena = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        var started = await StartAsync(lena, shop);
        await SetAsync(lena, shop, started.Id, shop.Masks, 7m);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 5m);

        var again = await StartAsync(lena, shop);

        var line = Assert.Single(again.Lines);
        Assert.Equal((null, null, null, false), (line.Expected, line.BookedIn, line.BookedOut, line.RecountedSince));
    }

    [Fact]
    public async Task Given_ohne_Netz_zwischen_zwei_Lieferungen_gezaehlt_When_das_Handy_sendet_Then_trennt_das_Alter_davor_und_danach()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 7m);
        await Task.Delay(4000, Ct);
        await MoveAsync(shop, shop.Masks, StockMovementKind.GoodsReceipt, 50m);
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 17m, ageSeconds: 2);

        var line = Assert.Single((await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{started.Id}", Ct)).Lines);

        Assert.Equal((17m, 50m), (line.Expected!.Value, line.BookedIn!.Value));
    }

    [Fact]
    public async Task Given_zwei_Handys_When_die_aeltere_Eingabe_spaeter_ankommt_Then_gilt_die_neuere()
    {
        var shop = await ShopAsync();
        var started = await StartAsync(shop.Spa.Client, shop);
        await Task.Delay(7000, Ct);
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 9m);

        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 6m, ageSeconds: 7);
        var kept = await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{started.Id}", Ct);
        await SetAsync(shop.Spa.Client, shop, started.Id, shop.Masks, 8m, ageSeconds: 1);
        var corrected = await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{started.Id}", Ct);

        // Eine Sekunde ist nur die Unschärfe des Weges: Dieselbe Hand hat sich berichtigt.
        Assert.Equal((9m, 8m), (Assert.Single(kept.Lines).Counted, Assert.Single(corrected.Lines).Counted));
    }

    [Fact]
    public async Task Given_ein_Termin_wird_erst_nach_dem_Abschluss_beendet_When_sein_Verbrauch_aelter_ist_Then_bleibt_die_Inventurliste_wie_gebucht()
    {
        var shop = await ShopAsync();
        var submitted = await SubmittedAsync(shop);
        await PostAsync<StockCountSessionDto>(shop.Spa.Client, $"{Base(shop)}/count-sessions/{submitted.Id}/close");
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(shop.Spa.TenantId);
            var db = scope.ServiceProvider.GetRequiredService<AispaDbContext>();
            db.StockMovements.Add(new StockMovement
            {
                ItemId = shop.Masks,
                LocationId = shop.Spa.Location.Id,
                StoragePlaceId = shop.Cabinet.Id,
                Kind = StockMovementKind.Consumption,
                Quantity = -4m,
                At = submitted.StartedAt.AddMinutes(-10),
            });
            await db.SaveChangesAsync(Ct);
        }

        var later = await shop.Spa.GetAsync<StockCountSessionDto>($"{Base(shop)}/count-sessions/{submitted.Id}", Ct);

        Assert.Equal(10m, later.Lines.Single(l => l.ItemId == shop.Masks).Expected);
    }

    private static Task<List<StockMovementDto>> MoveAsync(Shop shop, Guid itemId, StockMovementKind kind, decimal quantity) =>
        shop.Spa.PostAsync<List<StockMovementDto>>($"{Base(shop)}/movements", new StockMovementInput(itemId, kind, quantity, StoragePlaceId: shop.Cabinet.Id, Reason: "Test"), Ct);

    private static async Task<decimal> QuantityAsync(Shop shop, Guid itemId) =>
        (await shop.Spa.GetAsync<StoragePlaceLevelsDto>($"{Base(shop)}/storage-places/{shop.Cabinet.Id}/levels", Ct)).Items.Single(l => l.ItemId == itemId).Quantity;

    private sealed record Shop(TestSpa Spa, StoragePlaceDto Cabinet, Guid Masks, Guid Oil);

    private static string Base(Shop shop) => $"/api/stock/locations/{shop.Spa.Location.Id}";

    /// <summary>Raumschrank 2 mit 10 Tuchmasken und 500 ml Öl.</summary>
    private async Task<Shop> ShopAsync()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var cabinet = await spa.PostAsync<StoragePlaceDto>($"/api/stock/locations/{spa.Location.Id}/storage-places",
            new StoragePlaceInput("Raumschrank 2", null, StoragePlaceKind.Room, spa.RoomB.Id), Ct);
        var masks = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Tuchmaske", "Stück", 2m, 0m, null), Ct);
        var oil = await spa.PostAsync<StockItemDto>("/api/stock/items", new StockItemInput("Massageöl", "ml", 0.05m, 0m, null), Ct);
        foreach (var (item, quantity) in new[] { (masks, 10m), (oil, 500m) })
        {
            await spa.PostAsync<List<StockMovementDto>>($"/api/stock/locations/{spa.Location.Id}/movements",
                new StockMovementInput(item.Id, StockMovementKind.GoodsReceipt, quantity, StoragePlaceId: cabinet.Id), Ct);
        }

        return new(spa, cabinet, masks.Id, oil.Id);
    }

    /// <summary>Lena hat im Raumschrank 7 Tuchmasken (Soll 10) und 500 ml Öl (Soll 500) gezählt und abgeschickt.</summary>
    private async Task<StockCountSessionDto> SubmittedAsync(Shop shop)
    {
        using var lena = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [shop.Spa.Location.Id]);
        var started = await StartAsync(lena, shop);
        await SetAsync(lena, shop, started.Id, shop.Masks, 7m);
        await SetAsync(lena, shop, started.Id, shop.Oil, 500m);
        return await PostAsync<StockCountSessionDto>(lena, $"{Base(shop)}/count-sessions/{started.Id}/submit");
    }

    private static Task<StockCountSessionDto> StartAsync(HttpClient client, Shop shop) =>
        PostAsync<StockCountSessionDto>(client, $"{Base(shop)}/storage-places/{shop.Cabinet.Id}/count-sessions");

    private static async Task SetAsync(HttpClient client, Shop shop, Guid sessionId, Guid itemId, decimal counted, int? ageSeconds = null)
    {
        var response = await client.PutAsJsonAsync($"{Base(shop)}/count-sessions/{sessionId}/lines/{itemId}", new StockCountLineInput(counted, ageSeconds), TestSpa.Json, Ct);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<T> PostAsync<T>(HttpClient client, string url) =>
        await TestSpa.ReadAsync<T>(await client.PostAsync(url, null, Ct), Ct);

    private static async Task<List<StockMovementDto>> Movements(Shop shop)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return await shop.Spa.GetAsync<List<StockMovementDto>>(
            $"{Base(shop)}/movements?from={today.AddDays(-1):yyyy-MM-dd}&until={today.AddDays(1):yyyy-MM-dd}", Ct);
    }
}
