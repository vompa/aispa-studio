using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Api.Assistant;
using AispaStudio.Api.Scheduling;

namespace AispaStudio.Api.Tests;

/// <summary>Test-KI: ordnet die Beispielsätze der Tests so ein, wie es eine echte KI tun soll.</summary>
internal sealed partial class FakeAssistantClassifier : IAssistantClassifier
{
    public Task<AssistantIntent> ClassifyAsync(string question, DateTimeOffset now, string timeZone, CancellationToken ct)
    {
        var text = question.ToLowerInvariant();
        var today = LocalTime.LocalDate(now, LocalTime.Zone(timeZone));

        if (FakeCommands.Detect(question) is { } command)
        {
            return Task.FromResult(new AssistantIntent(AssistantTask.Unknown, null, null, null, Order: command));
        }

        // Vor allem anderen: „Wie verschiebe ich einen Termin?“ enthält auch „Termin“.
        if (HowTo().IsMatch(text))
        {
            return Task.FromResult(new AssistantIntent(AssistantTask.Help, null, null, null, question));
        }

        if (FakeBusinessIntents.Detect(question, today) is { } business)
        {
            return Task.FromResult(business with { Part = FakeDates.Part(text) });
        }

        if (Figures().IsMatch(text))
        {
            var (from, until) = Period(text, today);
            return Task.FromResult(new AssistantIntent(AssistantTask.Figures, from, until, null));
        }

        if (CustomerWords().IsMatch(text))
        {
            return Task.FromResult(new AssistantIntent(AssistantTask.FindCustomer, null, null, CustomerQuery(question)));
        }

        if (Overview().IsMatch(text))
        {
            var day = Date(text, today) is { } named ? named
                : text.Contains("übermorgen", StringComparison.Ordinal) ? today.AddDays(2)
                : text.Contains("morgen", StringComparison.Ordinal) || text.Contains("tomorrow", StringComparison.Ordinal) ? today.AddDays(1)
                : today;
            return Task.FromResult(new AssistantIntent(AssistantTask.DayOverview, day, day, null, Part: FakeDates.Part(text)));
        }

        return Task.FromResult(new AssistantIntent(SlotWords().IsMatch(text) ? AssistantTask.FreeSlots : AssistantTask.Unknown, null, null, null));
    }

    /// <summary>„Wie mache ich …?“: gehört dem Handbuch, nie einem Antwortgeber.</summary>
    internal static bool IsHowTo(string lower) => HowTo().IsMatch(lower);

