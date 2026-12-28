using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Controls;

/// <summary>Was ein Zahlenfeld verlangt: Grenzen und wie viele Nachkommastellen erlaubt sind (0 = ganze Zahl).</summary>
public sealed record NumberRules(decimal? Minimum = null, decimal? Maximum = null, int DecimalPlaces = 0, bool PercentSign = false);

/// <summary>
/// Liest Zahlen (Design-Brief 5.19) mit Dezimal- und Tausenderzeichen der Region, mit der festen Region Dezimalkomma und Tausenderpunkt; Minus nur bei
/// einem Minimum unter 0. Formeln werden nicht gerechnet.
/// Ungültiges ist ein Fehlertext mit den Grenzen des Feldes, nie stilles Begrenzen. Leer heißt „keine Angabe“.
/// </summary>
public static class NumberInputParser
{
    public const string FormatErrorKey = TextKeys.Keys.Input.Number.Format;

    public const string WholeErrorKey = TextKeys.Keys.Input.Number.Whole;

    public const string MissingErrorKey = TextKeys.Keys.Input.Number.Missing;

    /// <summary>
    /// Tippen erlaubt: Ziffern, Komma, Punkt, Apostroph und Leerzeichen (welches Dezimal- und welches Tausenderzeichen ist, sagt die Region) und bei einem
    /// Minimum unter 0 das Minus.
    /// </summary>
    public static string AllowedCharacters(NumberRules rules) =>
        $"0123456789{GermanNumbers.TypedSigns}{(rules.Minimum < 0 ? "-" : "")}{(rules.PercentSign ? "%" : "")}";

    public static string Format(decimal value, NumberRules rules) =>
        value.ToString(rules.DecimalPlaces > 0 ? $"#,##0.{new string('#', rules.DecimalPlaces)}" : "#,##0", GermanNumbers.Format);

    /// <summary>Für ViewModels: die Zahl oder null, wenn leer oder nicht lesbar.</summary>
    public static decimal? TryParse(string? text, NumberRules? rules = null) => Parse(text, rules).Value;

    public static InputResult<decimal> Parse(string? text, NumberRules? rules = null, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        rules ??= new NumberRules();
        var raw = (text ?? "").Trim();
        // Felder in Prozent: Genau ein Prozentzeichen am Ende gehört zur Eingabe („10 %“, „10%“). Mitten in der Zahl bleibt es ein Fehler („1%5“).
        if (rules.PercentSign && raw.EndsWith('%'))
        {
            raw = raw[..^1].TrimEnd();
        }

        if (raw.Length == 0)
        {
            return InputResult.Empty<decimal>();
        }

        if (!GermanNumbers.TryRead(raw, groupSignMayBeDecimal: false, GermanNumbers.Format, out var negative, out var integerDigits, out var fractionDigits)
            || (negative && rules.Minimum is not < 0))
        {
            return InputResult.Fail<decimal>(texts.Translate(FormatErrorKey));
        }

        fractionDigits = fractionDigits.TrimEnd('0');
        if (fractionDigits.Length > rules.DecimalPlaces)
        {
            return InputResult.Fail<decimal>(rules.DecimalPlaces == 0
                ? texts.Translate(WholeErrorKey)
                : texts.Translate(TextKeys.Keys.Input.Number.DecimalPlaces, new { count = rules.DecimalPlaces }));
        }

        var value = GermanNumbers.ToDecimal(negative, integerDigits, fractionDigits);
        return RangeError(value, rules, texts) is { } error ? InputResult.Fail<decimal>(error) : InputResult.Ok<decimal>(value);
    }

    /// <summary>Ein Schritt; das Ergebnis liegt in den Grenzen (kein Umlauf). Ohne Wert beginnt er beim Minimum, sonst bei 0.</summary>
    public static decimal Step(decimal? value, decimal delta, NumberRules? rules = null)
    {
        rules ??= new NumberRules();
        var target = value is { } current ? current + delta : rules.Minimum ?? 0m;
        return Math.Clamp(target, rules.Minimum ?? decimal.MinValue, rules.Maximum ?? decimal.MaxValue);
    }

    private static string? RangeError(decimal value, NumberRules rules, ITranslator texts) => (rules.Minimum, rules.Maximum) switch
    {
        ({ } min, { } max) when value < min || value > max => texts.Translate(TextKeys.Keys.Input.Number.Between, new { min = Format(min, rules), max = Format(max, rules) }),
        ({ } min, null) when value < min => texts.Translate(TextKeys.Keys.Input.Number.AtLeast, new { min = Format(min, rules) }),
        (null, { } max) when value > max => texts.Translate(TextKeys.Keys.Input.Number.AtMost, new { max = Format(max, rules) }),
        _ => null,
    };
}
