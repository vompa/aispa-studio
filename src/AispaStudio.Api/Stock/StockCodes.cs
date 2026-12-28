namespace AispaStudio.Api.Stock;

/// <summary>Klasse eines hauseigenen Lagercodes; sie steht als dritte Ziffer im Code.</summary>
public enum StockCodeKind
{
    /// <summary>Material für den Verbrauch (Ziffer 5).</summary>
    Material,

    /// <summary>Ware zum Verkauf (Ziffer 1).</summary>
    Sale,
}

/// <summary>
/// Hauseigene Lagercodes im EAN-13-Format: <c>20</c> (GS1-Bereich für geschäftsinterne Nutzung) + Klassenziffer + 9-stellige Laufnummer + Prüfziffer.
/// Die Bereiche <c>21</c> bis <c>29</c>, <c>02</c>, <c>90</c> und <c>91</c> werden nie vergeben. Rein, ohne Datenbank.
/// </summary>
public static class StockCodes
{
    public const long MaxSequence = 999_999_999;

    private const string InternalPrefix = "20";
    private const int CodeLength = 13;

    /// <summary>Der 13-stellige Code zur Klasse und Laufnummer (1 bis <see cref="MaxSequence"/>).</summary>
    public static string Format(StockCodeKind kind, long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sequence, MaxSequence);
        var body = $"{InternalPrefix}{KindDigit(kind)}{sequence:D9}";
        return body + CheckDigit(body);
    }

    /// <summary>Ob die letzte Ziffer zu den davor passt (GS1 Modulo 10); gilt für 8, 12, 13 und 14 Ziffern.</summary>
    public static bool IsValidCheckDigit(string? digits) =>
        digits is { Length: 8 or 12 or 13 or 14 }
        && digits.All(char.IsAsciiDigit)
        && CheckDigit(digits[..^1]) == digits[^1];

    /// <summary>Ob der Text ein gültiger hauseigener Code ist (13 Ziffern, beginnt mit <c>20</c>, Prüfziffer stimmt).</summary>
    public static bool IsInternal(string? code) =>
        code is { Length: CodeLength } && code.StartsWith(InternalPrefix, StringComparison.Ordinal) && IsValidCheckDigit(code);

    private static char KindDigit(StockCodeKind kind) => kind switch
    {
        StockCodeKind.Sale => '1',
        StockCodeKind.Material => '5',
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>Prüfziffer zum Text ohne Prüfziffer: Gewichte 3 und 1 von rechts, beginnend mit 3.</summary>
    private static char CheckDigit(string body)
    {
        var sum = 0;
        for (var i = 0; i < body.Length; i++)
        {
            var weight = (body.Length - 1 - i) % 2 == 0 ? 3 : 1;
            sum += (body[i] - '0') * weight;
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }
}
