using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Api.Assistant;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>Test-KI: liest die Beispielmails der Tests.</summary>
internal sealed partial class FakeAiJson
{
    private static readonly Dictionary<string, string[]> LanguageWords = new()
    {
        ["de"] = ["ich", "und", "termin", "bitte", "gerne", "möchte", "hätte", "uhr", "am", "für", "grüße", "hallo", "guten"],
        ["en"] = ["i", "would", "appointment", "please", "like", "the", "and", "book", "regards", "hello", "for", "at"],
        ["fr"] = ["je", "rendez-vous", "bonjour", "merci", "voudrais", "pour", "le", "la", "et", "cordialement", "à"],
        ["it"] = ["vorrei", "appuntamento", "buongiorno", "grazie", "per", "il", "alle", "e", "saluti", "prenotare"],
    };

    private static readonly string[] CancelWords = ["stornier", "storno", "absage", "abzusagen", "komme nicht", "cancel", "annuler", "annule", "disdire", "cancellare"];
    private static readonly string[] RescheduleWords = ["verschieb", "umbuch", "verlegen", "reschedule", "move my", "déplacer", "decaler", "décaler", "spostare"];
    private static readonly string[] BookingWords = ["termin", "buchen", "reserv", "appointment", "book", "rendez-vous", "prenot", "appuntamento"];

    private static readonly Dictionary<string, DayOfWeek> Weekdays = new(StringComparer.OrdinalIgnoreCase)
    {
        ["montag"] = DayOfWeek.Monday,
        ["dienstag"] = DayOfWeek.Tuesday,
        ["mittwoch"] = DayOfWeek.Wednesday,
        ["donnerstag"] = DayOfWeek.Thursday,
        ["freitag"] = DayOfWeek.Friday,
        ["samstag"] = DayOfWeek.Saturday,
        ["sonntag"] = DayOfWeek.Sunday,
        ["monday"] = DayOfWeek.Monday,
        ["tuesday"] = DayOfWeek.Tuesday,
        ["wednesday"] = DayOfWeek.Wednesday,
        ["thursday"] = DayOfWeek.Thursday,
        ["friday"] = DayOfWeek.Friday,
        ["saturday"] = DayOfWeek.Saturday,
        ["sunday"] = DayOfWeek.Sunday,
        ["lundi"] = DayOfWeek.Monday,
        ["mardi"] = DayOfWeek.Tuesday,
        ["mercredi"] = DayOfWeek.Wednesday,
        ["jeudi"] = DayOfWeek.Thursday,
        ["vendredi"] = DayOfWeek.Friday,
        ["samedi"] = DayOfWeek.Saturday,
        ["dimanche"] = DayOfWeek.Sunday,
        ["lunedì"] = DayOfWeek.Monday,
        ["martedì"] = DayOfWeek.Tuesday,
        ["mercoledì"] = DayOfWeek.Wednesday,
        ["giovedì"] = DayOfWeek.Thursday,
        ["venerdì"] = DayOfWeek.Friday,
        ["sabato"] = DayOfWeek.Saturday,
        ["domenica"] = DayOfWeek.Sunday,
    };

    private static readonly (string[] Words, int Days)[] RelativeDays =
    [
        (["übermorgen", "day after tomorrow", "après-demain", "dopodomani"], 2),
        (["morgen", "tomorrow", "demain", "domani"], 1),
        (["heute", "today", "aujourd'hui", "oggi"], 0),
    ];

    private static readonly string[] Greetings =
    [
        "liebe grüße", "viele grüße", "beste grüße", "freundliche grüße", "mit freundlichen grüßen", "lg", "vg", "glg", "danke",
        "best regards", "kind regards", "regards", "best", "thanks", "thank you", "cheers",
        "cordialement", "bien à vous", "merci", "cordiali saluti", "saluti", "grazie", "distinti saluti",
    ];

