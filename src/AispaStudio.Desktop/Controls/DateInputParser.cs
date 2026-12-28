using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Controls;

/// <summary>Was ein Datumsfeld zusätzlich verlangt: Grenzen, Jahr, nicht in der Zukunft (Geburtstag).</summary>
public sealed record DateRules(DateOnly? Minimum = null, DateOnly? Maximum = null, bool RequireYear = false, bool NotInFuture = false);

/// <summary>
/// Liest und schreibt Datumsangaben in der Reihenfolge der Region (Design-Brief 5.17). Tag zuerst (de-AT): <c>21102026</c>, <c>211026</c>, <c>21.10.26</c>,
/// <c>21.10.</c>, <c>1.2.26</c>; Monat zuerst spiegelbildlich (<c>10212026</c>, <c>10/21/26</c>); Jahr zuerst <c>20261021</c>, <c>2026-10-21</c> und ohne Jahr <c>1021</c>, <c>10-21</c>.
/// Ein zweistelliges Jahr wird das Jahr, das heute am nächsten liegt (Geburtstag: nie in der Zukunft); ohne Jahr gilt das laufende.
/// Die Anzeige ist das Feldformat (<see cref="FieldPattern"/>), mit der festen Region <c>TT.MM.JJJJ</c>.
/// </summary>
public static partial class DateInputParser
{
    public const string FormatErrorKey = TextKeys.Keys.Input.Date.Format;

    public const string MissingErrorKey = TextKeys.Keys.Input.Date.Missing;

    public const string YearMissingErrorKey = TextKeys.Keys.Input.Date.YearMissing;

    /// <summary>Tippen erlaubt: Ziffern, Punkt, Schrägstrich und Bindestrich.</summary>
    public const string AllowedCharacters = "0123456789./-";

    public const int MaxLength = 10;

    private static readonly char[] Separators = ['.', '/', '-'];

    /// <summary>Die Beispiele in den Meldungen; geschrieben werden sie im Feldformat.</summary>
    private static readonly DateOnly ExampleDay = new(2026, 10, 21);

    private static readonly DateOnly ExampleBirthday = new(1985, 3, 14);

    private static string CurrentFieldPattern => FieldPattern(DisplayFormats.Current.ShortDatePattern);

    /// <summary>Der Text, den die App in ein Datumsfeld schreibt; <see cref="Parse"/> liest ihn als denselben Tag zurück.</summary>
    public static string Format(DateOnly date) => date.ToString(CurrentFieldPattern, CultureInfo.InvariantCulture);

    /// <summary>
    /// Das Feldformat zum kurzen Datum der Region: dieselbe Reihenfolge und derselbe Trenner, aber immer zweistelliger Tag und Monat,
    /// vierstelliges Jahr und keine Leerzeichen. Aus „d. M. yyyy“ wird „dd.MM.yyyy“, aus „M/d/yy“ wird „MM/dd/yyyy“.
    /// </summary>
    internal static string FieldPattern(string shortDatePattern)
    {
        // Text in Anführungszeichen, maskierte Zeichen und der Wochentag (ddd, dddd) sind weder Tag noch Trenner des Felds:
        // ohne diese Zeile würde aus „ddd, M/d/yyyy“ ein Feld mit dem Tag zuerst. Ein Monatsname (MMM, MMMM) zählt als Monat.
        var pattern = NotPartOfTheDate().Replace(shortDatePattern, "");
        var day = pattern.IndexOf('d', StringComparison.Ordinal);
        var month = pattern.IndexOf('M', StringComparison.Ordinal);
        var year = pattern.IndexOf('y', StringComparison.Ordinal);
        // Ein Muster ohne tippbaren Trenner (etwa „d MMM yyyy“) bekommt den Punkt.
        var found = pattern.IndexOfAny(Separators);
        var separator = found < 0 ? '.' : pattern[found];
        // Es gibt genau drei Reihenfolgen: Steht das Jahr vorn, folgt immer der Monat, auch bei „yyyy-dd-MM“.
        if (year >= 0 && year < day && year < month)
        {
            return $"yyyy{separator}MM{separator}dd";
        }

        return month >= 0 && month < day ? $"MM{separator}dd{separator}yyyy" : $"dd{separator}MM{separator}yyyy";
    }

    /// <summary>„Das Datum fehlt.“ mit dem Beispiel im Feldformat; für Felder und ViewModels, die ein leeres Pflichtfeld selbst melden.</summary>
    public static string MissingError(ITranslator texts) => texts.Translate(MissingErrorKey, new { example = Format(ExampleDay) });

