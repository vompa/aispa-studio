using System.Globalization;
using System.Text.RegularExpressions;

namespace AispaStudio.Api.MailIntake;

/// <summary>
/// Zusage auf vorgeschlagene Zeiten ohne KI: genau eine der gesendeten Zeiten passt zum genannten Tag (und zur Uhrzeit, wenn eine
/// dasteht). Bei Verneinung oder anderem Wunsch nichts; zitierte Zeilen zählen nicht.
/// </summary>
internal static partial class ProposalAnswer
{
    /// <returns>Stelle in <paramref name="proposed"/> (Ortszeiten) oder <c>null</c>.</returns>
    public static int? Match(string reply, IReadOnlyList<DateTime> proposed)
    {
        var lines = reply.Split('\n').Select(l => l.Trim()).TakeWhile(l => !QuoteStart().IsMatch(l)).Where(l => !l.StartsWith('>'));
        var text = string.Join('\n', lines).ToLowerInvariant();
        if (Refusal().IsMatch(text))
        {
            return null;
        }

        var weekdays = Enum.GetValues<DayOfWeek>().Where(day => Names(day).Any(name => Regex.IsMatch(text, $@"\b{name}\b"))).ToList();
        var dates = Date().Matches(text).Select(m => (Day: Number(m, "d"), Month: Number(m, "m"))).ToList();
        if (weekdays.Count == 0 && dates.Count == 0)
        {
            return null;
        }

        var times = Time().Matches(text).Select(m => (Hour: Number(m, "h"), Minute: m.Groups["min"].Success ? Number(m, "min") : 0)).ToList();
        var matches = Enumerable.Range(0, proposed.Count)
            .Where(i => (weekdays.Count == 0 || weekdays.Contains(proposed[i].DayOfWeek))
                && (dates.Count == 0 || dates.Contains((proposed[i].Day, proposed[i].Month)))
                && (times.Count == 0 || times.Contains((proposed[i].Hour, proposed[i].Minute))))
            .Take(2)
            .ToList();
        return matches is [var only] ? only : null;
    }

    private static IEnumerable<string> Names(DayOfWeek day) =>
        [CultureInfo.GetCultureInfo("de-AT").DateTimeFormat.GetDayName(day).ToLowerInvariant(), day.ToString().ToLowerInvariant()];

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^(-{2,}|_{5,}|(Am|On) .*(schrieb|wrote)|(Von|From):)")]
    private static partial Regex QuoteStart();

    [GeneratedRegex(@"\b(nicht|nichts|kein\w*|leider|lieber|statt\w*|ander\w*|absag\w*|stornier\w*|not|no|can't|cannot)\b")]
    private static partial Regex Refusal();

    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})\.\s?(?<m>\d{1,2})\.")]
    private static partial Regex Date();

    [GeneratedRegex(@"(?<![\d.])(?<h>\d{1,2})(:(?<min>\d{2})|\.(?<min>\d{2})(?=\s*uhr)|(?=\s*uhr))|\bum\s+(?<h>\d{1,2})(?![\d.:])")]
    private static partial Regex Time();
}
