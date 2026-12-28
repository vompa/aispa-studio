using System.Globalization;
using System.Text;
using AispaStudio.Api.Documents;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Pos;

/// <summary>
/// Beleg für Bondrucker: als Text in fester Zeichenbreite (42 Zeichen bei 80 mm mit Schrift B, 48 mit Schrift A) und als ESC/POS-Befehle
/// mit QR-Code und Schnitt. Inhalt wie in der Weboberfläche; der QR-Code trägt den signierten Belegcode (AT) unverändert.
/// Mit Rechnungsempfänger wird der Beleg zur Rechnung: Empfänger, Leistungsdatum und UID-Nummern stehen dann darauf.
/// </summary>
internal static class ReceiptPrinter
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <summary>Text des Bons; <paramref name="copy"/> setzt den Vermerk „Kopie“ zentriert in den Kopf (Nachdruck, wie im PDF).</summary>
    public static string Text(ReceiptDto receipt, TimeZoneInfo zone, string currency, int width, bool copy = false)
    {
        var text = new StringBuilder();
        void Raw(string value) => text.Append(value).Append('\n');
        void Line(string value = "")
        {
            foreach (var piece in Wrap(value, width))
            {
                Raw(piece);
            }
        }

        void Center(string value)
        {
            foreach (var piece in Wrap(value, width))
            {
                Raw(new string(' ', (width - piece.Length) / 2) + piece);
            }
        }

        void Columns(string left, string right)
        {
            var room = width - right.Length - 1;
            if (room < 1)
            {
                Line(left);
                Line(right);
                return;
            }

            // Der Betrag steht rechtsbündig in der ersten Zeile; Folgezeilen tragen nur den Rest des Textes und bleiben in der Textspalte.
            var pieces = Wrap(left, room);
            Raw(pieces[0].PadRight(width - right.Length) + right);
            foreach (var piece in pieces.Skip(1))
            {
                Raw(piece);
            }
        }

        string Money(decimal amount) => DocumentBuilder.Money(amount, currency);

        if (receipt.IsPractice)
        {
            Center(ReceiptDocument.PracticeLabel);
        }

        if (copy)
        {
            Center(ReceiptDocument.CopyLabel);
        }

        foreach (var header in receipt.ReceiptHeader.Split('\n', StringSplitOptions.TrimEntries))
        {
            Center(header);
        }

        // UID und Firmenbuch des Standorts, sofern der Belegkopf sie nicht schon nennt.
        foreach (var company in CompanyLines(receipt.Company).Where(c => !receipt.ReceiptHeader.Contains(c, StringComparison.OrdinalIgnoreCase)))
        {
            Center(company);
        }

        var issued = TimeZoneInfo.ConvertTime(receipt.IssuedAt, zone);
        Line();
        if (receipt.Recipient is not null)
        {
            Line("Rechnung an:");
            foreach (var line in RecipientText.Lines(receipt, zone))
            {
                Line(line);
            }

            Line();
            Line($"Rechnung Nr. {RegisterCodes.InvoiceNumber(receipt)}");
            Line($"Rechnungs- und Leistungsdatum {issued.ToString("dd.MM.yyyy", German)}");
        }
        else
        {
            var number = $"{KindLabel(receipt.Kind)} Nr. {receipt.Number}";
            var register = $"Kassa {receipt.RegisterCode}";
            if (number.Length + 1 + register.Length <= width)
            {
                Columns(number, register);
            }
            else
            {
                Line(number);
                Line(register);
            }
        }

        Line(issued.ToString("dd.MM.yyyy HH:mm:ss", German));
        if (receipt is { SubstituteNumber: { } substitute, SubstituteIssuedAt: { } substituteAt })
        {
            Line("Nacherfassung zu Ersatzbeleg");
            Line(substitute);
            Line($"vom {TimeZoneInfo.ConvertTime(substituteAt, zone).ToString("dd.MM.yyyy HH:mm", German)}");
        }

        if (receipt.VoidReason is { } reason)
        {
            Line($"Storno: {reason}");
        }

        Line(new string('-', width));
        foreach (var l in receipt.Lines)
        {
            // Rabatt sichtbar: Preis davor, darunter der Rabatt; die Spalte ergibt so weiter die Summe.
            Columns(l.Quantity > 1 ? $"{l.Quantity} x {l.Description}" : l.Description, Money(l.Amount + l.Discount));
            if (l.Discount != 0)
            {
                Columns($"  {l.DiscountNote ?? "Rabatt"}", Money(-l.Discount));
            }
        }

        Line(new string('-', width));
        Columns($"Summe {currency}", Money(receipt.Total));
        foreach (var t in receipt.Taxes)
        {
            Columns($"{t.Percent.ToString("0.#", German)} % USt auf {Money(t.Net)}", Money(t.Tax));
        }

        Line();
        if (receipt.Tip != 0)
        {
            Columns(ReceiptDocument.TipLabel, Money(receipt.Tip));
        }

        foreach (var p in receipt.Payments)
        {
            Columns(PaymentMethods.Label(p.Method) + (p.VoucherCode is { } code ? $" {code}" : ""), Money(p.Amount));
        }

        if (receipt.Change > 0)
        {
            Columns("Rückgeld", Money(receipt.Change));
        }

        foreach (var v in receipt.IssuedVouchers)
        {
            Line();
            Center($"Gutschein {v.Code}");
            Center($"Wert {currency} {Money(v.InitialValue)}");
            if (v.ValidUntil is { } until)
            {
                Center($"Einzulösen bis {until.ToString("dd.MM.yyyy", German)}");
            }
        }

        if (receipt.SignatureDeviceFailed)
        {
            Line();
            Center("Sicherheitseinrichtung ausgefallen");
        }

        if (receipt.FiscalId is { } fiscalId && fiscalId != receipt.RegisterCode)
        {
            Line();
            Line($"{ReceiptDocument.FiscalIdLabel} {fiscalId}");
        }

        return text.ToString();
    }

    /// <summary>ESC/POS: Initialisieren, Zeichensatz Windows-1252, ggf. Logo als Raster ganz oben, Text, QR-Code (Modell 2, Fehlerkorrektur M), Vorschub und Teilschnitt.</summary>
    public static byte[] EscPos(ReceiptDto receipt, TimeZoneInfo zone, string currency, int width, ReceiptLogoRaster? logo = null, bool copy = false)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var ansi = Encoding.GetEncoding(1252);
        var bytes = new List<byte> { 0x1B, 0x40, 0x1B, 0x74, 16 };
        logo?.WriteEscPos(bytes);
        bytes.AddRange(ansi.GetBytes(Text(receipt, zone, currency, width, copy)));
        if (receipt.FiscalCode is { } code)
        {
            var data = Encoding.UTF8.GetBytes(code);
            var length = data.Length + 3;
            bytes.AddRange([0x1B, 0x61, 1]);
            bytes.AddRange([0x1D, 0x28, 0x6B, 4, 0, 0x31, 0x41, 0x32, 0]);
            bytes.AddRange([0x1D, 0x28, 0x6B, 3, 0, 0x31, 0x43, 4]);
            bytes.AddRange([0x1D, 0x28, 0x6B, 3, 0, 0x31, 0x45, 0x31]);
            bytes.AddRange([0x1D, 0x28, 0x6B, (byte)(length % 256), (byte)(length / 256), 0x31, 0x50, 0x30]);
            bytes.AddRange(data);
            bytes.AddRange([0x1D, 0x28, 0x6B, 3, 0, 0x31, 0x51, 0x30]);
            bytes.AddRange([0x1B, 0x61, 0]);
        }

        bytes.AddRange([0x1B, 0x64, 4, 0x1D, 0x56, 0x42, 0]);
        return [.. bytes];
    }

    /// <summary>
    /// Bricht eine Zeile an Wortgrenzen auf höchstens <paramref name="width"/> Zeichen um; ein Wort, das länger als die Zeile ist, wird hart geteilt, nichts geht verloren.
    /// Führende Leerzeichen (Einrückung) tragen alle Folgezeilen. Eine leere Zeile bleibt eine leere Zeile.
    /// </summary>
    internal static List<string> Wrap(string value, int width)
    {
        if (value.Length <= width)
        {
            return [value];
        }

        var indent = Math.Min(value.Length - value.TrimStart().Length, width / 2);
        var prefix = new string(' ', indent);
        var room = width - indent;
        var lines = new List<string>();
        var current = "";
        foreach (var word in value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            while (rest.Length > room)
            {
                if (current.Length > 0)
                {
                    lines.Add(prefix + current);
                    current = "";
                }

                lines.Add(prefix + rest[..room]);
                rest = rest[room..];
            }

            if (current.Length > 0 && current.Length + 1 + rest.Length > room)
            {
                lines.Add(prefix + current);
                current = "";
            }

            current = current.Length == 0 ? rest : $"{current} {rest}";
        }

        if (current.Length > 0 || lines.Count == 0)
        {
            lines.Add(prefix + current);
        }

        return lines;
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

    /// <summary>Bezeichnung der Belegart, wie sie auf Bon und PDF steht.</summary>
    internal static string KindLabel(ReceiptKind kind) => kind switch
    {
        ReceiptKind.Sale => "Beleg",
        ReceiptKind.Void => "Stornobeleg",
        ReceiptKind.Start => "Startbeleg",
        ReceiptKind.Monthly => "Monatsbeleg",
        ReceiptKind.Yearly => "Jahresbeleg",
        ReceiptKind.Null => "Nullbeleg",
        _ => "Schlussbeleg",
    };
}
