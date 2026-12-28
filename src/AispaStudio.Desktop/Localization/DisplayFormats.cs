using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Schreibweise von Datum und Zahlen in der Anzeige, gespeist aus der Region (<see cref="ISystemRegion"/>). Die Uhrzeit ist immer „HH:mm“,
/// Wochentags- und Monatsnamen sind Sprache und bleiben deutsch. Belege, Tagesabschluss und Vorschauen von Lohn und Buchhaltung
/// nehmen stattdessen <see cref="LocationFormats"/> (ADR 0112, Nachtrag vom 27.12.2026).
/// </summary>
public sealed partial class DisplayFormats
{
    /// <summary>Uhrzeit, immer 24 Stunden mit Doppelpunkt, unabhängig von der Region.</summary>
    public const string TimePattern = "HH:mm";

    private static DisplayFormats? Cached;

    private readonly string _rangeStartPattern;

    public DisplayFormats(ISystemRegion region)
    {
        Region = region;
        // Wochentag und feste Texte gehören nicht zum kurzen Datum: Sonst schriebe „ddd, M/d/yyyy“ den Wochentag in jedes Datum, an manchen Stellen doppelt.
        ShortDatePattern = DateParts(region.ShortDatePattern).TrimEnd(' ', ',');
        ShortYearDatePattern = ShortDatePattern.Replace("yyyy", "yy", StringComparison.Ordinal);
        DayMonthPattern = WithoutYear(ShortDatePattern, "d", "M");
        PaddedDayMonthPattern = WithoutYear(ShortDatePattern, "dd", "MM");
        var startsWithYear = ShortDatePattern.StartsWith('y');
        // Beginn eines Zeitraums: Tag und Monat so breit wie im kurzen Datum, damit „5/03“ vor „5/11/2026“ steht und nicht „5/3“.
        _rangeStartPattern = startsWithYear
            ? ShortDatePattern
            : WithoutYear(ShortDatePattern, ShortDatePattern.Contains("dd", StringComparison.Ordinal) ? "dd" : "d", ShortDatePattern.Contains("MM", StringComparison.Ordinal) ? "MM" : "M");
        UnpaddedDatePattern = startsWithYear
            ? ShortDatePattern
            : ShortDatePattern.Replace("dd", "d", StringComparison.Ordinal).Replace("MM", "M", StringComparison.Ordinal);
        Numbers = new NumberFormatInfo { NumberDecimalSeparator = region.DecimalSeparator, NumberGroupSeparator = region.GroupSeparator, NegativeSign = "-" };
        var culture = (CultureInfo)Names.Clone();
        culture.DateTimeFormat.ShortDatePattern = ShortDatePattern;
        // „/“ im Muster steht für den Datumstrenner der Kultur: ohne diese Zeile schriebe „M/d/yyyy“ den 5. März als „3.5.2026“.
        if (Separator(ShortDatePattern) is { Length: > 0 } separator)
        {
            culture.DateTimeFormat.DateSeparator = separator[..1];
        }

        // de-AT hat den Doppelpunkt schon; die Zeile schützt, falls der Klon später aus einer anderen Kultur entsteht.
        culture.DateTimeFormat.TimeSeparator = ":";
        // Ein Zeichenpaar für Zahlen, Währung und Prozent: Sonst stünden in einer Zeile „1.234,50 €“ und „1 234“.
        culture.NumberFormat.NumberDecimalSeparator = culture.NumberFormat.CurrencyDecimalSeparator = culture.NumberFormat.PercentDecimalSeparator = region.DecimalSeparator;
        culture.NumberFormat.NumberGroupSeparator = culture.NumberFormat.CurrencyGroupSeparator = culture.NumberFormat.PercentGroupSeparator = region.GroupSeparator;
        ThreadCulture = CultureInfo.ReadOnly(culture);
    }

    /// <summary>
    /// Die Formate zur Region in <see cref="SystemRegion.Default"/>. Gemeinsamer Wert wie <see cref="Translations.Current"/>, weil statische Helfer
    /// wie <c>Money</c> und <c>StockFormat</c> nichts über den Konstruktor bekommen.
    /// </summary>
    public static DisplayFormats Current
    {
        get
        {
            var current = Cached;
            if (current is null || !ReferenceEquals(current.Region, SystemRegion.Default))
            {
                Cached = current = new DisplayFormats(SystemRegion.Default);
            }

            return current;
        }
    }

    /// <summary>Kultur der Wochentags- und Monatsnamen.</summary>
    public static CultureInfo Names { get; } = CultureInfo.GetCultureInfo("de-AT");

    public ISystemRegion Region { get; }

    /// <summary>Kurzes Datum, z. B. „dd.MM.yyyy“; ohne Wochentag und feste Texte.</summary>
    public string ShortDatePattern { get; }

    /// <summary>Kurzes Datum mit Tag und Monat ohne führende Nullen, z. B. „d.M.yyyy“; beginnt das kurze Datum mit dem Jahr, bleibt es unverändert („yyyy-MM-dd“).</summary>
    public string UnpaddedDatePattern { get; }

    /// <summary>Kurzes Datum mit zweistelligem Jahr, z. B. „dd.MM.yy“.</summary>
    public string ShortYearDatePattern { get; }

