using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Exports;
using AispaStudio.Api.Reporting;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Inhalt der PDF- und Belegausgaben (T-254, ADR 0092 Nachtrag): Namen mit Zeichen außerhalb von WinAnsi, Umbruch an Wortgrenzen, Tausenderpunkt bei Euro,
/// Befristung des Gutscheins auf der Rechnung und der Belegkopf auf dem Tagesabschluss. Erwartete Texte stehen von Hand in den Tests.
/// </summary>
public sealed class DocumentContentTests(ApiFixture fixture)
{
    private const string RegisterHeader = "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678";

    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private static readonly DocumentHeader Header = new("Day-Spa Wien", ["Wellness GmbH"], ["Standort Wien"],
        new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.FromHours(1)), Vienna, "Lena");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Namen_mit_Zeichen_ausserhalb_von_WinAnsi_bleiben_lesbar_und_fehlende_Zeichen_werden_zum_Fragezeichen()
    {
        var pdf = new DocumentBuilder(PaperFormat.A4Portrait, Header)
            .Paragraph("Marić Đorđe Łukasz")
            .Table([new("Gast", 1)], [DocumentRow.Of("Gőz Ağa")])
            .Paragraph("Erledigt ✓")
            .Build();

        var text = PdfText.Text(pdf);
        Assert.Contains("Marić Đorđe Łukasz", text, StringComparison.Ordinal);
        Assert.Contains("Gőz Ağa", text, StringComparison.Ordinal);
        Assert.Contains("Erledigt ?", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Eine_schmale_Spalte_wird_breiter_statt_ein_Wort_zu_trennen()
    {
        var pdf = new DocumentBuilder(PaperFormat.A4Portrait, Header)
            .Table([new("Behandlung", 20), new("Art", 1)], [DocumentRow.Of("Massage", "Wertgutschein")])
            .Build();

        Assert.Contains("Wertgutschein", PdfText.Text(pdf).Split('\n'));
    }

    [Fact]
    public void Ein_Wort_das_nirgends_Platz_hat_haelt_andere_Spalten_nicht_vom_Verbreitern_ab()
    {
        var pdf = new DocumentBuilder(PaperFormat.A4Portrait, Header)
            .Table([new("Behandlung", 10), new("Art", 1), new("Code", 1)],
                [DocumentRow.Of("Massage am Abend", "Wertgutschein", "AB12"), DocumentRow.Of("Massage", "Art", new string('X', 140))])
            .Build();

        var lines = PdfText.Text(pdf).Split('\n');
        Assert.Contains("Wertgutschein", lines);
        Assert.Contains("Massage am Abend", lines);
    }

    [Fact]
    public async Task Euro_Betraege_tragen_auf_PDF_und_Bon_den_Tausenderpunkt()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa, quantity: 100, paid: 1250m);

        var pdf = await spa.Client.GetByteArrayAsync($"/api/pos/receipts/{receipt.Id}/pdf", Ct);
        var print = await spa.Client.GetStringAsync($"/api/pos/receipts/{receipt.Id}/print?format=Text&width=42", Ct);

        Assert.Contains("1.250,00", PdfText.Text(pdf), StringComparison.Ordinal);
        Assert.Contains("1.250,00", print, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Die_Rechnung_mit_Empfaenger_nennt_die_Befristung_des_Gutscheins()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"G-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, RegisterHeader, "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Voucher, null, null, 1, 50m, 0, null, null, null, VoucherKind.MultiPurpose, null, ValidUntil: new DateOnly(2032, 12, 31)), Ct);
        var receipt = await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [new PaymentInput(PaymentMethod.Cash, 50m, null, null)]), Ct);
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Muster GmbH", "Graben 1\n1010 Wien", null), Ct);

        var pdf = await spa.Client.GetByteArrayAsync($"/api/pos/receipts/{receipt.Id}/pdf", Ct);

        Assert.Contains("Einzulösen bis 31.12.2032", PdfText.Text(pdf), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Tagesabschluss_traegt_dieselbe_Anschrift_wie_der_Beleg()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await ReceiptPdfTests.SellTeaAsync(spa);
        var closing = await spa.PostAsync<DayClosingDto>($"/api/pos/registers/{receipt.RegisterId}/day-closings", new DayClosingInput(25m, null), Ct);

        var receiptPdf = await spa.Client.GetByteArrayAsync($"/api/pos/receipts/{receipt.Id}/pdf", Ct);
        var closingPdf = await spa.Client.GetByteArrayAsync($"/api/pos/registers/{receipt.RegisterId}/day-closings/{closing.Id}/pdf", Ct);

        Assert.Contains("Teststraße 1, 1010 Wien", PdfText.Text(receiptPdf), StringComparison.Ordinal);
        Assert.Contains("Teststraße 1, 1010 Wien", PdfText.Text(closingPdf), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Der_Vergleich_mit_anderen_Spas_fehlt_in_PDF_Word_und_Excel_nur_mit_benchmark_false()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        _ = await spa.BookOkAsync(TestSpa.At(10), Ct);
        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        const string Range = "from=2027-03-01&until=2027-03-07";

        async Task<string[]> OutputsAsync(string extra)
        {
            var pdf = await spa.Client.GetByteArrayAsync($"{root}/pdf?{Range}{extra}", Ct);
            var word = await spa.Client.GetByteArrayAsync($"{root}/export?{Range}&format=docx{extra}", Ct);
            var excel = await spa.Client.GetByteArrayAsync($"{root}/export?{Range}&format=xlsx&content=report{extra}", Ct);
            return [PdfText.Text(pdf), ZipText(word, "word/document.xml"), ZipText(excel, "xl/workbook.xml")];
        }

        // Ohne Angabe wie bisher mit Vergleich: Ältere Windows-Apps senden den Parameter nicht (ADR 0085).
        Assert.All(await OutputsAsync(""), text => Assert.Contains("Vergleich mit Spas", text, StringComparison.Ordinal));
        Assert.All(await OutputsAsync("&benchmark=false"), text => Assert.DoesNotContain("Vergleich mit Spas", text, StringComparison.Ordinal));
        Assert.All(await OutputsAsync("&benchmark=true"), text => Assert.Contains("Vergleich mit Spas", text, StringComparison.Ordinal));
    }

    [Fact]
    public void Das_faellt_auf_steht_nach_dem_Zeitraum_und_lange_Listen_stehen_am_Ende()
    {
        static ExportTable Table(string name) => new(name, [new("Name", ColumnKind.Text)], [["Zeile"]]);
        var document = new ManagementReportDocument(Header, "Management-Bericht", "1.3.2027 bis 7.3.2027", "Vorperiode", [],
            [Table(ManagementReportDocument.GuestsWithoutFollowUpName), Table(ManagementReportDocument.RoomLoadAheadName)],
            [new(ManagementReportDocument.InsightsName, ["Auffällig"]), new("KI-Auswertung", ["Text der KI"], "Von der KI.")], "EUR");

        foreach (var text in new[] { PdfText.Text(ManagementReportPdf.Build(document)), ZipText(ManagementReportWord.Build(document), "word/document.xml") })
        {
            int At(string part) => text.IndexOf(part, StringComparison.Ordinal);
            Assert.InRange(At("Das fällt auf"), At("1.3.2027 bis 7.3.2027"), At("Text der KI"));
            Assert.True(At(ManagementReportDocument.RoomLoadAheadName) < At(ManagementReportDocument.GuestsWithoutFollowUpName), "lange Liste am Ende");
        }
    }

    [Fact]
    public async Task Beste_Gaeste_nennen_den_letzten_Besuch_des_Zeitraums()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var visit = await spa.BookOkAsync(TestSpa.At(10), Ct);
        await spa.SetStatusAsync(visit.Id, AppointmentStatus.Completed, Ct);
        var root = $"/api/reports/locations/{spa.Location.Id}/management";
        const string Range = "from=2027-03-01&until=2027-03-07";
        var day = DateOnly.FromDateTime(TestSpa.At(10).DateTime);

        using var report = JsonDocument.Parse(await spa.Client.GetStringAsync($"{root}?{Range}", Ct));
        var pdf = await spa.Client.GetByteArrayAsync($"{root}/pdf?{Range}", Ct);

        var guest = Assert.Single(report.RootElement.GetProperty("topGuests").EnumerateArray());
        Assert.True(guest.TryGetProperty("lastVisit", out var lastVisit), "lastVisit fehlt");
        Assert.Equal(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), lastVisit.GetString());
        Assert.Contains($"1\n{DocumentBuilder.Date(day)}", PdfText.Text(pdf), StringComparison.Ordinal);
    }

    /// <summary>Ein XML-Teil aus Word oder Excel als Text.</summary>
    private static string ZipText(byte[] file, string entry)
    {
        using var zip = new ZipArchive(new MemoryStream(file));
        using var reader = new StreamReader(zip.GetEntry(entry)!.Open());
        return reader.ReadToEnd();
    }
}