    /// <summary>Der Text ohne Leerzeichen am Rand und um die Trenner: „05. 03. 2026“ wird „05.03.2026“. Das Feld fügt so ein, bevor es die Länge begrenzt.</summary>
    internal static string WithoutSpacesAroundSeparators(string? text) => SpacesAroundSeparator().Replace((text ?? "").Trim(), "$1");

    /// <summary>Der Text ist allein ein ganzes Datum aus Tag, Monat und Jahr, nicht nur ein Teil („5“, „21.10.“): Eingefügt ersetzt er den Inhalt des Felds.</summary>
    internal static bool IsWholeDate(string text, DateOnly today) =>
        text.Split(Separators, StringSplitOptions.RemoveEmptyEntries).Length == 3 && TryParse(text, today) is not null;

    /// <summary>Für ViewModels: das Datum oder null, wenn leer oder nicht lesbar.</summary>
    public static DateOnly? TryParse(string? text, DateOnly today, DateRules? rules = null) => Parse(text, today, rules).Value;

    /// <summary>Für ViewModels, wo das Datum Pflicht ist: das Datum oder ein Fehlertext (auch bei leerer Eingabe).</summary>
    public static (DateOnly? Date, string? Error) ParseRequired(string? text, DateOnly today, DateRules? rules = null, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var result = Parse(text, today, rules, texts);
        return result.IsEmpty ? (null, MissingError(texts)) : (result.Value, result.Error);
    }

    public static InputResult<DateOnly> Parse(string? text, DateOnly today, DateRules? rules = null, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        // Manche Regionen schreiben das Datum mit Leerzeichen um die Trenner („5. 3. 2026“): Sie gehören zum Trenner.
        var raw = WithoutSpacesAroundSeparators(text);
        if (raw.Length == 0)
        {
            return InputResult.Empty<DateOnly>();
        }

        // Ebenso ein Trenner nach dem dritten Teil („2026.03.05.“): Er fällt weg. „21.10.“ ohne Jahr bleibt, wie es ist.
        if (raw.Length > 1 && char.IsAsciiDigit(raw[^2]) && Separators.Contains(raw[^1]) && raw.Count(c => Separators.Contains(c)) == 3)
        {
            raw = raw[..^1];
        }

        var pattern = CurrentFieldPattern;
        if (raw.Length > MaxLength || raw.Any(c => !AllowedCharacters.Contains(c, StringComparison.Ordinal)) || !TrySplit(raw, pattern[0], out var parts))
        {
            return InputResult.Fail<DateOnly>(texts.Translate(FormatErrorKey, new { example = Format(ExampleDay) }));
        }

        rules ??= new DateRules();
        var (dayText, monthText, yearText) = parts;
        if (yearText is null && rules.RequireYear)
        {
            return InputResult.Fail<DateOnly>(texts.Translate(YearMissingErrorKey, new { example = Format(ExampleBirthday) }));
        }

        var day = int.Parse(dayText, CultureInfo.InvariantCulture);
        var month = int.Parse(monthText, CultureInfo.InvariantCulture);
        var year = yearText switch
        {
            null => today.Year,
            { Length: 4 } => int.Parse(yearText, CultureInfo.InvariantCulture),
            _ => Century(int.Parse(yearText, CultureInfo.InvariantCulture), day, month, today, rules.NotInFuture),
        };
        if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            // Den Tag gibt es nicht, also schreibt ihn kein DateOnly: die Zahlen stehen an den Stellen des Feldformats.
            var written = pattern.Replace("dd", $"{day:00}", StringComparison.Ordinal).Replace("MM", $"{month:00}", StringComparison.Ordinal)
                .Replace("yyyy", $"{year:0000}", StringComparison.Ordinal);
            return InputResult.Fail<DateOnly>(texts.Translate(TextKeys.Keys.Input.Date.NoSuchDay, new { date = written }));
        }

