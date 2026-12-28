using System.Globalization;

namespace AispaStudio.Api.Assistant.Answers;

/// <summary>Tage und Zeiträume in Worten und als Grenzen; was eine Frage nennt, liest die KI.</summary>
internal static class AnswerDates
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <summary>Der Zeitraum in Worten: „Oktober 2026“, „3. Quartal 2026“, „am 22.10.2026“ oder „01.10.2026 bis 22.10.2026“.</summary>
    public static string Describe(DateOnly from, DateOnly until)
    {
        if (from == until)
        {
            return $"am {from.ToString("dd.MM.yyyy", German)}";
        }

        if (from.Day == 1 && until == from.AddMonths(1).AddDays(-1))
        {
            return from.ToString("MMMM yyyy", German);
        }

        if (from.Day == 1 && (from.Month - 1) % 3 == 0 && until == from.AddMonths(3).AddDays(-1))
        {
            return $"{((from.Month - 1) / 3) + 1}. Quartal {from.Year}";
        }

        return $"{from.ToString("dd.MM.yyyy", German)} bis {until.ToString("dd.MM.yyyy", German)}";
    }

    /// <summary>„Freitag, 23.10.2026“.</summary>
    public static string Long(DateOnly day) => day.ToString("dddd, dd.MM.yyyy", German);

    /// <summary>
    /// Die Zeit, die eine Frage an ihrem Tag meint, in UTC (Beginn einschließlich, Ende ausschließlich): ohne Tageszeit der ganze Tag, mit Tageszeit („heute nachmittag“) die
    /// Grenzen der Warteliste (<see cref="Online.Waitlist.Window"/>).
    /// </summary>
    public static (DateTimeOffset From, DateTimeOffset Until) Window(BusinessQuestion question, DateOnly today, TimeZoneInfo zone) =>
        Online.Waitlist.Window(question.Part ?? Contracts.DayPart.Any, question.From ?? today, zone);

    /// <summary>Die Tageszeit in Worten, „vormittags“, „nachmittags“, „abends“; ohne Tageszeit leer.</summary>
    public static string PartWord(Contracts.DayPart? part) => part switch
    {
        Contracts.DayPart.Morning => "vormittags",
        Contracts.DayPart.Afternoon => "nachmittags",
        Contracts.DayPart.Evening => "abends",
        _ => "",
    };
}
