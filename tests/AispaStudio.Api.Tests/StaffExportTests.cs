using System.Net;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Listen des Personals als Excel (Export/Import, Aufgabe D): Stundenliste je Person und Monat, Abwesenheiten eines Zeitraums und Dienstplan der Woche mit Tagen
/// als Zeilen und Personen als Spalten; nur für die Leitung, ein fremder Mandant sieht nichts. Anna und Ben arbeiten laut Wochenmuster montags 9 bis 17 Uhr.
/// </summary>
public sealed class StaffExportTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Montag in der Vergangenheit, damit Zeiten erfasst werden dürfen.</summary>
    private static readonly DateOnly Past = new(2026, 6, 1);

    private static string Base(TestSpa spa) => $"/api/locations/{spa.Location.Id}/staff/export";

    private static async Task PlanAsync(TestSpa spa, Guid employeeId, DateOnly date, RosterEntry entry) =>
        _ = await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{employeeId}/{date:yyyy-MM-dd}", new RosterDayInput([entry], null), Ct);

    [Fact]
    public async Task Stundenliste_eines_Monats_mit_Soll_Ist_und_Differenz()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var added = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/time-records",
            new TimeRecordInput(spa.Ben.Id, TestSpa.At(9, 0, Past), TestSpa.At(17, 30, Past), "Stempeln vergessen"), TestSpa.Json, Ct);
        added.EnsureSuccessStatusCode();

        using var response = await spa.Client.GetAsync($"{Base(spa)}?list=hours&month=2026-06&employeeId={spa.Ben.Id}&format=xlsx", Ct);
        var sheet = await ExportResponses.SheetAsync(response, Ct);

        Assert.Equal("Stundenliste_2026-06-01.xlsx", ExportResponses.FileName(response));
        Assert.Equal(["Person", "Tag", "Soll (Stunden)", "Ist (Stunden)", "Pause (Minuten)", "Differenz (Stunden)"], ExportResponses.Headers(sheet));
        // Fünf Montage im Juni 2026, jeder mit 8 Stunden Soll; gestempelt nur am 1. Juni.
        Assert.Equal(6, sheet.LastRowUsed()!.RowNumber());
        var first = sheet.Row(2);
        Assert.Equal(("Ben", new DateTime(2026, 6, 1), 8d, 8.5d, 0.5d),
            (first.Cell(1).GetString(), first.Cell(2).GetDateTime(), first.Cell(3).GetDouble(), first.Cell(4).GetDouble(), first.Cell(6).GetDouble()));
        Assert.Equal((new DateTime(2026, 6, 8), 0d, -8d), (sheet.Row(3).Cell(2).GetDateTime(), sheet.Row(3).Cell(4).GetDouble(), sheet.Row(3).Cell(6).GetDouble()));

        var history = await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct);
        Assert.Equal("Export Stundenliste (Excel, 5 Zeilen, Juni 2026) von Test Person", Assert.Single(history).Text);
    }

    [Fact]
    public async Task Abwesenheiten_als_Spannen_und_Dienstplan_der_Woche_mit_Tagen_als_Zeilen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var vacation = new RosterEntry(RosterKind.Vacation, null, null, null);
        await PlanAsync(spa, spa.Anna.Id, TestSpa.Monday.AddDays(1), vacation);
        await PlanAsync(spa, spa.Anna.Id, TestSpa.Monday.AddDays(2), vacation);
        await PlanAsync(spa, spa.Ben.Id, TestSpa.Monday, new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(10, 0), new TimeOnly(14, 0)));
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Tuesday], Ct);
        await PlanAsync(spa, spa.Ben.Id, TestSpa.Monday.AddDays(1), new RosterEntry(RosterKind.Work, graz.Id, new TimeOnly(10, 0), new TimeOnly(14, 0)));

        using var absences = await spa.Client.GetAsync($"{Base(spa)}?list=absences&from=2027-03-01&until=2027-03-31&format=xlsx", Ct);
        using var roster = await spa.Client.GetAsync($"{Base(spa)}?list=roster&from=2027-03-01&format=xlsx", Ct);
        var absenceSheet = await ExportResponses.SheetAsync(absences, Ct);
        var rosterSheet = await ExportResponses.SheetAsync(roster, Ct);

        Assert.Equal(["Person", "Art", "Von", "Bis", "Tage"], ExportResponses.Headers(absenceSheet));
        Assert.Equal(2, absenceSheet.LastRowUsed()!.RowNumber());
        var row = absenceSheet.Row(2);
        Assert.Equal(("Anna", "Urlaub", new DateTime(2027, 3, 2), new DateTime(2027, 3, 3), 2d),
            (row.Cell(1).GetString(), row.Cell(2).GetString(), row.Cell(3).GetDateTime(), row.Cell(4).GetDateTime(), row.Cell(5).GetDouble()));

        Assert.Equal("Dienstplan_2027-03-01.xlsx", ExportResponses.FileName(roster));
        Assert.Equal(["Tag", "Anna", "Ben", "Besetzung"], ExportResponses.Headers(rosterSheet));
        var (monday, tuesday, wednesday, sunday, hours) = (rosterSheet.Row(2), rosterSheet.Row(3), rosterSheet.Row(4), rosterSheet.Row(8), rosterSheet.Row(9));
        Assert.Equal(("Mo. 01.03.2027", "9:00–17:00", "10:00–14:00", 2d), (monday.Cell(1).GetString(), monday.Cell(2).GetString(), monday.Cell(3).GetString(), monday.Cell(4).GetDouble()));
        // Urlaub und ein Dienst in Graz zählen nicht zur Besetzung in Wien; der Dienst in Graz trägt den Standort in der Zelle.
        Assert.Equal(("Di. 02.03.2027", "Urlaub", "10:00–14:00 Graz", 0d), (tuesday.Cell(1).GetString(), tuesday.Cell(2).GetString(), tuesday.Cell(3).GetString(), tuesday.Cell(4).GetDouble()));
        Assert.Equal(("Mi. 03.03.2027", "Urlaub", ""), (wednesday.Cell(1).GetString(), wednesday.Cell(2).GetString(), wednesday.Cell(3).GetString()));
        Assert.Equal(("So. 07.03.2027", "Stunden", 8d, 8d), (sunday.Cell(1).GetString(), hours.Cell(1).GetString(), hours.Cell(2).GetDouble(), hours.Cell(3).GetDouble()));
        Assert.Equal(9, rosterSheet.LastRowUsed()!.RowNumber());

        using var csv = await spa.Client.GetAsync($"{Base(spa)}?list=roster&from=2027-03-01&format=csv", Ct);
        var lines = (await csv.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["Tag;Anna;Ben;Besetzung", "Mo. 01.03.2027;9:00–17:00;10:00–14:00;2", "Di. 02.03.2027;Urlaub;10:00–14:00 Graz;0"], lines[..3]);
        Assert.Equal("Stunden;8;8;", lines[^1]);

        // Mit employeeId (Personenkarte) steht nur diese Person in der Datei, ohne „Besetzung“: eine Person allein sagt nichts über die Besetzung des Standorts (Handtest T-346).
        using var one = await spa.Client.GetAsync($"{Base(spa)}?list=roster&from=2027-03-01&employeeId={spa.Ben.Id}&format=csv", Ct);
        var oneLines = (await one.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["Tag;Ben", "Mo. 01.03.2027;10:00–14:00"], oneLines[..2]);
        Assert.Equal("Stunden;8", oneLines[^1]);

        // Eine Person, die nur in Graz arbeitet, hat mit employeeId auch für Wien ihre Spalte.
        var eva = await spa.CreateEmployeeAsync("Eva", [spa.Massage.Id], graz.Id, Ct);
        using var elsewhere = await spa.Client.GetAsync($"{Base(spa)}?list=roster&from=2027-03-01&employeeId={eva.Id}&format=csv", Ct);
        Assert.StartsWith("Tag;Eva\r\n", (await elsewhere.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF'), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nur_die_Leitung_und_nur_der_eigene_Mandant()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        using var manager = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Manager, [spa.Location.Id]);
        using var stranger = await TestUsers.ClientAsync(fixture, Ct);
        var path = $"{Base(spa)}?list=roster&from=2027-03-01&format=xlsx";

        using var forManager = await manager.GetAsync(path, Ct);
        using var forStranger = await stranger.GetAsync(path, Ct);
        using var noMonth = await spa.Client.GetAsync($"{Base(spa)}?list=hours&format=xlsx", Ct);
        using var noWeek = await spa.Client.GetAsync($"{Base(spa)}?list=roster&format=csv", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, forManager.StatusCode);
        Assert.Contains(forStranger.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.BadRequest), (noMonth.StatusCode, noWeek.StatusCode));
    }

    // Rot, wenn eine Geschäftsführung ohne Zugang zu Graz den Krankenstand einer Person liest, die nur dort arbeitet.
    [Fact]
    public async Task Abwesenheiten_einer_Person_von_einem_fremden_Standort_sieht_nur_wer_diesen_Standort_sieht()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var graz = await spa.CreateLocationAsync("Graz", [DayOfWeek.Tuesday], Ct);
        var eva = await spa.CreateEmployeeAsync("Eva", [spa.Massage.Id], graz.Id, Ct);
        var sick = new RosterEntry(RosterKind.Sick, null, null, null);
        await PlanAsync(spa, eva.Id, TestSpa.Monday, sick);
        await PlanAsync(spa, spa.Anna.Id, TestSpa.Monday, sick);
        // Eva hat in Wien einmal ausgeholfen: Damit steht sie in der Liste des Standorts, ihr Krankenstand aber nicht.
        var helped = await spa.Client.PostAsJsonAsync($"/api/locations/{spa.Location.Id}/time-records",
            new TimeRecordInput(eva.Id, TestSpa.At(9, 0, Past), TestSpa.At(12, 0, Past), "Aushilfe"), TestSpa.Json, Ct);
        helped.EnsureSuccessStatusCode();
        using var viennaOnly = await TestUsers.ClientAsync(fixture, Ct, StaffRole.GeneralManager, [spa.Location.Id]);

        foreach (var list in new[] { "list=roster&from=2027-03-01", "list=absences&from=2027-03-01&until=2027-03-31" })
        {
            foreach (var path in new[] { $"{Base(spa)}/preview?{list}", $"{Base(spa)}?{list}&format=csv" })
            {
                Assert.DoesNotContain("Krankenstand", await TextAsync(viennaOnly, $"{path}&employeeId={eva.Id}"), StringComparison.Ordinal);
                Assert.DoesNotContain("Eva", await TextAsync(viennaOnly, path), StringComparison.Ordinal);
                Assert.Contains("Krankenstand", await TextAsync(viennaOnly, $"{path}&employeeId={spa.Anna.Id}"), StringComparison.Ordinal);
                Assert.Contains("Krankenstand", await TextAsync(spa.Client, $"{path}&employeeId={eva.Id}"), StringComparison.Ordinal);
            }
        }

        static async Task<string> TextAsync(HttpClient client, string path)
        {
            using var response = await client.GetAsync(path, Ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(Ct);
        }
    }

    [Fact]
    public async Task Die_Vorschau_zeigt_dieselben_Zeilen_wie_die_CSV_Datei_auch_bei_Urlaub_und_Entwurf_am_selben_Tag_und_ist_nicht_im_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var tuesday = TestSpa.Monday.AddDays(1);
        await PlanAsync(spa, spa.Anna.Id, tuesday, new RosterEntry(RosterKind.Vacation, null, null, null));
        _ = await spa.PutAsync<RosterDayResult>($"/api/locations/{spa.Location.Id}/roster/{spa.Anna.Id}/{tuesday:yyyy-MM-dd}",
            new RosterDayInput([new RosterEntry(RosterKind.Work, spa.Location.Id, new TimeOnly(10, 0), new TimeOnly(12, 0))], null, true), Ct);

        var roster = await spa.GetAsync<ExportPreview>($"{Base(spa)}/preview?list=roster&from=2027-03-01", Ct);
        var absences = await spa.GetAsync<ExportPreview>($"{Base(spa)}/preview?list=absences&from=2027-03-01&until=2027-03-31", Ct);
        var history = await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct);
        using var csv = await spa.Client.GetAsync($"{Base(spa)}?list=roster&from=2027-03-01&format=csv", Ct);
        var lines = (await csv.Content.ReadAsStringAsync(Ct)).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Empty(history);
        string[] expected = [string.Join(';', roster.Columns), .. roster.Rows.Select(r => string.Join(';', r))];
        Assert.Equal(expected, lines);
        Assert.Equal("10:00–12:00 (Entwurf)", roster.Rows[1][1]);
        Assert.Equal(["Person", "Art", "Von", "Bis", "Tage"], absences.Columns);
        Assert.Equal(["Anna", "Urlaub", "02.03.2027", "02.03.2027", "1"], Assert.Single(absences.Rows));
    }
}