    internal static MailAnalysis ReadMail(MailAnalysisRequest request)
    {
        var text = $"{request.Subject}\n{request.Body}";
        var lower = text.ToLowerInvariant();
        var language = DetectLanguage(lower);

        var treatment = FindByName(lower, request.Treatments);
        var location = FindByName(lower, request.Locations);
        var employee = FindByName(lower, request.Employees);

        var zone = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(request.ReceivedAt, zone).DateTime);
        var dates = FindDates(lower, today);
        var (from, until) = CalendarRequestService.FindTimes(lower);
        if (request.Earlier?.ToLowerInvariant() is { } before)
        {
            // Die Zeile mit dem Eingang ist kein Wunschtermin; relative Tage einer früheren Nachricht zählen ab ihrem Eingang.
            var earlier = ArrivalPattern().Replace(before, "");
            var arrivals = ArrivalPattern().Matches(before);
            var earlierDates = arrivals.Count == 0 ? FindDates(before, today) : arrivals.SelectMany((m, i) => FindDates(
                before[(m.Index + m.Length)..(i + 1 < arrivals.Count ? arrivals[i + 1].Index : before.Length)],
                DateOnly.ParseExact(m.Groups["day"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture)));
            // Antwort auf einen Vorschlag oder Hinweis der Rezeption: was die neue Nachricht nicht sagt, gilt von vorher.
            treatment ??= FindByName(earlier, request.Treatments);
            location ??= FindByName(earlier, request.Locations);
            employee ??= FindByName(earlier, request.Employees);
            dates = dates.Count > 0 ? dates : [.. earlierDates.Where(d => d >= today).Distinct().Order()];
            (from, until) = from is null && until is null ? CalendarRequestService.FindTimes(earlier) : (from, until);
        }

        var wishes = dates.Select(d => new RequestedTime(d, from, until)).ToList();

        var intent = Contains(lower, CancelWords) ? MailIntent.Cancellation
            : Contains(lower, RescheduleWords) ? MailIntent.Reschedule
            : Contains(lower, BookingWords) || treatment is not null || wishes.Count > 0 ? MailIntent.BookingRequest
            : lower.Contains('?', StringComparison.Ordinal) ? MailIntent.Question
            : MailIntent.Other;

        var (firstName, lastName, salutation, titles) = FindName(request.Body, request.FromName);
        var phone = PhonePattern().Match(request.Body) is { Success: true } p ? p.Value.Trim() : null;

        var summary = intent switch
        {
            MailIntent.BookingRequest =>
                $"Terminwunsch: {treatment?.Name ?? "Behandlung unklar"}"
                + (wishes.Count > 0 ? $", {string.Join(", ", wishes.Select(Describe))}" : ", ohne Datum"),
            MailIntent.Cancellation => "Möchte einen Termin absagen.",
            MailIntent.Reschedule => "Möchte einen Termin verschieben.",
            MailIntent.Question => "Frage ohne Terminwunsch.",
            _ => "Kein Terminwunsch erkannt.",
        };

        // Den Tag des bisherigen Termins nennen die Beispielmails nur bei Absagen und als Ziffern.
        DateOnly? appointmentDate = intent == MailIntent.Cancellation && NumericDatePattern().IsMatch(lower) ? dates.FirstOrDefault() : null;

        return new MailAnalysis(
            intent, language, firstName, lastName, phone, treatment?.Id, location?.Id, employee?.Id, wishes, summary, salutation, titles,
            AppointmentDate: appointmentDate,
            // Zusage in den Beispielmails: die Position („die zweite“).
            AcceptedProposal: request.Proposed is { Count: > 1 } && lower.Contains("die zweite", StringComparison.Ordinal) ? 2 : 0,
            Persons: lower.Contains("für mich und meine freundin", StringComparison.Ordinal) ? 2 : null,
            SeveralTreatments: lower.Contains("eine maniküre und eine", StringComparison.Ordinal));
    }

    private static string Describe(RequestedTime w) =>
        w.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
        + (w.From is { } f ? w.Until is { } u ? $" {f:HH\\:mm}–{u:HH\\:mm}" : $" {f:HH\\:mm}" : "");

    private static string DetectLanguage(string lower)
    {
        var words = WordPattern().Matches(lower).Select(m => m.Value).ToList();
        return LanguageWords
            .Select(l => (l.Key, Score: words.Count(w => l.Value.Contains(w))))
            .OrderByDescending(l => l.Score)
            .ThenBy(l => l.Key == "de" ? 0 : 1)
            .First().Key;
    }

    private static bool Contains(string lower, string[] words) => words.Any(w => lower.Contains(w, StringComparison.Ordinal));

    /// <summary>Längster Name, der im Text vorkommt; sonst ein Name, dessen markantes Wort (ab 5 Buchstaben) vorkommt.</summary>
    private static NamedOption? FindByName(string lower, IReadOnlyList<NamedOption> options)
    {
        var exact = options
            .Where(o => lower.Contains(o.Name.ToLowerInvariant(), StringComparison.Ordinal))
            .MaxBy(o => o.Name.Length);
        if (exact is not null)
        {
            return exact;
        }

        var words = WordPattern().Matches(lower).Select(m => m.Value).ToHashSet();
        var partial = options
            .Select(o => (Option: o, Hits: WordPattern().Matches(o.Name.ToLowerInvariant())
                .Select(m => m.Value).Count(w => w.Length >= 5 && words.Contains(w))))
            .Where(o => o.Hits > 0)
            .OrderByDescending(o => o.Hits)
            .ToList();

        // Nur eindeutige Treffer: „Massage“ passt auf mehrere Massagen und bleibt dann offen.
        return partial.Count == 1 || (partial.Count > 1 && partial[0].Hits > partial[1].Hits) ? partial[0].Option : null;
    }

