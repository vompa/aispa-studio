using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using static AispaStudio.Desktop.Tests.ReportSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 102 (Ä191): native Masken „Kosten“ und „Betriebsinfo“ nach web/src/costs und web/src/businessinfo. Die Zahlen kommen fest aus dem Stub; ihre Rechnung prüfen die API-Tests.</summary>
public sealed class AdminCostsBusinessInfoTests
{
    private sealed class OctoberTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 10, 15, 8, 0, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static T Sent<T>(StubApi api, string route) => JsonSerializer.Deserialize<T>(api.Calls.Single(c => c.Route == route).Body!, ApiClient.Json)!;

    private static async Task<CostsViewModel> Costs(StubApi api, CurrentUser? user = null)
    {
        var costs = new CostsViewModel(api.Client(), user ?? TestData.Owner(), new OctoberTime());
        await costs.EnsureLoadedAsync();
        return costs;
    }

    private static async Task<BusinessInfoViewModel> BusinessInfo(StubApi api, CurrentUser? user = null)
    {
        var info = new BusinessInfoViewModel(api.Client(), user ?? TestData.Owner());
        await info.EnsureLoadedAsync();
        return info;
    }

    [Fact]
    public async Task Kosten_zeigen_die_Vollkosten_der_API_fuer_den_laufenden_Monat()
    {
        var api = AddCosts(new StubApi(), "2026-10");

        var costs = await Costs(api);

        Assert.Contains(api.Calls, c => c.Route == $"GET /api/costs/locations/{LocationId}/analysis?month=2026-10");
        var row = Assert.Single(costs.Rows);
        Assert.Equal("20,80 € (27,73 %)", row.Margin);
        Assert.Equal(65m, costs.PlannedUtilization);
        Assert.False(costs.HasUnsavedChanges);
    }

    [Fact]
    public async Task Am_Standort_mit_Franken_stehen_die_Kosten_in_Franken()
    {
        var api = AddCosts(new StubApi(), "2026-10").On("GET /api/locations", new List<LocationDto> { StockSample.Vienna with { Currency = "CHF" } });

        var costs = await Costs(api);

        var row = Assert.Single(costs.Rows);
        Assert.Equal(("CHF 20.80 (27,73 %)", "CHF 30.00"), (row.Margin, row.Staff));
        Assert.Equal("Standard-Stundensatz (CHF)", costs.StaffHourlyLabel);
        Assert.Equal("Arbeitgeberkosten pro bezahlter Stunde in CHF. Leer: Standard-Stundensatz.", costs.StaffCostHint);
    }

    [Fact]
    public async Task Kosten_ohne_Recht_auf_Stundensaetze_zeigen_die_Seite_mit_Hinweis_statt_eines_Fehlers()
    {
        var api = AddCosts(new StubApi(), "2026-10")
            .On($"GET /api/costs/locations/{LocationId}/employees", new { }, System.Net.HttpStatusCode.Forbidden);

        var costs = await Costs(api, TestData.Reception());

        Assert.Null(costs.LoadError);
        Assert.True(costs.IsLoaded);
        Assert.NotEmpty(costs.Rows);
        Assert.NotEmpty(costs.Rooms);
        Assert.True(costs.ShowsNoHourlyRates);
        Assert.Empty(costs.Employees);
    }