    /// <summary>Zeitraum der Auswertung; ohne Angabe die letzten sieben Tage bis heute.</summary>
    internal static (DateOnly From, DateOnly Until) Period(string text, DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        return text switch
        {
            _ when Date(text, today) is { } day => (day, day),
            _ when Regex.IsMatch(text, @"\b(gestern|yesterday)\b") => (today.AddDays(-1), today.AddDays(-1)),
            _ when Regex.IsMatch(text, @"\b(heute|today)\b") => (today, today),
            _ when Regex.IsMatch(text, @"(letzte|letzten|vergangene|vorige|vorigen)\s+woche|last week") => (monday.AddDays(-7), monday.AddDays(-1)),
            _ when Regex.IsMatch(text, @"(diese|dieser|aktuelle)\s+woche|this week") => (monday, today),
            _ when Regex.IsMatch(text, @"(letzte|letzten|vergangene|vorige|vorigen)n?\s+monat|last month") => (firstOfMonth.AddMonths(-1), firstOfMonth.AddDays(-1)),
            _ when Regex.IsMatch(text, @"(diese|dieser|diesen|aktuelle)n?\s+monat|this month") => (firstOfMonth, today),
            _ when Regex.Match(text, @"letzten\s+(\d{1,3})\s+tage|last\s+(\d{1,3})\s+days") is { Success: true } m =>
                (today.AddDays(1 - int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, CultureInfo.InvariantCulture)), today),
            _ => (today.AddDays(-6), today),
        };
    }

    /// <summary>Ein Datum wie „1.3.2027“ oder „01.03.“ (ohne Jahr das nächste solche Datum ab heute).</summary>
    internal static DateOnly? Date(string text, DateOnly today)
    {
        var match = DatePattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var day = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var month = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var year = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : today.Year;
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return null;
        }

        var date = new DateOnly(year, month, day);
        return !match.Groups[3].Success && date < today && day <= DateTime.DaysInMonth(year + 1, month) ? date.AddYears(1) : date;
    }

    /// <summary>Der gesuchte Name, die Nummer oder Adresse: was nach den Füllwörtern übrig bleibt.</summary>
    internal static string? CustomerQuery(string question)
    {
        if (Email().Match(question) is { Success: true } email)
        {
            return email.Value;
        }

        if (Phone().Match(question) is { Success: true } phone)
        {
            return phone.Value.Trim();
        }

        var words = Word().Matches(question).Select(m => m.Value)
            .Where(w => !StopWords.Contains(w.ToLowerInvariant()))
            .ToList();
        return words.Count == 0 ? null : string.Join(' ', words);
    }

    private static readonly HashSet<string> StopWords =
    [
        "wer", "ist", "wo", "wie", "was", "finde", "finden", "such", "suche", "suchen", "zeig", "zeige", "mir", "bitte", "den", "die", "das",
        "der", "dem", "von", "vom", "kunde", "kundin", "kunden", "gast", "gastes", "frau", "herr", "herrn", "telefonnummer", "nummer",
        "mail", "e-mail", "mailadresse", "adresse", "kontakt", "kontaktdaten", "hat", "haben", "termin", "termine", "nächsten", "nächster",
        "nächste", "wann", "kommt", "find", "customer", "guest", "phone", "number", "of", "the", "who", "is", "show", "me", "please",
        "und", "oder", "für", "mit", "eine", "einen", "ein", "unsere", "unserer", "unser",
    ];

    [GeneratedRegex(@"^\W*(wie|wo|was)\s+(mache|macht|kann|können|muss|soll|lege|erstelle|finde|geht|gehe|funktioniert|bedeutet|ändere|stelle|richte|trage|buche|storniere|verschiebe|drucke|schalte|lösche|melde|sehe|komme)\b|\banleitung\b|\bwie geht\b|\bhilfe (zu|zum|zur|bei)\b|\bhow (do|can|to)\b|\bwhere (do|can) i\b|\bschritt für schritt\b")]
    private static partial Regex HowTo();

    [GeneratedRegex(@"auslastung|umsatz|umsätze|kennzahl|statistik|no-?shows?|nicht erschienen|storno(s|quote)|auswertung|bericht|vergleich|wie lief|wie war|revenue|utili[sz]ation|report|kpi")]
    private static partial Regex Figures();

    [GeneratedRegex(@"\b(kunde|kundin|kunden|gast|frau|herr|herrn|telefonnummer|nummer von|mail von|mailadresse|kontaktdaten|wer ist|customer|guest|who is|mrs|mr)\b")]
    private static partial Regex CustomerWords();

    [GeneratedRegex(@"überblick|übersicht|was steht|wie viele termine|programm|agenda|meine termine|tagesplan|termine (heute|morgen)|overview|schedule")]
    private static partial Regex Overview();

    [GeneratedRegex(@"frei|zeit|termin|lücke|slot|wann|platz|available|free|when")]
    private static partial Regex SlotWords();

    [GeneratedRegex(@"\b(\d{1,2})\.(\d{1,2})\.(\d{4})?")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<![\p{L}\d])\+?\d[\d /-]{5,}\d(?![\p{L}\d])")]
    private static partial Regex Phone();

    [GeneratedRegex(@"[\p{L}][\p{L}'-]+")]
    private static partial Regex Word();
}
