using System.Globalization;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Gemeinsamer Kern für Zahlen- und Betragsfelder (Design-Brief 5.19, 5.20): Dezimal- und Tausenderzeichen der Region, Minus nur vorn.
/// Mit der festen Region sind das Dezimalkomma und Tausenderpunkt.
/// </summary>
internal static class GermanNumbers
{
    /// <summary>Was Zahlen- und Betragsfelder neben den Ziffern tippen lassen: Komma, Punkt, Apostroph (gerade und typografisch) und Leerzeichen.</summary>
    internal const string TypedSigns = ",.'’ ";

    /// <summary>Leerzeichen, die als Tausenderzeichen vorkommen: das einfache, das geschützte, das schmale geschützte und das schmale.</summary>
    private const string Spaces = " \u00A0\u202F\u2009";

    /// <summary>Die Zeichen der Region, bei jedem Zugriff neu gelesen: ein Wechsel der Region wirkt sofort.</summary>
    internal static NumberFormatInfo Format => DisplayFormats.Current.Numbers;

    /// <summary>
    /// Zerlegt die Eingabe in Vorzeichen, ganze Ziffern und Nachkommaziffern; false, wenn sie keine Zahl ist. <paramref name="format"/> nennt Dezimal-
    /// und Tausenderzeichen, in den Feldern die der Region (<see cref="Format"/>).
    /// <paramref name="groupSignMayBeDecimal"/>: ein einzelner Tausenderpunkt mit ein oder zwei Ziffern danach und ohne Dezimalzeichen gilt als
    /// Dezimalzeichen (mit der festen Region der Punkt der Zehnertastatur); das gilt nur für den Punkt, nie für Komma, Apostroph oder Leerzeichen.
    /// </summary>
    internal static bool TryRead(string text, bool groupSignMayBeDecimal, NumberFormatInfo format, out bool negative, out string integerDigits, out string fractionDigits)
    {
        negative = false;
        integerDigits = fractionDigits = "";
        var decimalSign = Sign(format.NumberDecimalSeparator);
        var groupSign = Sign(format.NumberGroupSeparator);
        // Leerzeichen gliedern nur, in jeder Region: am Rand fallen sie weg, zwischen Ziffern gelten sie nur in richtigen Dreiergruppen.
        if (!TryRemoveSpaces(text, out var value))
        {
            return false;
        }

        // Der gerade und der typografische Apostroph gelten gleich.
        if (groupSign == '’')
        {
            value = value.Replace('\'', '’');
        }
        // Franken stehen in jeder Region mit Punkt im Feld (Money.Input): Kennt die Region den Punkt nicht, gilt er im Betragsfeld als Dezimalzeichen.
        if (groupSignMayBeDecimal && decimalSign != '.' && groupSign != '.')
        {
            value = value.Replace('.', decimalSign);
        }

        if (value.StartsWith('-'))
        {
            negative = true;
            value = value[1..];
        }

        if (value.Length == 0 || value.Any(c => !char.IsAsciiDigit(c) && c != decimalSign && c != groupSign))
        {
            return false;
        }

        var decimalSigns = value.Count(c => c == decimalSign);
        var groupSigns = value.Count(c => c == groupSign);
        string integerPart;
        if (decimalSigns > 1)
        {
            return false;
        }

        if (decimalSigns == 1)
        {
            var at = value.IndexOf(decimalSign, StringComparison.Ordinal);
            integerPart = value[..at];
            fractionDigits = value[(at + 1)..];
        }
        else if (groupSignMayBeDecimal && groupSign == '.' && groupSigns == 1 && value.IndexOf(groupSign, StringComparison.Ordinal) is var group and > 0 && value.Length - group - 1 is 1 or 2)
        {
            integerPart = value[..group];
            fractionDigits = value[(group + 1)..];
        }
        else
        {
            integerPart = value;
        }

        if (fractionDigits.Any(c => !char.IsAsciiDigit(c)) || (integerPart.Length == 0 && fractionDigits.Length == 0) || !IsGrouped(integerPart, groupSign))
        {
            return false;
        }

        integerDigits = integerPart.Replace(groupSign.ToString(), "", StringComparison.Ordinal);
        if (integerDigits.Length == 0)
        {
            integerDigits = "0";
        }

        // Mehr als 15 Ziffern passen nicht mehr sicher in einen Betrag.
        return integerDigits.Length + fractionDigits.Length <= 15;
    }