    private static List<DateOnly> FindDates(string lower, DateOnly today)
    {
        var dates = new List<DateOnly>();

        foreach (Match m in NumericDatePattern().Matches(lower))
        {
            var day = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture);
            var month = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture);
            var year = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture) : today.Year;
            year = year < 100 ? 2000 + year : year;
            if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month))
            {
                var date = new DateOnly(year, month, day);
                // Ohne Jahr und schon vorbei: nächstes Jahr gemeint.
                dates.Add(!m.Groups["y"].Success && date < today ? date.AddYears(1) : date);
            }
        }

        foreach (Match m in IsoDatePattern().Matches(lower))
        {
            if (DateOnly.TryParseExact(m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                dates.Add(date);
            }
        }

        if (dates.Count == 0)
        {
            foreach (var (words, days) in RelativeDays)
            {
                if (words.Any(w => Regex.IsMatch(lower, $@"(?<![\p{{L}}]){Regex.Escape(w)}(?![\p{{L}}])")))
                {
                    dates.Add(today.AddDays(days));
                    break;
                }
            }
        }

        if (dates.Count == 0)
        {
            foreach (Match m in WordPattern().Matches(lower))
            {
                if (Weekdays.TryGetValue(m.Value, out var weekday))
                {
                    var offset = ((int)weekday - (int)today.DayOfWeek + 7) % 7;
                    dates.Add(today.AddDays(offset == 0 ? 7 : offset));
                }
            }
        }

        return [.. dates.Where(d => d >= today).Distinct().Order()];
    }

    /// <summary>
    /// Name aus der Grußformel am Ende („Liebe Grüße\nEva Muster“ oder „Liebe Grüße, Eva Muster“), sonst aus dem Absendernamen.
    /// Frau/Herr und vorangestellte Titel („Dr. Stefanie Huber“) stehen nie im Namen, sondern als Vorschlag daneben.
    /// </summary>
    private static (string? First, string? Last, CustomerSalutation? Salutation, string? Titles) FindName(string body, string? fromName)
    {
        var lines = body.Split('\n').Select(l => l.Trim().TrimEnd(',', '!', '.')).Where(l => l.Length > 0).ToList();
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var comma = lines[i].IndexOf(',', StringComparison.Ordinal);
            var signature = Greetings.Contains(lines[i].ToLowerInvariant()) ? (i + 1 < lines.Count ? lines[i + 1] : null)
                : comma > 0 && Greetings.Contains(lines[i][..comma].ToLowerInvariant()) ? lines[i][(comma + 1)..].Trim()
                : null;
            if (signature is not null && Signed(signature, strict: true) is { } signed)
            {
                return signed;
            }
        }

        return string.IsNullOrWhiteSpace(fromName) ? (null, null, null, null) : Signed(fromName, strict: false) ?? (null, null, null, null);
    }

    private static (string? First, string? Last, CustomerSalutation? Salutation, string? Titles)? Signed(string signature, bool strict)
    {
        var words = signature.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        CustomerSalutation? salutation = words.Count > 1 ? words[0] switch
        {
            "Frau" => CustomerSalutation.Female,
            "Herr" => CustomerSalutation.Male,
            _ => null,
        } : null;
        var titles = PersonNames.LeadingTitles(string.Join(' ', words.Skip(salutation is null ? 0 : 1)));
        var name = PersonNames.WithoutTitles(string.Join(' ', words.Skip(salutation is null ? 0 : 1)));
        if (strict && !NameLine().IsMatch(name))
        {
            return null;
        }

        var (first, last) = Split(name);
        return (first, last, salutation, titles);
    }

    private static (string? First, string? Last) Split(string name)
    {
        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => (null, null),
            1 => (parts[0], null),
            _ => (string.Join(' ', parts[..^1]), parts[^1]),
        };
    }

    [GeneratedRegex(@"[\p{L}][\p{L}'-]*")]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"(?<!\d)(?<d>\d{1,2})\.(?<m>\d{1,2})\.(?<y>\d{2,4})?(?![\d:])")]
    private static partial Regex NumericDatePattern();

    [GeneratedRegex(@"eingang der mail \(ortszeit [^)]+\): (?<day>\d{4}-\d{2}-\d{2}) \d{2}:\d{2}, \p{L}+\.\n")]
    private static partial Regex ArrivalPattern();

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b")]
    private static partial Regex IsoDatePattern();

    [GeneratedRegex(@"\+?\d[\d /-]{6,}\d")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"^\p{Lu}[\p{L}'-]+(?: \p{Lu}[\p{L}'-]+){0,3}$")]
    private static partial Regex NameLine();
}
