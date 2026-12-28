using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Tests;

/// <summary>
/// KI-Attrappe an der Naht <see cref="IAiJson"/>, ohne echten Aufruf. Ein Test kann eine feste Antwort vorbereiten: für das Lesen von
/// Treatwell-Mails als Objekt (<see cref="Answers"/>), für jede Aufgabe als JSON (<see cref="JsonAnswers"/>); die Marke muss im Prompt stehen.
/// Ohne Vorbereitung liest sie beim Terminwunsch und beim Antwortentwurf den Prompt zurück liest die Beispielmails selbst
/// (<see cref="ReadMail"/>) und antwortet mit den Textbausteinen (<see cref="TemplateBookingAssistant"/>). Alles andere fällt aus wie ein nicht
/// erreichbares Modell. Schemata dieser beiden Aufgaben dürfen keine Typ-Listen (z. B. mit <c>null</c>) tragen: nicht jeder Anbieter kann sie.
/// </summary>
internal sealed partial class FakeAiJson : IAiJson
{
    public static readonly ConcurrentDictionary<string, object> Answers = new();
    public static readonly ConcurrentDictionary<(string Marker, AiUsageTask Task), string> JsonAnswers = new();
    public static readonly ConcurrentDictionary<string, (string System, string Prompt)> Requests = new();

    /// <summary>So oft ist das Modell für eine Anfrage mit dieser Marke nicht erreichbar.</summary>
    public static readonly ConcurrentDictionary<string, int> Outages = new();

    /// <summary>Jeder Aufruf mit dieser Marke scheitert mit genau dieser Ausnahme.</summary>
    public static readonly ConcurrentDictionary<string, Exception> Failures = new();

    public async Task<T> AskAsync<T>(AiUsageTask task, string system, string prompt, Dictionary<string, JsonElement> schema, CancellationToken ct)
    {
        foreach (var (marker, failure) in Failures)
        {
            if (prompt.Contains(marker, StringComparison.Ordinal))
            {
                throw failure;
            }
        }

        var booking = task is AiUsageTask.BookingRequest or AiUsageTask.ReplyDraft;
        if (booking && HasTypeList(JsonSerializer.SerializeToElement(schema)))
        {
            throw new InvalidOperationException("Das Antwortschema enthält eine Typ-Liste (z. B. mit null).");
        }

        foreach (var (marker, left) in Outages)
        {
            if (left > 0 && prompt.Contains(marker, StringComparison.Ordinal) && Outages.TryUpdate(marker, left - 1, left))
            {
                throw new HttpRequestException("Die KI ist nicht erreichbar.");
            }
        }

        foreach (var ((marker, wanted), json) in JsonAnswers)
        {
            if (wanted == task && prompt.Contains(marker, StringComparison.Ordinal))
            {
                return Read<T>(json);
            }
        }

        foreach (var (marker, answer) in Answers)
        {
            if (!booking && prompt.Contains(marker, StringComparison.Ordinal))
            {
                Requests[marker] = (system, prompt);
                return answer is T typed ? typed : throw new InvalidOperationException("Falscher Antworttyp.");
            }
        }

        var text = prompt.ReplaceLineEndings("\n");
        return task switch
        {
            AiUsageTask.BookingRequest => Read<T>(Analyze(text)),
            AiUsageTask.ReplyDraft => Read<T>(await DraftByRulesAsync(text, ct)),
            _ => throw new InvalidOperationException("Die KI-Attrappe hat dafür keine Antwort."),
        };
    }