    /// <summary>
    /// Zahl aus einem Mengenfeld ohne eigene Regeln (Lager, Aktionen, Urlaubskonto), mit Vorzeichen; null, wenn leer, keine Zahl oder mehrdeutig. Gelesen
    /// wird zuerst mit den Zeichen der Region („1.250“ ist mit Tausenderpunkt 1250). Sonst gilt ein einzelner Punkt oder ein einzelnes Komma als
    /// Dezimalzeichen, wenn es nichts anderes heißen kann: nie das Komma als Tausenderzeichen der Region, und nicht vor genau drei Ziffern, außer davor
    /// steht nichts oder nur 0 („0.125“, aber nicht „01.250“).
    /// </summary>
    internal static decimal? ReadQuantity(string? text)
    {
        var raw = (text ?? "").Trim().Replace('−', '-');
        if (raw is ['+', not '-', ..])
        {
            raw = raw[1..];
        }

        var region = Format;
        return Read(region) ?? (OtherDecimalSign(raw, region) is { } sign
            ? Read(new NumberFormatInfo { NumberDecimalSeparator = sign, NumberGroupSeparator = "" })
            : null);

        decimal? Read(NumberFormatInfo format) => TryRead(raw, groupSignMayBeDecimal: false, format, out var negative, out var integerDigits, out var fractionDigits)
            ? ToDecimal(negative, integerDigits, fractionDigits)
            : null;
    }

    private static string? OtherDecimalSign(string raw, NumberFormatInfo region)
    {
        var sign = region.NumberDecimalSeparator == "," ? "." : ",";
        if (sign == "," && region.NumberGroupSeparator == sign)
        {
            return null;
        }

        return raw.TrimStart('-').Split(sign) is [var head, var tail] && (tail.Length != 3 || head.All(c => c == '0')) ? sign : null;
    }

    /// <summary>
    /// Nimmt die Leerzeichen heraus; false, wenn eines zwischen Ziffern nicht als Tausenderzeichen steht: „1 234,50“ und „12 345 678“ gelten,
    /// „12 50“ und „1 2“ nicht, sonst läse das Feld 1250 und 12.
    /// </summary>
    private static bool TryRemoveSpaces(string text, out string value)
    {
        var groups = text.Trim(Spaces.ToCharArray()).Split(Spaces.ToCharArray());
        value = string.Concat(groups);
        if (groups.Length == 1)
        {
            return true;
        }

        var first = groups[0].TrimStart('-');
        var last = groups[^1];
        return first.Length is >= 1 and <= 3 && first[0] != '0' && first.All(char.IsAsciiDigit)
            && groups[1..^1].All(g => g.Length == 3 && g.All(char.IsAsciiDigit))
            && last.Length >= 3 && last[..3].All(char.IsAsciiDigit) && (last.Length == 3 || !char.IsAsciiDigit(last[3]));
    }

    /// <summary>Das eine Zeichen, das im Feld als Trennzeichen gilt; ohne Trennzeichen eines, das in keiner Eingabe vorkommt.</summary>
    private static char Sign(string separator) => separator.Length > 0 ? separator[0] : '\0';

    /// <summary>Ziffern, auf Wunsch mit Tausenderzeichen: „1234“ oder „1.234“, nie „1.23“ und nie mit führender Null („0.125“).</summary>
    private static bool IsGrouped(string integerPart, char groupSign)
    {
        if (integerPart.Length == 0)
        {
            return true;
        }

        var groups = integerPart.Split(groupSign);
        if (groups[0].Length == 0 || groups.Any(g => g.Any(c => !char.IsAsciiDigit(c))))
        {
            return false;
        }

        return groups.Length == 1 || (groups[0][0] != '0' && groups[0].Length <= 3 && groups.Skip(1).All(g => g.Length == 3));
    }

    internal static decimal ToDecimal(bool negative, string integerDigits, string fractionDigits)
    {
        var value = decimal.Parse($"{integerDigits}.{(fractionDigits.Length == 0 ? "0" : fractionDigits)}", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        return negative ? -value : value;
    }
}
