using System.Globalization;
using AispaStudio.Api.Documents;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Beleg oder Rechnung als PDF (PDF-Ausgaben B, ADR 0092): A4 für Ablage und Versand, Bon-Format als Abbild des Bondrucks. Inhalt wie <see cref="ReceiptPrinter"/>
/// (Positionen mit Rabatt, Summe, Steuern, Zahlungen, Gutscheine, RKSV-Code als QR), mit Rechnungsempfänger wird der Beleg zur Rechnung; der Nachdruck trägt „Kopie“.
/// </summary>
internal static class ReceiptDocument
{
    /// <summary>Zeile für Trinkgeld auf Beleg und Bon: kurz genug für 42 Zeichen Bonbreite, sagt, dass es kein Umsatz ist (ADR 0095).</summary>
    public const string TipLabel = "Trinkgeld (kein Umsatz)";

    public const string PracticeLabel = "ÜBUNGSKASSA – kein gültiger Beleg";

    public const string FiscalIdLabel = "Kassen-ID";

    /// <summary>Vermerk auf dem Nachdruck, im PDF wie am Bondrucker.</summary>
    public const string CopyLabel = "Kopie";

    /// <summary>„Nacherfassung zu Ersatzbeleg E-… vom 16.11.2026 10:42“ (ADR 0096), sonst null.</summary>
    public static string? SubstituteNote(ReceiptDto receipt, TimeZoneInfo zone) =>
        receipt is { SubstituteNumber: { } number, SubstituteIssuedAt: { } at }
            ? $"Nacherfassung zu Ersatzbeleg {number} vom {TimeZoneInfo.ConvertTime(at, zone).ToString("dd.MM.yyyy HH:mm", CultureInfo.GetCultureInfo("de-AT"))}"
            : null;

    public static bool IsInvoice(ReceiptDto receipt) => receipt.Recipient is not null;

    public static string Label(ReceiptDto receipt) => IsInvoice(receipt) ? "Rechnung" : ReceiptPrinter.KindLabel(receipt.Kind);

    public static string Title(ReceiptDto receipt) =>
        IsInvoice(receipt) ? $"Rechnung Nr. {RegisterCodes.InvoiceNumber(receipt)}" : $"{Label(receipt)} Nr. {receipt.Number}";

    public static string FileName(ReceiptDto receipt) => DocumentFiles.PdfName(Label(receipt), RegisterCodes.InvoiceNumber(receipt));

    /// <summary>Kopf: der Belegkopf der Kasse (Firmenname, Anschrift, UID) ersetzt die Firmendaten, dazu UID und Firmenbuch des Standorts, wenn sie dort fehlen; der Standort steht nicht noch einmal. Spa-Name und Firma sind die vom Ausstellen.</summary>
    public static DocumentHeader Header(DocumentHeader standard, ReceiptDto receipt) => Header(standard, receipt.ReceiptHeader, receipt.Company, receipt.SpaName);

    /// <summary>Derselbe Kopf ohne Beleg, für den Tagesabschluss der Kasse.</summary>
    public static DocumentHeader Header(DocumentHeader standard, string receiptHeader, LocationCompany? company, string? spaName)
    {
        var lines = receiptHeader.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (var companyLine in CompanyLines(company))
        {
            if (!lines.Any(l => l.Contains(companyLine, StringComparison.OrdinalIgnoreCase)))
            {
                lines.Add(companyLine);
            }
        }

        return standard with { SpaName = spaName ?? standard.SpaName, CompanyLines = lines, LocationLines = [] };
    }

    /// <summary>Vorbelegung der Mail: Adresse des Gastes aus der Kundenkarte, Betreff „Ihre Rechnung Nr. … von …“, kurzer Text mit Gruß.</summary>
    public static DocumentMailDraft Draft(ReceiptDto receipt, string spaName, string? customerEmail, TimeZoneInfo zone)
    {
        var (nominative, accusative) = IsInvoice(receipt)
            ? ($"Ihre Rechnung Nr. {RegisterCodes.InvoiceNumber(receipt)}", $"Ihre Rechnung Nr. {RegisterCodes.InvoiceNumber(receipt)}")
            : ($"Ihr {Label(receipt)} Nr. {receipt.Number}", $"Ihren {Label(receipt)} Nr. {receipt.Number}");
        return new DocumentMailDraft(
            customerEmail,
            $"{nominative} von {spaName}",
            $"Guten Tag,\n\nanbei erhalten Sie {accusative} vom {DocumentBuilder.Date(receipt.IssuedAt, zone)} als PDF.{DocumentMails.Closing(spaName)}");
    }