    private static T Read<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, ClaudeJson.Json) ?? throw new InvalidOperationException("Leere Antwort.");

    private static bool HasTypeList(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(p =>
            (p.Name == "type" && p.Value.ValueKind == JsonValueKind.Array) || HasTypeList(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().Any(HasTypeList),
        _ => false,
    };

    private static string Analyze(string prompt)
    {
        var treatments = Options(prompt, "Behandlungen (Nummer: Name):\n", "Standorte (Nummer: Name):");
        var locations = Options(prompt, "Standorte (Nummer: Name):\n", "Team (Nummer: Name):");
        var employees = Options(prompt, "Team (Nummer: Name):\n", "Eingang der Mail");
        var head = Head().Match(prompt);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(head.Groups["zone"].Value);
        var local = DateTime.ParseExact(head.Groups["at"].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var mail = Mail().Match(prompt);
        var earlier = Earlier().Match(prompt);

        var before = earlier.Success ? earlier.Groups["text"].Value.Split("\nSchon vorgeschlagene Zeiten (Nummer: Zeit):\n") : [];
        List<DateTime> proposed = before.Length > 1
            ? [.. before[1].Split('\n').Select(line => DateTime.ParseExact(line[^16..], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))]
            : [];

        var analysis = ReadMail(new MailAnalysisRequest(
            mail.Groups["email"].Value, mail.Groups["name"].Value is { Length: > 0 } name ? name : null, mail.Groups["subject"].Value,
            mail.Groups["body"].Value, new DateTimeOffset(local, zone.GetUtcOffset(local)), head.Groups["zone"].Value,
            treatments, locations, employees, before.Length > 0 ? before[0] : null, proposed));

        static int Number(IReadOnlyList<NamedOption> options, Guid? id) => options.Select(o => (Guid?)o.Id).ToList().IndexOf(id) + 1;
        static string Time(TimeOnly? time) => time?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
        return JsonSerializer.Serialize(new
        {
            intent = analysis.Intent.ToString(),
            language = analysis.Language,
            firstName = analysis.FirstName ?? "",
            lastName = analysis.LastName ?? "",
            salutation = analysis.Salutation?.ToString() ?? "None",
            titlesBefore = analysis.TitlesBefore ?? "",
            phone = analysis.Phone ?? "",
            treatment = Number(treatments, analysis.TreatmentId),
            location = Number(locations, analysis.LocationId),
            employee = Number(employees, analysis.EmployeeId),
            wishes = analysis.Wishes.Select(w => new { date = w.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), from = Time(w.From), until = Time(w.Until) }),
            appointmentDate = analysis.AppointmentDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            acceptedProposal = analysis.AcceptedProposal,
            persons = analysis.Persons ?? 0,
            severalTreatments = analysis.SeveralTreatments,
            summary = analysis.Summary,
        });
    }

    private static async Task<string> DraftByRulesAsync(string prompt, CancellationToken ct)
    {
        var facts = JsonSerializer.Deserialize<Facts>(prompt.Split('\n')[1], ClaudeJson.Json)!;
        var mail = Original().Match(prompt);
        static DateTime At(string value) => DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var draft = await new TemplateBookingAssistant().DraftReplyAsync(new ReplyRequest(
            facts.Sprache, Enum.Parse<ReplyCase>(facts.Fall), facts.Anrede, mail.Groups["subject"].Value, mail.Groups["body"].Value, facts.Spa,
            facts.Behandlung, facts.Standort, facts.Gebucht is { } booked ? At(booked) : null, [.. facts.Alternativen.Select(At)],
            facts.Fehlt, facts.Kurznachricht), ct);
        return JsonSerializer.Serialize(new { subject = draft.Subject, body = draft.Body });
    }

    /// <summary>Die Zeilen „1: Name“ zwischen zwei Überschriften des Katalogs, mit erfundenen Ids zum Zurückrechnen der Nummer.</summary>
    private static List<NamedOption> Options(string prompt, string after, string before)
    {
        var start = prompt.IndexOf(after, StringComparison.Ordinal) + after.Length;
        var block = prompt[start..prompt.IndexOf(before, start, StringComparison.Ordinal)];
        return [.. block.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => new NamedOption(Guid.NewGuid(), line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..]))];
    }

    private sealed record Facts(
        string Sprache, string Fall, string Anrede, string Spa, string? Behandlung, string? Standort, string? Gebucht,
        List<string> Alternativen, List<string> Fehlt, bool Kurznachricht);

    [GeneratedRegex(@"Eingang der Mail \(Ortszeit (?<zone>[^)]+)\): (?<at>\d{4}-\d{2}-\d{2} \d{2}:\d{2})")]
    private static partial Regex Head();

    [GeneratedRegex(@"<mail>\nVon: (?<name>[^\n]*) <(?<email>[^\n>]*)>\nBetreff: (?<subject>[^\n]*)\n\n(?<body>.*)\n</mail>", RegexOptions.Singleline)]
    private static partial Regex Mail();

    [GeneratedRegex(@"<mail>\nBetreff: (?<subject>[^\n]*)\n\n(?<body>.*)\n</mail>", RegexOptions.Singleline)]
    private static partial Regex Original();

    [GeneratedRegex(@"</mail>\n<vorher>\n(?<text>.*)\n</vorher>", RegexOptions.Singleline)]
    private static partial Regex Earlier();
}