    [Fact]
    public async Task Kosten_ohne_Standortrecht_zeigen_Striche_statt_der_Materialbetraege_und_melden_es()
    {
        var full = CostAnalysis("2026-10");
        var row = full.Treatments[0];
        var hidden = full with
        {
            MaterialAmountsHidden = true,
            Treatments = [row with { Material = null, Total = null, Margin = null, MarginPercent = null, ContributionTotal = null, Parts = [row.Parts[0] with { Amount = null }] }],
        };
        var api = AddCosts(new StubApi(), "2026-10").On($"GET /api/costs/locations/{LocationId}/analysis?month=2026-10", hidden);

        var costs = await Costs(api, TestData.Reception());

        Assert.True(costs.MaterialAmountsHidden);
        var shown = Assert.Single(costs.Rows);
        Assert.Equal(["–", "–", "–", "–", "–"], new[] { shown.Material, shown.Total, shown.Margin, shown.Contribution, shown.Parts[0].Amount });
        Assert.Equal(("30,00 €", "30 ml Massageöl"), (shown.Staff, shown.Parts[0].Basis));
        Assert.Contains("nicht freigegeben", shown.SpokenName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kosten_speichern_Saetze_und_nur_die_geaenderten_Raeume_und_Personen()
    {
        var settingsRoute = $"PUT /api/costs/locations/{LocationId}/settings";
        var roomRoute = $"PUT /api/costs/rooms/{RoomId}";
        var personRoute = $"PUT /api/costs/employees/{PersonId}";
        var api = AddCosts(new StubApi(), "2026-10")
            .On(settingsRoute, CostSettings())
            .On(roomRoute, RoomCost())
            .On(personRoute, EmployeeCost());
        var costs = await Costs(api);

        costs.PlannedUtilization = 70m;
        Assert.True(costs.HasUnsavedChanges);
        Assert.True(await costs.SaveChangesAsync());

        Assert.Equal(70, Sent<LocationCostSettingsDto>(api, settingsRoute).PlannedUtilizationPercent);
        Assert.DoesNotContain(api.Calls, c => c.Route == roomRoute || c.Route == personRoute);
    }

    [Fact]
    public async Task Kosten_lehnen_eine_Auslastung_ausserhalb_der_Grenzen_ab_und_senden_nichts()
    {
        var settingsRoute = $"PUT /api/costs/locations/{LocationId}/settings";
        var api = AddCosts(new StubApi(), "2026-10").On(settingsRoute, CostSettings());
        var costs = await Costs(api);

        costs.PlannedUtilization = 0m;

        Assert.False(await costs.SaveChangesAsync());
        Assert.NotNull(costs.UtilizationError);
        Assert.DoesNotContain(api.Calls, c => c.Route == settingsRoute);
    }

    [Fact]
    public async Task Betriebsinfo_legt_einen_Eintrag_an_und_verlangt_Bezeichnung_und_Erreichbarkeit()
    {
        var created = Contact() with { Id = Guid.NewGuid(), Designation = "Installateur" };
        var api = AddBusinessInfo(new StubApi()).On("POST /api/business-contacts", created);
        var info = await BusinessInfo(api);

        await info.NewCommand.ExecuteAsync(null);
        Assert.False(await info.SaveChangesAsync());
        Assert.NotNull(info.DesignationError);
        Assert.DoesNotContain(api.Calls, c => c.Route == "POST /api/business-contacts");

        info.Designation = "Installateur";
        info.Phone = "+43 1 234 56 10";
        Assert.True(await info.SaveChangesAsync());

        var sent = Sent<BusinessContactInput>(api, "POST /api/business-contacts");
        Assert.Equal("Installateur", sent.Designation);
        Assert.Equal("+43 1 234 56 10", sent.Phone);
        Assert.True(sent.AllLocations);
    }

    [Fact]
    public async Task Betriebsinfo_Mitarbeitende_sehen_ohne_Recht_kein_Archiv()
    {
        var api = AddBusinessInfo(new StubApi());

        var info = await BusinessInfo(api, TestData.Reception());

        Assert.False(info.CanManage);
        Assert.Contains(api.Calls, c => c.Route == "GET /api/business-contacts?includeArchived=false");
        Assert.DoesNotContain(api.Calls, c => c.Route == "GET /api/business-contacts?includeArchived=true");
    }

    [Fact]
    public async Task Betriebsinfo_archiviert_einen_Eintrag_erst_nach_der_Rueckfrage()
    {
        var route = $"POST /api/business-contacts/{ContactId}/archive";
        var api = AddBusinessInfo(new StubApi()).On(route, Contact(archived: true));
        var info = await BusinessInfo(api);
        var dialogs = new FakeDialogs();
        info.Dialogs = dialogs;
        info.SelectedRow = info.Rows.Single(r => r.Id == ContactId);
        await Task.Yield();
        Assert.False(info.HasUnsavedChanges);

        await info.ArchiveCommand.ExecuteAsync(null);
        Assert.Single(dialogs.Asked);
        Assert.DoesNotContain(api.Calls, c => c.Route == route);

        dialogs.Answer(ConfirmChoice.Confirmed);
        await info.ArchiveCommand.ExecuteAsync(null);

        Assert.Contains(api.Calls, c => c.Route == route);
        Assert.Equal("Archiviert.", info.Message);
    }

    [Fact]
    public async Task Kosten_speichern_nach_einem_Ladefehler_nichts_auf_den_neuen_Standort()
    {
        var api = AddCosts(new StubApi(), "2026-10");
        var costs = await Costs(api);
        var other = costs.Locations.Single(l => l.Id != LocationId);
        var settingsRoute = $"PUT /api/costs/locations/{other.Id}/settings";
        api.On(settingsRoute, CostSettings())
            .On($"GET /api/costs/locations/{other.Id}/analysis?month=2026-10", new { }, System.Net.HttpStatusCode.InternalServerError)
            .On($"GET /api/costs/locations/{other.Id}/settings", new { }, System.Net.HttpStatusCode.InternalServerError)
            .On($"GET /api/costs/locations/{other.Id}/rooms", new { }, System.Net.HttpStatusCode.InternalServerError)
            .On($"GET /api/costs/locations/{other.Id}/employees", new { }, System.Net.HttpStatusCode.InternalServerError);

        costs.SelectedLocation = other;
        await Task.Yield();

        Assert.NotNull(costs.LoadError);
        Assert.Empty(costs.Rows);
        Assert.False(await costs.SaveChangesAsync());
        Assert.DoesNotContain(api.Calls, c => c.Route == settingsRoute);
    }

    [Fact]
    public async Task Kosten_ein_Monatswechsel_waehrend_des_Standortwechsels_laesst_die_Saetze_des_neuen_Standorts_ankommen()
    {
        var api = AddCosts(new StubApi(), "2026-10");
        var costs = await Costs(api);
        var other = costs.Locations.Single(l => l.Id != LocationId);
        var gate = new TaskCompletionSource();
        api.On($"GET /api/costs/locations/{other.Id}/analysis?month=2026-10", CostAnalysis("2026-10"))
            .On($"GET /api/costs/locations/{other.Id}/analysis?month=2026-09", CostAnalysis("2026-09"))
            .On($"GET /api/costs/locations/{other.Id}/settings", CostSettings() with { PlannedUtilizationPercent = 50 })
            .On($"GET /api/costs/locations/{other.Id}/rooms", new List<RoomCostDto>())
            .On($"GET /api/costs/locations/{other.Id}/employees", new List<EmployeeCostDto>())
            .Hold($"GET /api/costs/locations/{other.Id}/settings", gate.Task);

        costs.SelectedLocation = other;
        costs.SelectedMonth = costs.Months[1];
        gate.SetResult();
        for (var i = 0; i < 100 && costs.PlannedUtilization != 50; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(50m, costs.PlannedUtilization);
        Assert.False(costs.HasUnsavedChanges);
    }

    [Fact]
    public async Task Kosten_laden_beim_erneuten_Oeffnen_neu_und_lassen_Ungespeichertes_stehen()
    {
        var route = $"GET /api/costs/locations/{LocationId}/analysis?month=2026-10";
        var api = AddCosts(new StubApi(), "2026-10");
        var costs = await Costs(api);
        var row = CostAnalysis("2026-10").Treatments[0];

        api.On(route, CostAnalysis("2026-10") with { Treatments = [row with { Margin = 30m, MarginPercent = 40m }] });
        await costs.EnsureLoadedAsync();
        Assert.Equal("30,00 € (40 %)", Assert.Single(costs.Rows).Margin);

        costs.PlannedUtilization = 70m;
        api.On(route, CostAnalysis("2026-10") with { Treatments = [row with { Margin = 15m, MarginPercent = 20m }] });
        await costs.EnsureLoadedAsync();
        Assert.Equal("15,00 € (20 %)", Assert.Single(costs.Rows).Margin);
        Assert.Equal(70m, costs.PlannedUtilization);
    }

    [Fact]
    public async Task Kosten_nach_dem_Verwerfen_gibt_es_sofort_nichts_Ungespeichertes_mehr()
    {
        var costs = await Costs(AddCosts(new StubApi(), "2026-10"));
        costs.PlannedUtilization = 70m;
        Assert.True(costs.HasUnsavedChanges);

        costs.Discard();

        Assert.False(costs.HasUnsavedChanges);
    }

    [Fact]
    public async Task Betriebsinfo_fragt_bei_offenen_Aenderungen_vor_Archivieren_und_Archivierte_zeigen_nach()
    {
        var route = $"POST /api/business-contacts/{ContactId}/archive";
        var api = AddBusinessInfo(new StubApi()).On(route, Contact(archived: true));
        var info = await BusinessInfo(api);
        var dialogs = new FakeDialogs();
        info.Dialogs = dialogs;
        info.SelectedRow = info.Rows.Single(r => r.Id == ContactId);
        await Task.Yield();
        info.Designation = "Geändert";
        Assert.True(info.HasUnsavedChanges);

        await info.ArchiveCommand.ExecuteAsync(null);
        Assert.Single(dialogs.Asked);
        Assert.DoesNotContain(api.Calls, c => c.Route == route);

        info.ShowArchived = true;
        await Task.Yield();
        Assert.Equal(2, dialogs.Asked.Count);
        Assert.Equal("Geändert", info.Designation);
        Assert.DoesNotContain(api.Calls, c => c.Route == "GET /api/business-contacts?includeArchived=true");
    }

    [Fact]
    public async Task Blendet_die_Suche_den_offenen_Eintrag_aus_ist_seine_Zeile_nach_dem_Zuruecksetzen_wieder_gewaehlt()
    {
        var first = ReportSample.Contact();
        var second = ReportSample.Contact() with { Id = Guid.NewGuid(), Designation = "Installateur", Company = "Rohr", ContactPerson = null, Responsibility = null, Insurer = null };
        var info = await BusinessInfo(AddBusinessInfo(new StubApi()).On("GET /api/business-contacts?includeArchived=false", new List<BusinessContactDto> { first, second }));
        Assert.Equal(first.Id, info.SelectedRow?.Id);

        info.Query = "installateur";
        Assert.Equal((null, first.Designation), (info.SelectedRow?.Id, info.HeadingText));
        info.ResetFiltersCommand.Execute(null);

        Assert.Equal((first.Id, first.Designation), (info.SelectedRow?.Id, info.HeadingText));
    }

    [Fact]
    public async Task Eine_verspaetete_Antwort_mit_Archivierten_zaehlt_nach_dem_Ausschalten_nicht_mit()
    {
        var gate = new TaskCompletionSource();
        var contact = ReportSample.Contact();
        var api = AddBusinessInfo(new StubApi())
            .On("GET /api/business-contacts?includeArchived=false", new List<BusinessContactDto> { contact })
            .On("GET /api/business-contacts?includeArchived=true", new List<BusinessContactDto> { contact, contact with { Id = Guid.NewGuid(), IsArchived = true } })
            .Hold("GET /api/business-contacts?includeArchived=true", gate.Task);
        var info = await BusinessInfo(api);

        info.ShowArchived = true;
        info.ShowArchived = false;
        gate.SetResult();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal("1 Eintrag", info.CountText);
        Assert.Single(info.Rows);
    }
}
