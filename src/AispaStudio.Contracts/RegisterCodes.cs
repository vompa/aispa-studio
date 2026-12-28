using System.Globalization;

namespace AispaStudio.Contracts;

/// <summary>
/// Kennungen einer Kassa: Der Kurzname („WIEN-1“) steht überall, wo Menschen lesen. Die Kassen-ID entsteht aus der GUID der Kassa,
/// damit auch Stellen ohne Verbindung fast immer verschiedene vergeben (RKSV § 5 Abs. 4); eine Dublette lehnt der Abgleich ab.
/// </summary>
public static class RegisterCodes
{
    /// <summary>So viel vom Kurznamen passt in die Kassen-ID: 50 Zeichen fasst die Kennung der TSE, 33 davon braucht die GUID samt Bindestrich.</summary>
    private const int ShortLength = 17;

    /// <summary>So viele Zeichen der Kennung stehen höchstens in Belegnummern.</summary>
    private const int DocumentSuffixLength = 8;

    /// <summary>
    /// Kassen-ID einer neuen Kassa. Sie ändert sich nie mehr, weil die Signaturkette an ihr hängt.
    /// In Österreich und der Schweiz ist sie eine Kassennummer aus sechs Ziffern. In Deutschland bleibt die ganze GUID, solange offen ist,
    /// ob die Seriennummer über alle Kassen des Herstellers eindeutig sein muss (ADR 0134).
    /// </summary>
    public static string FiscalId(string code, Guid registerId, FiscalCountry country) =>
        country == FiscalCountry.DE ? $"{Short(code)}-{registerId:N}" : RegisterNumber(registerId);

    /// <summary>
    /// Vorsatz der Beleg- und Rechnungsnummern: die Kassennummer, bei langer Kassen-ID der Kurzname und ihr Ende. Zwei Stellen können denselben
    /// Kurznamen vergeben haben. Mit einer neunstelligen Belegnummer bleibt das unter den 36 Zeichen des DATEV-Belegfelds.
    /// Ältere Kassen haben nur ihren Kurznamen.
    /// </summary>
    public static string DocumentPrefix(string code, string? fiscalId)
    {
        if (fiscalId is null || fiscalId == code)
        {
            return code;
        }

        if (!fiscalId.Contains('-', StringComparison.Ordinal))
        {
            return fiscalId;
        }

        var suffix = fiscalId[(fiscalId.LastIndexOf('-') + 1)..];
        return $"{Short(code)}-{suffix[^Math.Min(DocumentSuffixLength, suffix.Length)..].ToUpperInvariant()}";
    }

    /// <summary>Name einer Kassa in Listen, in denen ein zweiter gleicher Kurzname steht: „WIEN-1 (482913)“.</summary>
    public static string DistinctName(string code, string? fiscalId)
    {
        var prefix = DocumentPrefix(code, fiscalId);
        return prefix.Contains('-', StringComparison.Ordinal) || prefix == code ? prefix : $"{code} ({prefix})";
    }

    public static string InvoiceNumber(ReceiptDto receipt) => $"{DocumentPrefix(receipt.RegisterCode, receipt.FiscalId)}-{receipt.Number}";

    /// <summary>
    /// Belegnummer aus einer ganzen Rechnungsnummer dieser Kassa, auch mit „Rechnung Nr.“ davor und ohne Groß- und Kleinschreibung;
    /// <c>null</c>, wenn der Text keine ist oder zu einer anderen Kassa gehört.
    /// </summary>
    public static long? ReceiptNumber(string text, string code, string? fiscalId)
    {
        var prefix = $"{DocumentPrefix(code, fiscalId)}-";
        var start = text.LastIndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        return start >= 0 && (start == 0 || char.IsWhiteSpace(text[start - 1]))
            && long.TryParse(text.AsSpan(start + prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : null;
    }

    private static string Short(string code) => (code.Length <= ShortLength ? code : code[..ShortLength]).TrimEnd('-');

    /// <summary>
    /// Sechs Ziffern aus den letzten vier Byte der GUID; dort steht auch bei Version 7 nur Zufall. Die erste ist nie 0, damit Tabellenprogramme
    /// keine Stelle verlieren.
    /// </summary>
    private static string RegisterNumber(Guid registerId) =>
        (100_000 + (Convert.ToUInt32(registerId.ToString("N")[^8..], 16) % 900_000)).ToString(CultureInfo.InvariantCulture);
}