    public static byte[] Build(ReceiptDto receipt, DocumentHeader header, TimeZoneInfo zone, string currency, DocumentPageFormat format, bool copy)
    {
        var narrow = format == DocumentPageFormat.Receipt;
        var pdf = new DocumentBuilder(narrow ? PaperFormat.Receipt80 : PaperFormat.A4Portrait, header);
        if (receipt.IsPractice)
        {
            pdf.Paragraph(PracticeLabel, bold: true, align: DocumentAlign.Center);
        }

        pdf.Title(Title(receipt));
        if (copy)
        {
            pdf.Paragraph(CopyLabel, bold: true);
        }

        pdf.KeyValues(Facts(receipt, zone));
        if (SubstituteNote(receipt, zone) is { } substitute)
        {
            pdf.Paragraph(substitute);
        }

        string Money(decimal amount) => DocumentBuilder.Money(amount, currency);
        pdf.Heading("Positionen");
        pdf.Table([new("Position", 4), new($"Betrag {currency}", 1, DocumentAlign.Right)], Lines(receipt, currency), DocumentRow.Of("Summe", Money(receipt.Total)));
        if (receipt.Taxes.Count > 0)
        {
            pdf.Table(
                [new("Steuersatz", 2), new("Netto", 1, DocumentAlign.Right), new("USt", 1, DocumentAlign.Right), new("Brutto", 1, DocumentAlign.Right)],
                receipt.Taxes.Select(t => DocumentRow.Of($"{DocumentBuilder.Number(t.Percent)} % USt", Money(t.Net), Money(t.Tax), Money(t.Gross))));
        }

        var payments = receipt.Payments
            .Select(p => (PaymentMethods.Label(p.Method) + (p.VoucherCode is { } code ? $" {code}" : ""), Money(p.Amount)))
            .ToList();
        if (receipt.Tip != 0)
        {
            payments.Insert(0, (TipLabel, Money(receipt.Tip)));
        }

        if (receipt.Change > 0)
        {
            payments.Add(("Rückgeld", Money(receipt.Change)));
        }

        // Null-, Start-, Monats- und Jahresbeleg haben keine Zahlung: dann keine leere Überschrift (Handtest T-300)
        if (payments.Count > 0)
        {
            pdf.Heading("Zahlung");
            pdf.KeyValues(payments);
        }

        if (receipt.IssuedVouchers.Count > 0)
        {
            pdf.Heading("Gutscheine");
            pdf.KeyValues(receipt.IssuedVouchers.Select(v => ($"Gutschein {v.Code}", $"{currency} {Money(v.InitialValue)}" + (v.ValidUntil is { } until ? $"\nEinzulösen bis {DocumentBuilder.Date(until)}" : ""))));
        }

        if (receipt.SignatureDeviceFailed)
        {
            pdf.Paragraph("Sicherheitseinrichtung ausgefallen", bold: true, align: DocumentAlign.Center);
        }

        if (receipt.FiscalCode is { } fiscalCode)
        {
            pdf.Space();
            pdf.QrCode(fiscalCode, narrow ? 25 : 30);
            pdf.Small("Signierter Belegcode (RKSV)", DocumentAlign.Center);
        }

        if (receipt.FiscalId is { } fiscalId && fiscalId != receipt.RegisterCode)
        {
            pdf.Small($"{FiscalIdLabel} {fiscalId}", DocumentAlign.Center);
        }

        return pdf.Build();
    }

    private static List<(string Key, string Value)> Facts(ReceiptDto receipt, TimeZoneInfo zone)
    {
        var facts = new List<(string, string)>();
        if (receipt.Recipient is not null)
        {
            facts.Add(("Rechnung an", string.Join('\n', RecipientText.Lines(receipt, zone))));
            facts.Add(("Rechnungs- und Leistungsdatum", DocumentBuilder.Date(receipt.IssuedAt, zone)));
            facts.Add(("Beleg", $"{ReceiptPrinter.KindLabel(receipt.Kind)} Nr. {receipt.Number}, Kassa {receipt.RegisterCode}"));
        }
        else
        {
            facts.Add(("Kassa", receipt.RegisterCode));
        }

        facts.Add(("Ausgestellt", DocumentBuilder.DateTime(receipt.IssuedAt, zone)));
        if (receipt.VoidReason is { } reason)
        {
            facts.Add(("Storno", reason));
        }

        return facts;
    }

    /// <summary>Positionen wie auf dem Bon: Preis vor dem Rabatt, darunter der Rabatt grau, damit die Spalte die Summe ergibt.</summary>
    private static IEnumerable<DocumentRow> Lines(ReceiptDto receipt, string currency)
    {
        foreach (var line in receipt.Lines)
        {
            yield return DocumentRow.Of(line.Quantity > 1 ? $"{line.Quantity} × {line.Description}" : line.Description, DocumentBuilder.Money(line.Amount + line.Discount, currency));
            if (line.Discount != 0)
            {
                yield return new DocumentRow([$"   {line.DiscountNote ?? "Rabatt"}", DocumentBuilder.Money(-line.Discount, currency)], Muted: true);
            }
        }
    }

    private static IEnumerable<string> CompanyLines(LocationCompany? company)
    {
        if (company?.LegalName is { } legalName)
        {
            yield return legalName;
        }

        if (company?.VatId is { } vatId)
        {
            yield return $"UID {vatId}";
        }

        if (company?.CompanyRegisterNumber is { } register)
        {
            yield return company.CompanyRegisterCourt is { } court ? $"{register}, {court}" : register;
        }
    }
}
