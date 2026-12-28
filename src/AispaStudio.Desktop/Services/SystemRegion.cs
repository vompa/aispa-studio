using System.Globalization;
using System.Text.RegularExpressions;

namespace AispaStudio.Desktop.Services;

/// <summary>Schreibweise von Datum und Zahlen, wie sie jemand im Betriebssystem eingestellt hat (Systemgrenze).</summary>
public interface ISystemRegion
{
    /// <summary>Kurzes Datum als .NET-Muster, z. B. „dd.MM.yyyy“.</summary>
    string ShortDatePattern { get; }

    string DecimalSeparator { get; }

    string GroupSeparator { get; }
}

/// <summary>
/// Die Quelle, aus der <see cref="Localization.DisplayFormats"/> die Schreibweise der Anzeige nimmt: <c>Program.Main</c> setzt die Region des Betriebssystems
/// (<see cref="OsRegion"/>), Testaufbau und Design-Vorschau behalten die feste Region.
/// </summary>
internal static class SystemRegion
{
    public static ISystemRegion Default { get; set; } = new AustrianRegion();
}

/// <summary>Die bisherige feste Schreibweise der App: „31.12.2026“ und „1.234,50“. Windows wird hier nicht gelesen.</summary>
public sealed class AustrianRegion : ISystemRegion
{
    public string ShortDatePattern => "dd.MM.yyyy";

    public string DecimalSeparator => ",";

    public string GroupSeparator => ".";
}

/// <summary>
/// Die Schreibweise aus den Regionseinstellungen des Betriebssystems, gelesen aus der Kultur des Prozesses beim Start (ADR 0112, Nachtrag vom 27.12.2026).
/// Unbrauchbares fällt auf die feste österreichische Schreibweise zurück, Datum und Zeichenpaar getrennt.
/// </summary>
public sealed partial class OsRegion : ISystemRegion
{
    private const string NoBreakSpace = "\u00A0";

    private const string Apostrophe = "’";

    private OsRegion(string shortDatePattern, (string Decimal, string Group) signs)
    {
        ShortDatePattern = shortDatePattern;
        (DecimalSeparator, GroupSeparator) = signs;
    }

    public string ShortDatePattern { get; }

    public string DecimalSeparator { get; }

    public string GroupSeparator { get; }

    /// <summary>
    /// Die Region zur Kultur. Wirft nie: <c>Program.Main</c> ruft die Funktion als Erstes, auch vor der Datensicherung und den Aufrufen des Installers.
    /// </summary>
    public static ISystemRegion From(CultureInfo? culture)
    {
        var fallback = new AustrianRegion();
        return new OsRegion(
            Read(() => DatePattern(culture)) ?? fallback.ShortDatePattern,
            Read(() => Signs(culture)) ?? (fallback.DecimalSeparator, fallback.GroupSeparator));
    }

    private static T? Read<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception)
        {
            // Eine defekte Kultur (etwa eine beschädigte Anpassung) darf den Start nicht verhindern: Der Teil nimmt die feste Schreibweise.
            return default;
        }
    }

    /// <summary>
    /// Das kurze Datum als Tag, Monat und Jahr mit einem Trenner („d.M.yyyy“, „MM/dd/yyyy“, „yyyy-MM-dd“) oder null: ohne Wochentag, Ära, feste Texte,
    /// Richtungszeichen und Leerzeichen, das Jahr immer vierstellig.
    /// </summary>
    private static string? DatePattern(CultureInfo? culture)
    {
        if (culture?.DateTimeFormat is not { Calendar: GregorianCalendar } format)
        {
            return null;
        }

        var pattern = NotPartOfTheDate().Replace(format.ShortDatePattern, "");
        // „/“ steht im Muster für den Datumstrenner der Kultur.
        if (format.DateSeparator.Trim() is ("." or "-") and var dateSeparator)
        {
            pattern = pattern.Replace("/", dateSeparator, StringComparison.Ordinal);
        }

        // Trenner, die an einem entfernten Teil hingen, stehen jetzt am Rand: „ddd, M/d/yy“ beginnt mit dem Komma, „yyyy. MM. dd.“ endet mit dem Punkt.
        var match = DayMonthYear().Match(pattern.Trim(',', '.', '/', '-'));
        if (!match.Success)
        {
            return null;
        }

        var order = string.Concat(match.Groups[1].Value[0], match.Groups[3].Value[0], match.Groups[4].Value[0]);
        if (order is not ("dMy" or "Mdy" or "yMd"))
        {
            return null;
        }

        var separator = match.Groups[2].Value;
        return string.Join(separator, new[] { match.Groups[1].Value, match.Groups[3].Value, match.Groups[4].Value }.Select(part => part[0] == 'y' ? "yyyy" : part));
    }

    /// <summary>
    /// Dezimal- und Tausenderzeichen aus der Währungsschreibweise oder null. Ein Zeichensatz für Zahlen und Beträge: Windows führt für Deutsch (Österreich)
    /// bei Zahlen ein Leerzeichen als Tausenderzeichen, bei Währung den Punkt.
    /// </summary>
    private static (string Decimal, string Group)? Signs(CultureInfo? culture)
    {
        if (culture?.NumberFormat is not { } format || format.CurrencyDecimalSeparator is not ("," or "."))
        {
            return null;
        }

        var group = format.CurrencyGroupSeparator switch
        {
            "." or "," => format.CurrencyGroupSeparator,
            "'" or Apostrophe => Apostrophe,
            " " or NoBreakSpace or "\u202F" or "\u2009" => NoBreakSpace,
            _ => null,
        };
        return group is null || group == format.CurrencyDecimalSeparator ? null : (format.CurrencyDecimalSeparator, group);
    }

    // Text in Anführungszeichen, maskierte Zeichen, Wochentag (ddd, dddd), Ära (g), Richtungszeichen und Leerzeichen.
    [GeneratedRegex("""'[^']*'|"[^"]*"|\\.|d{3,}|g+|[\u200E\u200F\s]""")]
    private static partial Regex NotPartOfTheDate();

    [GeneratedRegex("""^(d{1,2}|M{1,2}|y+)([./-])(d{1,2}|M{1,2}|y+)\2(d{1,2}|M{1,2}|y+)$""")]
    private static partial Regex DayMonthYear();
}