    /// <summary>Datum ohne Jahr und ohne führende Nullen, z. B. „d.M.“.</summary>
    public string DayMonthPattern { get; }

    /// <summary>Datum ohne Jahr mit führenden Nullen, z. B. „dd.MM.“.</summary>
    public string PaddedDayMonthPattern { get; }

    /// <summary>Zahlen mit den Trennzeichen der Region; das Minus ist immer „-“.</summary>
    public NumberFormatInfo Numbers { get; }

    /// <summary>Kultur der Threads der App: deutsch, mit Datumsmuster, Datumstrenner, Dezimal- und Tausenderzeichen der Region und festem Zeittrenner „:“.</summary>
    public CultureInfo ThreadCulture { get; }

    public string Date(DateOnly date) => date.ToString(ShortDatePattern, CultureInfo.InvariantCulture);

    public string Date(DateTime date) => date.ToString(ShortDatePattern, CultureInfo.InvariantCulture);

    /// <summary>Kurzes Datum mit zweistelligem Jahr, z. B. „05.03.26“.</summary>
    public string ShortYearDate(DateOnly date) => date.ToString(ShortYearDatePattern, CultureInfo.InvariantCulture);

    /// <inheritdoc cref="ShortYearDate(DateOnly)"/>
    public string ShortYearDate(DateTime date) => date.ToString(ShortYearDatePattern, CultureInfo.InvariantCulture);

    /// <summary>Tag und Monat ohne führende Nullen, z. B. „5.3.“.</summary>
    public string DayMonth(DateOnly date) => date.ToString(DayMonthPattern, CultureInfo.InvariantCulture);

    /// <inheritdoc cref="DayMonth(DateOnly)"/>
    public string DayMonth(DateTime date) => date.ToString(DayMonthPattern, CultureInfo.InvariantCulture);

    /// <summary>Tag und Monat mit führenden Nullen, z. B. „05.03.“.</summary>
    public string PaddedDayMonth(DateOnly date) => date.ToString(PaddedDayMonthPattern, CultureInfo.InvariantCulture);

    /// <inheritdoc cref="PaddedDayMonth(DateOnly)"/>
    public string PaddedDayMonth(DateTime date) => date.ToString(PaddedDayMonthPattern, CultureInfo.InvariantCulture);

    /// <summary>Kurzes Datum mit Tag und Monat ohne führende Nullen, z. B. „5.3.2027“; mit dem Jahr vorn das kurze Datum („2027-03-05“).</summary>
    public string UnpaddedDate(DateOnly date) => date.ToString(UnpaddedDatePattern, CultureInfo.InvariantCulture);

    /// <summary>
    /// Der Beginn eines Zeitraums, dessen Ende als kurzes Datum folgt: im selben Jahr ohne Jahr („01.03.“ vor „–05.11.2027“), Tag und Monat
    /// so breit wie im kurzen Datum. Über einen Jahreswechsel und mit dem Jahr vorn das ganze kurze Datum.
    /// </summary>
    public string RangeStart(DateOnly from, DateOnly until) =>
        from.Year != until.Year ? Date(from) : from.ToString(_rangeStartPattern, CultureInfo.InvariantCulture);

    public static string Time(DateTime time) => time.ToString(TimePattern, CultureInfo.InvariantCulture);

    public static string Time(TimeOnly time) => time.ToString(TimePattern, CultureInfo.InvariantCulture);

    /// <summary>Tag und Monat in der Reihenfolge und mit dem Trenner des kurzen Datums; nach einem Punkt als Trenner steht auch am Ende einer.</summary>
    private static string WithoutYear(string pattern, string day, string month)
    {
        var parts = DateParts(pattern);
        var dayAt = parts.IndexOf('d', StringComparison.Ordinal);
        var monthAt = parts.IndexOf('M', StringComparison.Ordinal);
        var separator = Separator(pattern);
        var (first, second) = dayAt <= monthAt ? (day, month) : (month, day);
        return $"{first}{separator}{second}{(separator.StartsWith('.') ? "." : "")}";
    }

    /// <summary>Die Zeichen zwischen dem ersten und dem zweiten Teil des Musters: „.“, „/“, „-“ oder „. “.</summary>
    private static string Separator(string pattern) => new([.. DateParts(pattern).SkipWhile(char.IsLetter).TakeWhile(c => !char.IsLetter(c))]);

    /// <summary>
    /// Das Muster ab seinem ersten Teil aus Tag, Monat oder Jahr, ohne Text in Anführungszeichen, maskierte Zeichen und Wochentag (ddd, dddd):
    /// ohne diese Bereinigung stünde bei „ddd, M/d/yyyy“ der Tag zuerst und der Trenner wäre „, “.
    /// </summary>
    private static string DateParts(string pattern) => new([.. NotPartOfTheDate().Replace(pattern, "").SkipWhile(c => !char.IsLetter(c))]);

    // Dieselbe Regel wie in DateInputParser, das die Eingabefelder zerlegt.
    [GeneratedRegex("""'[^']*'|"[^"]*"|\\.|d{3,}""")]
    private static partial Regex NotPartOfTheDate();
}
