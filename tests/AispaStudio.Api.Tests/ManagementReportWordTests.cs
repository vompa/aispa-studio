using System.Globalization;
using System.Net;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Reporting;
using AispaStudio.Contracts;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Management-Bericht als Word-Datei (T-095, Paket D3): aus demselben Berichtskern wie PDF und Arbeitsmappe, mit dem Open XML SDK zurückgelesen. Der Verlauf steht als Tabelle,
/// nach jeder Kennzahlen-Gruppe folgt „Anmerkungen:“, die Fußzeile trägt die Seitenzahl, der KI-Text nie ohne seinen Hinweis.
/// </summary>
public sealed class ManagementReportWordTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Bericht_als_Word_mit_Titel_Kennzahl_Anmerkungen_und_Seitenzahl_im_Export_Protokoll()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        var report = await spa.GetAsync<ManagementReportDto>($"{root}?from=2027-03-01&until=2027-03-07", Ct);

        using var response = await spa.Client.GetAsync($"{root}/export?from=2027-03-01&until=2027-03-07&format=docx", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(WordDocumentBuilder.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Management-Bericht-Wien-2027-03-01-bis-2027-03-07.docx", response.Content.Headers.ContentDisposition?.FileNameStar);
        var bytes = Keep(await response.Content.ReadAsByteArrayAsync(Ct), "management-bericht");
        using var word = WordprocessingDocument.Open(new MemoryStream(bytes), false);
        var paragraphs = Paragraphs(word);
        Assert.Contains("Management-Bericht Wien", paragraphs);
        Assert.Contains("Anmerkungen:", paragraphs);
        Assert.Contains("Verlauf", paragraphs);
        var appointments = report.Kpis.Single(k => k.Key == "appointments");
        var row = word.MainDocumentPart!.Document!.Body!.Descendants<TableRow>().Select(r => r.Descendants<TableCell>().Select(c => c.InnerText).ToList())
            .First(cells => cells[0] == appointments.Label);
        Assert.Equal(((int)appointments.Value!.Value).ToString(CultureInfo.GetCultureInfo("de-AT")), row[2]);
        Assert.Contains(word.MainDocumentPart.FooterParts.Single().Footer!.Descendants<SimpleField>(), f => f.Instruction == "NUMPAGES");

        var history = await spa.GetAsync<List<HistoryEntry>>("/api/exports/history", Ct);
        Assert.StartsWith("Export Bericht (Word, ", Assert.Single(history).Text);
    }

    [Fact]
    public async Task Am_Standort_mit_Franken_stehen_Bericht_Word_und_CSV_in_Franken()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var l = spa.Location;
        await spa.PutAsync<LocationDto>($"/api/locations/{l.Id}", new LocationInput(l.Name, l.TimeZone, "CHF", l.OpeningHours, l.Region, l.Contact), Ct);
        var root = $"/api/reports/locations/{l.Id}/management";
        var report = await spa.GetAsync<ManagementReportDto>($"{root}?from=2027-03-01&until=2027-03-07", Ct);

        var csv = await spa.Client.GetStringAsync($"{root}/export?from=2027-03-01&until=2027-03-07&format=csv", Ct);
        using var stream = new MemoryStream(await spa.Client.GetByteArrayAsync($"{root}/export?from=2027-03-01&until=2027-03-07&format=docx", Ct));
        using var word = WordprocessingDocument.Open(stream, false);
        var text = word.MainDocumentPart!.Document!.Body!.InnerText;
        var pdf = PdfText.Text(await spa.Client.GetByteArrayAsync($"{root}/pdf?from=2027-03-01&until=2027-03-07", Ct));

        Assert.Equal("CHF", report.Currency);
        Assert.Contains("CHF", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("€", csv, StringComparison.Ordinal);
        Assert.Contains("CHF", text, StringComparison.Ordinal);
        Assert.DoesNotContain("EUR", text, StringComparison.Ordinal);
        Assert.Contains("CHF", pdf, StringComparison.Ordinal);
        Assert.DoesNotContain("EUR", pdf, StringComparison.Ordinal);
    }

    [Fact]
    public void KI_Text_steht_in_der_Word_Datei_immer_mit_seinem_Hinweis()
    {
        var header = new DocumentHeader("Test-Spa", [], ["Wien"], DateTimeOffset.UtcNow, TimeZoneInfo.Utc, "Lena");
        var report = new ManagementReportDto(Guid.NewGuid(), new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 7), [], [], [], [], [], [], false);
        var withAi = ManagementReportDocument.Build(report, header, "previous", false, null, "Die Auslastung stieg.", "Von der KI erstellt, bitte prüfen.");
        var withoutNotice = ManagementReportDocument.Build(report, header, "previous", false, null, "Die Auslastung stieg.", null);

        using var word = WordprocessingDocument.Open(new MemoryStream(Keep(ManagementReportWord.Build(withAi), "management-bericht-ki")), false);
        using var plain = WordprocessingDocument.Open(new MemoryStream(ManagementReportWord.Build(withoutNotice)), false);

        Assert.Contains("Die Auslastung stieg.", Paragraphs(word));
        Assert.Contains("Von der KI erstellt, bitte prüfen.", Paragraphs(word));
        Assert.DoesNotContain("Die Auslastung stieg.", Paragraphs(plain));
    }

    private static ManagementReportDto DashboardReport(bool amountsHidden = false) => new(Guid.NewGuid(), new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 7), [], [], [], [], [], [], amountsHidden)
    {
        NoShows = 3,
        Insights = [new("noShowRate", "No-Show-Quote 8,0 %, über dem Grenzwert von 5 %.", ReportSections.Losses, false)],
        LossesByEmployee = [new(Guid.NewGuid(), "Anna", 2, 1, 0, 80m), new(Guid.NewGuid(), "Berta", 1, 0, 1, 40m)],
        LossesByTreatment = [new(Guid.NewGuid(), "Massage", 3, 1, 1, 120m)],
        RoomLoadAhead = [new(new DateOnly(2027, 3, 8), 40, 5)],
        LostGuests = [new(Guid.NewGuid(), "Eva Muster", new DateOnly(2027, 3, 2), "Massage", true)],
        GuestsWithoutFollowUp = [new(Guid.NewGuid(), "Udo Beispiel", new DateOnly(2027, 3, 3), "Gesichtsbehandlung")],
    };

    private static DocumentHeader TestHeader() => new("Test-Spa", [], ["Wien"], DateTimeOffset.UtcNow, TimeZoneInfo.Utc, "Lena");

    [Fact]
    public void Dashboard_Dokument_hat_Das_faellt_auf_und_die_Ausfall_Tabellen_mit_stimmender_Summe()
    {
        var report = DashboardReport() with { Alerts = ["No-Show-Quote 8 %: Anzahlung oder Ausfallgebühr erwägen."] };

        var plain = ManagementReportDocument.Build(report, TestHeader(), "previous", false);
        var dashboard = ManagementReportDocument.Build(report, TestHeader(), "previous", false, dashboard: true);

        Assert.DoesNotContain(plain.Texts, t => t.Heading == "Das fällt auf");
        Assert.Contains(plain.Texts, t => t.Heading == ManagementReportDocument.AlertsName);
        Assert.Equal("Das fällt auf", dashboard.Texts[0].Heading);
        Assert.Equal(["No-Show-Quote 8,0 %, über dem Grenzwert von 5 %."], dashboard.Texts[0].Lines);
        Assert.DoesNotContain(dashboard.Texts, t => t.Heading == ManagementReportDocument.AlertsName);
        var byPerson = dashboard.Sections.Single(s => s.Name == "No-Shows, Stornos je Person");
        Assert.Contains(dashboard.Sections, s => s.Name == "No-Shows, Stornos je Behandlung");
        Assert.Contains(dashboard.Sections, s => s.Name == "Räume, nächste 14 Tage");
        Assert.Equal(report.NoShows, byPerson.Rows.Sum(r => (int)r[1]!));
    }

    [Fact]
    public void Dashboard_Dokument_behaelt_den_Hinweis_zum_unvollstaendigen_Vergleich()
    {
        const string Sentence = "Vergleich reicht vor den Beginn der Aufzeichnung am 05.01.2027: Die Vorperiode ist unvollständig.";
        var report = DashboardReport() with { Alerts = [Sentence, "1 Termin noch nicht kassiert."] };
        report = report with { ComparisonIncomplete = true };

        var dashboard = ManagementReportDocument.Build(report, TestHeader(), "previous", false, dashboard: true);
        var complete = ManagementReportDocument.Build(report with { ComparisonIncomplete = false }, TestHeader(), "previous", false, dashboard: true);

        Assert.Equal([Sentence], dashboard.Texts.Single(t => t.Heading == ManagementReportDocument.ComparisonNoteName).Lines);
        Assert.DoesNotContain(dashboard.Texts, t => t.Heading == ManagementReportDocument.AlertsName);
        Assert.DoesNotContain(complete.Texts, t => t.Heading == ManagementReportDocument.ComparisonNoteName);
    }

    [Fact]
    public void Gaestetabellen_des_Dashboards_nur_mit_dem_Recht_der_Kundenliste()
    {
        var report = DashboardReport();

        var without = ManagementReportDocument.Build(report, TestHeader(), "previous", false, dashboard: true);
        var with = ManagementReportDocument.Build(report, TestHeader(), "previous", true, dashboard: true);

        Assert.DoesNotContain(without.Sections, s => s.Name is "Gäste mit No-Show oder Storno" or "Gäste ohne Folgetermin");
        Assert.Contains(with.Sections, s => s.Name == "Gäste mit No-Show oder Storno");
        Assert.Contains(with.Sections, s => s.Name == "Gäste ohne Folgetermin");
    }

    [Fact]
    public void Dashboard_Tabellen_ohne_Betragsrecht_ohne_Entgangenen_Umsatz()
    {
        var shown = ManagementReportDocument.Build(DashboardReport(), TestHeader(), "previous", false, dashboard: true);
        var hidden = ManagementReportDocument.Build(DashboardReport(amountsHidden: true), TestHeader(), "previous", false, dashboard: true);

        Assert.Contains(shown.Sections.Single(s => s.Name == "No-Shows, Stornos je Person").Columns, c => c.Name == "Entgangener Umsatz");
        Assert.DoesNotContain(hidden.Sections.Single(s => s.Name == "No-Shows, Stornos je Person").Columns, c => c.Name == "Entgangener Umsatz");
        Assert.DoesNotContain(hidden.Sections.Single(s => s.Name == "No-Shows, Stornos je Behandlung").Columns, c => c.Name == "Entgangener Umsatz");
    }

    private static List<string> Paragraphs(WordprocessingDocument word) => [.. word.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Select(p => p.InnerText)];

    /// <summary>Legt die Datei zur Sichtprüfung ab, wenn <c>AISPA_PDF_SAMPLES</c> einen Ordner nennt (wie <see cref="PdfText.Keep"/>); sonst nichts.</summary>
    private static byte[] Keep(byte[] word, string name)
    {
        if (Environment.GetEnvironmentVariable("AISPA_PDF_SAMPLES") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, $"{name}.docx"), word);
        }

        return word;
    }
}