        var date = new DateOnly(year, month, day);
        var maximum = rules.NotInFuture && (rules.Maximum is null || rules.Maximum > today) ? today : rules.Maximum;
        return RangeError(date, rules.Minimum, maximum, texts) is { } error ? InputResult.Fail<DateOnly>(error) : InputResult.Ok<DateOnly>(date);
    }

    /// <summary>Ein Schritt in Tagen, Monaten oder Jahren; ohne Wert setzt der erste Schritt den heutigen Tag. Das Ergebnis liegt in den Grenzen.</summary>
    public static DateOnly Step(DateOnly? date, DateOnly today, int days = 0, int months = 0, int years = 0, DateRules? rules = null)
    {
        var target = date is { } current ? current.AddYears(years).AddMonths(months).AddDays(days) : today;
        if (rules?.Minimum is { } minimum && target < minimum)
        {
            target = minimum;
        }

        var maximum = rules?.NotInFuture == true && (rules.Maximum is null || rules.Maximum > today) ? today : rules?.Maximum;
        return maximum is { } max && target > max ? max : target;
    }

    private static string? RangeError(DateOnly date, DateOnly? minimum, DateOnly? maximum, ITranslator texts) => (minimum, maximum) switch
    {
        ({ } min, { } max) when date < min || date > max => texts.Translate(TextKeys.Keys.Input.Date.Between, new { min = Format(min), max = Format(max) }),
        ({ } min, null) when date < min => texts.Translate(TextKeys.Keys.Input.Date.OnOrAfter, new { min = Format(min) }),
        (null, { } max) when date > max => texts.Translate(TextKeys.Keys.Input.Date.OnOrBefore, new { max = Format(max) }),
        _ => null,
    };

    /// <summary>Das Jahrhundert, in dem das zweistellige Jahr heute am nächsten liegt; beim Geburtstag das jüngste, das nicht in der Zukunft liegt.</summary>
    private static int Century(int twoDigits, int day, int month, DateOnly today, bool notInFuture)
    {
        var candidates = new[] { (today.Year / 100 * 100) + twoDigits - 100, (today.Year / 100 * 100) + twoDigits, (today.Year / 100 * 100) + twoDigits + 100 };
        if (notInFuture)
        {
            var past = candidates.Where(y => y >= 1 && y <= today.Year && (y < today.Year || (month, day).CompareTo((today.Month, today.Day)) <= 0)).ToList();
            return past.Count > 0 ? past.Max() : candidates[0];
        }

        return candidates.Where(y => y >= 1).OrderBy(y => Math.Abs(y - today.Year)).ThenBy(y => y).First();
    }

    [GeneratedRegex("""'[^']*'|"[^"]*"|\\.|d{3,}""")]
    private static partial Regex NotPartOfTheDate();

    [GeneratedRegex("""\s*([./-])\s*""")]
    private static partial Regex SpacesAroundSeparator();

    /// <summary>Zerlegt die Eingabe in Tag, Monat und Jahr; <paramref name="first"/> ist der erste Teil des Feldformats: „d“, „M“ oder „y“.</summary>
    private static bool TrySplit(string raw, char first, out (string Day, string Month, string? Year) parts)
    {
        parts = default;
        var yearFirst = first == 'y';
        string[] pieces;
        if (raw.IndexOfAny(Separators) < 0)
        {
            // Nur Ziffern: TTMM, TTMMJJ oder TTMMJJJJ, bei Monat zuerst MMTT, MMTTJJ oder MMTTJJJJ, bei Jahr zuerst MMTT oder JJJJMMTT.
            pieces = (raw.Length, yearFirst) switch
            {
                (4, _) => [raw[..2], raw[2..]],
                (6 or 8, false) => [raw[..2], raw[2..4], raw[4..]],
                (8, true) => [raw[..4], raw[4..6], raw[6..]],
                _ => [],
            };
        }
        else
        {
            pieces = raw.Split(Separators);
            // „21.10.“ endet mit einem Trenner: kein Jahr.
            if (pieces.Length == 3 && pieces[2].Length == 0)
            {
                pieces = pieces[..2];
            }
        }

        if (yearFirst && pieces.Length == 3)
        {
            // Jahr zuerst: nur das vierstellige Jahr, „26-10-21“ wäre mehrdeutig.
            parts = (pieces[2], pieces[1], pieces[0]);
            return pieces[0].Length == 4 && pieces[1].Length is 1 or 2 && pieces[2].Length is 1 or 2;
        }

        if (pieces.Length is < 2 or > 3 || pieces[0].Length is < 1 or > 2 || pieces[1].Length is < 1 or > 2)
        {
            return false;
        }

        if (pieces.Length == 3 && pieces[2].Length is not (2 or 4))
        {
            return false;
        }

        var year = pieces.Length == 3 ? pieces[2] : null;
        parts = first == 'd' ? (pieces[0], pieces[1], year) : (pieces[1], pieces[0], year);
        return true;
    }
}
