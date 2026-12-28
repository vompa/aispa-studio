using System.Net;
using AispaStudio.Api.Pos;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// Beleg und Rechnung als PDF (PDF-Ausgaben B, ADR 0092): A4 mit Positionen, Summe, Zahlart und RKSV-QR, Bon-Format 80 mm, Rechnung mit Empfängerzeile,
/// Nachdruck als Kopie, Stornobeleg gekennzeichnet; Recht <c>ViewReceipts</c>, fremder Mandant 404. Erwartete Texte stehen von Hand in den Tests.
/// </summary>
public sealed class ReceiptPdfTests(ApiFixture fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal static async Task<ReceiptDto> SellTeaAsync(TestSpa spa, int quantity = 2, decimal paid = 30m, PaymentInput? payment = null)
    {
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var bill = await spa.PostAsync<BillDto>("/api/pos/bills", new BillInput(register.Id, spa.Customer.Id, []), Ct);
        bill = await spa.PostAsync<BillDto>($"/api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Custom, null, null, quantity, 12.50m, 0, "Kräutertee „Bergblüte“", TaxCategory.Normal, null, null, null), Ct);
        return await spa.PostAsync<ReceiptDto>($"/api/pos/bills/{bill.Id}/checkout",
            new CheckoutRequest(null, [payment ?? new PaymentInput(PaymentMethod.Cash, paid, null, null)]), Ct);
    }

    private static async Task<(HttpResponseMessage Response, byte[] Pdf)> PdfAsync(HttpClient client, Guid receiptId, string query = "")
    {
        var response = await client.GetAsync($"/api/pos/receipts/{receiptId}/pdf{query}", Ct);
        return (response, response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(Ct) : []);
    }

    [Fact]
    public async Task Beleg_als_PDF_A4_mit_Positionen_Summe_Zahlart_Rueckgeld_und_QR()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await SellTeaAsync(spa);

        var (response, pdf) = await PdfAsync(spa.Client, receipt.Id);

        response.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains($"Beleg-{RegisterCodes.InvoiceNumber(receipt)}.pdf", response.Content.Headers.ContentDisposition?.ToString(), StringComparison.Ordinal);
        PdfText.Keep(pdf, "beleg-a4");
        var text = PdfText.Text(pdf);
        Assert.Contains($"Beleg Nr. {receipt.Number}", text, StringComparison.Ordinal);
        Assert.Contains("Test-Spa GmbH", text, StringComparison.Ordinal);
        Assert.Contains("2 × Kräutertee „Bergblüte“", text, StringComparison.Ordinal);
        Assert.Contains("25,00", text, StringComparison.Ordinal);
        Assert.Contains("Bar", text, StringComparison.Ordinal);
        Assert.Contains("Rückgeld", text, StringComparison.Ordinal);
        Assert.Contains("5,00", text, StringComparison.Ordinal);
        Assert.Contains("20 % USt", text, StringComparison.Ordinal);
        Assert.Contains("Signierter Belegcode (RKSV)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Kopie", text, StringComparison.Ordinal);
        Assert.True(PdfText.CountOperators(pdf, "re") > 100, "Der RKSV-Code steht als QR-Code auf dem Beleg.");
        using var document = PdfText.Open(pdf);
        Assert.Equal(595.3, document.Pages[0].Width.Point, 0.5);
    }

    [Fact]
    public async Task Bon_Format_ist_80_mm_breit_und_der_Nachdruck_traegt_Kopie()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await SellTeaAsync(spa);

        var (response, pdf) = await PdfAsync(spa.Client, receipt.Id, "?format=Receipt&copy=true");

        response.EnsureSuccessStatusCode();
        PdfText.Keep(pdf, "beleg-bon");
        using var document = PdfText.Open(pdf);
        Assert.Equal(1, document.PageCount);
        Assert.Equal(226.8, document.Pages[0].Width.Point, 0.5);
        var text = PdfText.Text(pdf);
        Assert.Contains($"Beleg Nr. {receipt.Number}", text, StringComparison.Ordinal);
        Assert.Contains("Kopie", text, StringComparison.Ordinal);
        Assert.Contains("Kräutertee", text, StringComparison.Ordinal);
        // Die Kassen-ID ist länger als eine Zeile des Bons und darf umbrechen, aber nichts verlieren.
        static string Joined(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
        Assert.Contains($"Kassen-ID{receipt.FiscalId}", Joined(text), StringComparison.Ordinal);
        Assert.EndsWith($"Kassen-ID{receipt.FiscalId}", Joined(ReceiptPrinter.Text(receipt, TimeZoneInfo.Utc, "EUR", 42)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rechnung_mit_Empfaenger_traegt_Empfaengerzeile_Leistungsdatum_und_Rechnungstitel()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await SellTeaAsync(spa);
        var invoice = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Muster GmbH", "Graben 1\n1010 Wien", "ATU99999999"), Ct);

        var (response, pdf) = await PdfAsync(spa.Client, invoice.Id);

        response.EnsureSuccessStatusCode();
        Assert.Contains($"Rechnung-{RegisterCodes.InvoiceNumber(receipt)}.pdf", response.Content.Headers.ContentDisposition?.ToString(), StringComparison.Ordinal);
        PdfText.Keep(pdf, "rechnung-a4");
        var text = PdfText.Text(pdf);
        Assert.Contains($"Rechnung Nr. {RegisterCodes.InvoiceNumber(receipt)}", text, StringComparison.Ordinal);
        Assert.Contains("Muster GmbH", text, StringComparison.Ordinal);
        Assert.Contains("1010 Wien", text, StringComparison.Ordinal);
        Assert.Contains("UID ATU99999999", text, StringComparison.Ordinal);
        Assert.Contains("Rechnungs- und Leistungsdatum", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UID geprüft", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Eine_alte_Rechnung_behaelt_Spa_Name_und_Firma_vom_Ausstellen()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        await RenameAsync(spa, "Altes Spa", "Alte GmbH", "ATU11111111");
        var receipt = await SellTeaAsync(spa);
        await RenameAsync(spa, "Neues Spa", "Neue GmbH", "ATU22222222");
        await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Muster GmbH", "Graben 1\n1010 Wien", null), Ct);

        var (response, pdf) = await PdfAsync(spa.Client, receipt.Id, "?copy=true");
        var mail = await spa.GetAsync<DocumentMailDraft>($"/api/pos/receipts/{receipt.Id}/send", Ct);

        response.EnsureSuccessStatusCode();
        Assert.EndsWith("von Altes Spa", mail.Subject, StringComparison.Ordinal);
        Assert.DoesNotContain("Neues Spa", mail.Text, StringComparison.Ordinal);
        var text = PdfText.Text(pdf);
        Assert.Contains("Altes Spa", text, StringComparison.Ordinal);
        Assert.Contains("Alte GmbH", text, StringComparison.Ordinal);
        Assert.Contains("UID ATU11111111", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Neue", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ATU22222222", text, StringComparison.Ordinal);
    }

    /// <summary>Name des Spas und Firma ändern, wie auf der Seite „Firmendaten“.</summary>
    internal static async Task RenameAsync(TestSpa spa, string name, string legalName, string vatId)
    {
        var tenant = await spa.GetAsync<TenantDto>("/api/tenant", Ct);
        await spa.PutAsync<TenantDto>("/api/tenant", new TenantInput(name, tenant.Country,
            new CompanyProfile(legalName, null, null, null, null, null, null, vatId, null, null, null, null, null, null, null, null)), Ct);
    }

    [Fact]
    public async Task Rechnung_mit_gueltiger_UID_Pruefung_traegt_den_Nachweis_mit_Abfragenummer()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var location = (await spa.GetAsync<List<LocationDto>>("/api/locations", Ct)).Single(l => l.Id == spa.Location.Id);
        await spa.PutAsync<LocationDto>($"/api/locations/{location.Id}", new LocationInput(location.Name, location.TimeZone,
            location.Currency, location.OpeningHours, location.Region, null, new LocationCompany("Test-Spa GmbH", "ATU12345678", null, null)), Ct);
        var receipt = await SellTeaAsync(spa);
        var check = await spa.PostAsync<VatIdCheckDto>("/api/pos/vat-checks", new VatIdCheckInput("ATU87654321", receipt.RegisterId), Ct);
        while (check.Status == VatIdCheckStatus.Pending)
        {
            await Task.Delay(100, Ct);
            check = await spa.GetAsync<VatIdCheckDto>($"/api/pos/vat-checks/{check.Id}", Ct);
        }

        var invoice = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/recipient", new InvoiceRecipient("Muster GmbH", "Graben 1\n1010 Wien", "ATU87654321", check.Id), Ct);

        var (response, pdf) = await PdfAsync(spa.Client, invoice.Id);

        response.EnsureSuccessStatusCode();
        PdfText.Keep(pdf, "rechnung-uid-nachweis");
        var text = PdfText.Text(pdf);
        Assert.Matches(@"UID geprüft am \d\d\.\d\d\.\d{4} \(VIES\): gültig", text);
        Assert.Contains($"Abfragenummer: {check.ConsultationNumber}", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Stornobeleg_ist_gekennzeichnet_und_nennt_den_Grund()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await SellTeaAsync(spa);
        var voided = await spa.PostAsync<ReceiptDto>($"/api/pos/receipts/{receipt.Id}/void", new VoidRequest("Falsch kassiert"), Ct);

        var (response, pdf) = await PdfAsync(spa.Client, voided.Id);

        response.EnsureSuccessStatusCode();
        var text = PdfText.Text(pdf);
        Assert.Contains($"Stornobeleg Nr. {voided.Number}", text, StringComparison.Ordinal);
        Assert.Contains("Falsch kassiert", text, StringComparison.Ordinal);
        Assert.Contains("-25,00", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ein_Nullbeleg_traegt_Titel_und_QR_aber_keine_leere_Zahlung()
    {
        // Handtest T-300: Der Nullbeleg hat keine Zahlung; die Überschrift „Zahlung“ stand leer über dem QR-Code
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var register = await spa.PostAsync<CashRegisterDto>("/api/pos/registers",
            new CashRegisterInput(spa.Location.Id, $"T-{Guid.NewGuid():N}"[..14], FiscalCountry.AT, "Test-Spa GmbH\nTeststraße 1, 1010 Wien\nATU12345678",
                "Test-Spa GmbH", "AT61 1904 3002 3457 3201", null), Ct);
        var nullReceipt = await spa.PostAsync<ReceiptDto>($"/api/pos/registers/{register.Id}/null-receipt", new { }, Ct);

        var (response, pdf) = await PdfAsync(spa.Client, nullReceipt.Id);

        response.EnsureSuccessStatusCode();
        var text = PdfText.Text(pdf);
        Assert.Contains($"Nullbeleg Nr. {nullReceipt.Number}", text, StringComparison.Ordinal);
        Assert.Contains("Signierter Belegcode (RKSV)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Zahlung", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Recht_Belege_ansehen_403_und_fremder_Mandant_404()
    {
        var spa = await TestSpa.CreateAsync(fixture, Ct);
        var receipt = await SellTeaAsync(spa);
        using var therapist = await TestUsers.ClientAsync(fixture, Ct, StaffRole.Therapist, [spa.Location.Id]);
        var other = await TestSpa.CreateAsync(fixture, Ct);

        var (forbidden, _) = await PdfAsync(therapist, receipt.Id);
        var (foreign, _) = await PdfAsync(other.Client, receipt.Id);
        var draft = await other.Client.GetAsync($"/api/pos/receipts/{receipt.Id}/send", Ct);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, draft.StatusCode);
    }
}
