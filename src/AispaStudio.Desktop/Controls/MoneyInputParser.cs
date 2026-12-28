using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Controls;

/// <summary>Was ein Betragsfeld zusätzlich verlangt: negativ nur bei Storno und Gutschrift, Grenzen.</summary>
public sealed record MoneyRules(bool AllowNegative = false, decimal? Minimum = null, decimal? Maximum = null);

/// <summary>
/// Liest Beträge mit <c>decimal</c> (Design-Brief 5.20) mit den Zeichen der Region. Mit der festen Region: <c>12</c> ergibt 12,00, <c>12,5</c> und <c>12.5</c> ergeben 12,50,
/// <c>1.234,56</c> ergibt 1.234,56, <c>1234</c> ergibt 1.234,00 (keine Kommaverschiebung). Mehr als zwei Nachkommastellen sind ein Fehler:
/// ein Betrag wird nie stumm gerundet (RKSV/TSE, ADR 0010). Leer heißt „keine Angabe“, nicht 0,00.
/// </summary>
public static class MoneyInputParser
{
    public const string FormatErrorKey = TextKeys.Keys.Input.Money.Format;

    public const string FractionErrorKey = TextKeys.Keys.Input.Money.Fraction;

    public const string NegativeErrorKey = TextKeys.Keys.Input.Money.Negative;

    public const string MissingErrorKey = TextKeys.Keys.Input.Money.Missing;

    /// <summary>Der Betrag, den die Meldungen als Beispiel nennen („12,50“).</summary>
    private const decimal ExampleAmount = 12.5m;

    /// <summary>Tippen erlaubt: Ziffern, Komma, Punkt, Apostroph, Leerzeichen und (nur bei Storno und Gutschrift) Minus.</summary>
    public static string AllowedCharacters(bool allowNegative) => allowNegative ? $"0123456789{GermanNumbers.TypedSigns}-" : $"0123456789{GermanNumbers.TypedSigns}";

    public static string Format(decimal amount) => amount.ToString("#,##0.00", GermanNumbers.Format);

    /// <summary>Meldung für ein leeres Pflichtfeld.</summary>
    public static string MissingError(ITranslator texts) => texts.Translate(MissingErrorKey, new { example = Format(ExampleAmount) });

    /// <summary>Für ViewModels: der Betrag oder null, wenn leer oder nicht lesbar.</summary>
    public static decimal? TryParse(string? text, MoneyRules? rules = null) => Parse(text, rules).Value;

    /// <summary>Der eine Leser für Beträge, auch für die Kassa (<c>Money.ParseInput</c>), mit den Zeichen der Region.</summary>
    public static InputResult<decimal> Parse(string? text, MoneyRules? rules = null, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        rules ??= new MoneyRules();
        // Ein Eurozeichen gilt nur am Rand („12,50 €“, „€ 12,50“). Mitten im Betrag bleibt es stehen und ergibt den Fehler: „12€50“ ist nie 1250.
        var raw = (text ?? "").Trim();
        raw = raw.StartsWith('€') ? raw[1..].TrimStart() : raw.EndsWith('€') ? raw[..^1].TrimEnd() : raw;
        if (raw.Length == 0)
        {
            return InputResult.Empty<decimal>();
        }

        if (!GermanNumbers.TryRead(raw, groupSignMayBeDecimal: true, GermanNumbers.Format, out var negative, out var integerDigits, out var fractionDigits))
        {
            return InputResult.Fail<decimal>(texts.Translate(FormatErrorKey, new { example = Format(ExampleAmount) }));
        }

        if (fractionDigits.Length > 2)
        {
            return InputResult.Fail<decimal>(texts.Translate(FractionErrorKey));
        }

        var amount = GermanNumbers.ToDecimal(negative, integerDigits, fractionDigits);
        if (negative && amount != 0 && !rules.AllowNegative)
        {
            return InputResult.Fail<decimal>(texts.Translate(NegativeErrorKey));
        }

        return RangeError(amount, rules, texts) is { } error ? InputResult.Fail<decimal>(error) : InputResult.Ok<decimal>(amount);
    }

    /// <summary>Ein Schritt (±1,00, Umschalt ±0,10, Bild ±10,00); ohne Wert beginnt er bei 0,00. Das Ergebnis liegt in den Grenzen.</summary>
    public static decimal Step(decimal? amount, decimal delta, MoneyRules? rules = null)
    {
        rules ??= new MoneyRules();
        var target = (amount ?? 0m) + delta;
        var lower = rules.Minimum ?? (rules.AllowNegative ? decimal.MinValue : 0m);
        var upper = rules.Maximum ?? decimal.MaxValue;
        return Math.Clamp(target, lower, upper);
    }

    private static string? RangeError(decimal amount, MoneyRules rules, ITranslator texts) => (rules.Minimum, rules.Maximum) switch
    {
        ({ } min, { } max) when amount < min || amount > max => texts.Translate(TextKeys.Keys.Input.Money.Between, new { min = Format(min), max = Format(max) }),
        ({ } min, null) when amount < min => texts.Translate(TextKeys.Keys.Input.Money.AtLeast, new { min = Format(min) }),
        (null, { } max) when amount > max => texts.Translate(TextKeys.Keys.Input.Money.AtMost, new { max = Format(max) }),
        _ => null,
    };
}
