using System.Net;
using AispaStudio.Api.Data;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Sync;
using AispaStudio.Api.Tenancy;
using AispaStudio.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AispaStudio.Api.Tests;

/// <summary>Jeder Export hinterlässt eine Zeile im Verlauf („Export Kundenliste (Excel, 312 Zeilen) …“), damit die Leitung sieht, wer Daten herausgeholt hat.</summary>
public sealed class ExportLogTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ein_Export_steht_mit_Art_Format_und_Zeilenzahl_im_Verlauf()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        // Außerhalb eines Aufrufs gibt es keine angemeldete Person; der Kanal „Team“ ergibt „vom Team“ (die Endpunkte liefern „von Lena“).
        using var actor = ChangeActor.Use(ChangeChannel.Team);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            var log = scope.ServiceProvider.GetRequiredService<ExportLog>();
            await log.RecordAsync("Kundenliste", ExportFormat.Xlsx, 312, "Suche „Huber“", Ct);
            await log.RecordAsync("Newsletter-Liste", ExportFormat.Csv, 40, null, Ct);
        }

        var history = await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct);

        Assert.Equal(2, history.Count);
        Assert.Equal("Export Newsletter-Liste (CSV, 40 Zeilen) vom Team", history[0].Text);
        Assert.Equal("Export Kundenliste (Excel, 312 Zeilen, Suche „Huber“) vom Team", history[1].Text);
    }

    [Fact]
    public async Task Das_Protokoll_sieht_nur_die_Leitung_und_nur_den_eigenen_Mandanten()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        using var actor = ChangeActor.Use(ChangeChannel.Team);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(other.TenantId);
            await scope.ServiceProvider.GetRequiredService<ExportLog>().RecordAsync("Kundenliste", ExportFormat.Vcf, 3, null, Ct);
        }

        Assert.Empty(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct));
        Assert.Equal("Export Kundenliste (vCard, 3 Zeilen) vom Team", Assert.Single(await other.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct)).Text);

        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.GetAsync("/api/exports/history", Ct)).StatusCode);
    }

    [Fact]
    public void Formate_haben_Namen_fuer_den_Verlauf_und_Inhaltstypen()
    {
        Assert.Equal(("Excel", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"), (ExportFiles.Label(ExportFormat.Xlsx), ExportFiles.ContentType(ExportFormat.Xlsx)));
        Assert.Equal(("CSV", "text/csv; charset=utf-8"), (ExportFiles.Label(ExportFormat.Csv), ExportFiles.ContentType(ExportFormat.Csv)));
        Assert.Equal(("Portal-CSV", "text/csv; charset=utf-8"), (ExportFiles.Label(ExportFormat.Portal), ExportFiles.ContentType(ExportFormat.Portal)));
        Assert.Equal(("vCard", "text/vcard; charset=utf-8"), (ExportFiles.Label(ExportFormat.Vcf), ExportFiles.ContentType(ExportFormat.Vcf)));
        Assert.Equal(("iCal", "text/calendar; charset=utf-8"), (ExportFiles.Label(ExportFormat.Ics), ExportFiles.ContentType(ExportFormat.Ics)));
    }

    [Fact]
    public async Task Der_Verlauf_zeigt_der_Leitung_Exporte_und_findet_sie_ueber_ihren_Namen_die_Rezeption_sieht_keine()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var reception = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        (await spa.Client.GetAsync("/api/customers/export?format=xlsx", Ct)).EnsureSuccessStatusCode();
        var path = $"/api/locations/{spa.Location.Id}/history";

        var entry = Assert.Single((await spa.GetAsync<ActivityPage>($"{path}?kinds=Exported&kinds=Imported", Ct)).Items);
        Assert.Equal(ActivityKind.Exported, entry.Kind);
        Assert.StartsWith("Kundenliste (Excel", entry.Text, StringComparison.Ordinal);
        Assert.Equal(entry.Seq, Assert.Single((await spa.GetAsync<ActivityPage>($"{path}?search=kundenliste", Ct)).Items).Seq);

        Assert.Equal(HttpStatusCode.Forbidden, (await reception.GetAsync($"{path}?kinds=Exported", Ct)).StatusCode);
        var all = await reception.GetFromJsonAsync<ActivityPage>(path, TestSpa.Json, Ct);
        Assert.DoesNotContain(all!.Items, i => i.Kind is ActivityKind.Exported or ActivityKind.Imported);
        Assert.DoesNotContain(ActivityKind.Exported, all.KindCounts!.Keys);
    }

    [Fact]
    public async Task Mit_Bestaetigung_nach_dem_Speichern_steht_der_Export_erst_danach_und_nur_einmal_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        var receipt = await FetchWithReceiptAsync(spa.Client);
        Assert.Empty(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(spa.Client, receipt)).StatusCode);
        }

        Assert.StartsWith("Export Kundenliste (Excel", Assert.Single(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct)).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Beleg_gilt_nur_fuer_die_Person_die_die_Datei_geholt_hat_und_nur_unveraendert()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var other = await TestSpa.CreateAsync(fixture, Ct);
        using var colleague = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Reception, [spa.Location.Id]);
        var receipt = await FetchWithReceiptAsync(spa.Client);

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(other.Client, receipt)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(colleague, receipt)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(spa.Client, receipt[..^4] + "AAAA")).StatusCode);
        Assert.Empty(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct));
        Assert.Empty(await other.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct));
    }

    [Fact]
    public async Task Ein_langer_Filter_wird_gekuerzt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var actor = ChangeActor.Use(ChangeChannel.Team);
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
            await scope.ServiceProvider.GetRequiredService<ExportLog>().RecordAsync("Terminliste", ExportFormat.Csv, 1, new string('x', 400), Ct);
        }

        Assert.Contains("xxx…)", Assert.Single(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct)).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("&list=newsletter")]
    public async Task Der_Suchtext_der_Kundenliste_steht_nicht_im_Protokoll(string list)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        (await spa.Client.GetAsync($"/api/customers/export?format=xlsx&search=Huber{list}", Ct)).EnsureSuccessStatusCode();

        var text = Assert.Single(await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct)).Text;
        Assert.Contains("mit Suche)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Huber", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Der_Export_eines_Kontakts_nennt_den_Gast_bis_er_anonymisiert_ist_und_danach_nirgends_mehr(bool confirmsAfterwards)
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var name = spa.Customer.LastName;
        var vcard = $"/api/customers/{spa.Customer.Id}/vcard";
        (await spa.Client.GetAsync(vcard, Ct)).EnsureSuccessStatusCode();
        var late = confirmsAfterwards ? await FetchWithReceiptAsync(spa.Client, vcard) : null;
        var history = $"/api/locations/{spa.Location.Id}/history?kinds=Exported";

        var before = Assert.Single((await spa.GetAsync<ActivityPage>($"{history}&search={name}", Ct)).Items);
        Assert.Contains(name, before.CustomerName, StringComparison.Ordinal);
        Assert.StartsWith("Kontakt (vCard, 1 Zeile)", before.Text, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await spa.Client.PostAsync($"/api/customers/{spa.Customer.Id}/anonymize", null, Ct)).StatusCode);
        if (late is not null)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ConfirmAsync(spa.Client, late)).StatusCode);
        }

        var after = (await spa.GetAsync<ActivityPage>(history, Ct)).Items;
        Assert.Equal(confirmsAfterwards ? 2 : 1, after.Count);
        Assert.All(after, i => Assert.Equal("Gelöschter Gast", i.CustomerName));
        Assert.Empty((await spa.GetAsync<ActivityPage>($"{history}&search={name}", Ct)).Items);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().Use(spa.TenantId);
        var pattern = $"%{name}%";
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<AispaDbContext>().Database.SqlQuery<int>($"""
            SELECT ((SELECT count(*) FROM aispa."Exports" e WHERE e::text ILIKE {pattern})
                  + (SELECT count(*) FROM sync.history h WHERE h.table_name = 'Exports' AND h::text ILIKE {pattern}))::int AS "Value"
            """).SingleAsync(Ct));
    }

    [Fact]
    public async Task Ohne_Beleg_ist_die_Bestaetigung_eine_ungueltige_Eingabe()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, (await spa.Client.PostAsJsonAsync("/api/exports/confirm", new { }, Ct)).StatusCode);
    }

    private static async Task<string> FetchWithReceiptAsync(HttpClient client, string path = "/api/customers/export?format=xlsx")
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(ExportConfirmation.RequestHeader, ExportConfirmation.AfterSave);
        var response = await client.SendAsync(request, Ct);
        response.EnsureSuccessStatusCode();
        return Assert.Single(response.Headers.GetValues(ExportConfirmation.ReceiptHeader));
    }

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, string receipt) =>
        client.PostAsJsonAsync("/api/exports/confirm", new ExportConfirmation(receipt), Ct);
}
