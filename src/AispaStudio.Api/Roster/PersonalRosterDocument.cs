using System.Globalization;
using AispaStudio.Api.Documents;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Roster;

/// <summary>
/// Persönlicher Dienstplan als PDF: A4 hoch, je Person eine Seite mit Tag, Dienst und Stunden, eine oder vier Wochen. Geteilte Dienste nennen beide Zeiten, ein Dienst an einem anderen
/// Standort dessen Namen, Abwesenheiten stehen immer nur als „abwesend“ (der Grund gehört nicht auf ein Blatt, das herumgereicht wird), freie Tage als „frei“. Die Notiz des Tages gilt der
/// Person und steht dabei. Je Woche eine Zwischenzeile mit Kalenderwoche und Summe. Es gilt der veröffentlichte Stand.
/// </summary>
internal static class PersonalRosterDocument
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <summary>Eine Person mit ihren sichtbaren Plänen, ein Eintrag je Tag ab dem Montag der ersten Woche.</summary>
    public sealed record Person(string Name, IReadOnlyList<DayPlan> Days);

    /// <summary><paramref name="LocationName"/> ist der Standort, an dem die Person zu Hause ist; Dienste anderswo tragen den Namen ihres Standorts (<paramref name="LocationNames"/>).</summary>
    public sealed record Data(
        string FileLabel, Guid? LocationId, string? LocationName, DateOnly From, int Weeks, IReadOnlyList<Person> People,
        IReadOnlyDictionary<Guid, string> LocationNames, DateTimeOffset? PublishedAt);

    public static string FileName(Data data) => DocumentFiles.PdfName("Dienstplan", data.FileLabel, data.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public static byte[] Build(Data data, DocumentHeader header)
    {
        var pdf = new DocumentBuilder(PaperFormat.A4Portrait, header);
        var until = data.From.AddDays((7 * data.Weeks) - 1);
        if (data.People.Count == 0)
        {
            pdf.Title("Dienstplan");
            pdf.Paragraph($"{DocumentBuilder.Date(data.From)} – {DocumentBuilder.Date(until)}", muted: true);
            pdf.Paragraph("Im Zeitraum ist niemand eingeteilt.");
            return pdf.Build();
        }

        for (var index = 0; index < data.People.Count; index++)
        {
            if (index > 0)
            {
                pdf.PageBreak();
            }

            var person = data.People[index];
            pdf.Title($"Dienstplan {person.Name}");
            pdf.Paragraph(Subtitle(data, until, header), muted: true);
            pdf.Table(
                [new("Tag", 1.2), new("Dienst", 3.2), new("Stunden", 0.9, DocumentAlign.Right)],
                Rows(data, person), compact: data.Weeks > 1);
        }

        return pdf.Build();
    }

    private static string Subtitle(Data data, DateOnly until, DocumentHeader header)
    {
        var parts = new List<string> { $"{DocumentBuilder.Date(data.From)} – {DocumentBuilder.Date(until)}" };
        if (data.LocationName is not null)
        {
            parts.Add(data.LocationName);
        }

        if (data.PublishedAt is { } at)
        {
            parts.Add($"Veröffentlicht am {DocumentBuilder.DateTime(at, header.Zone)}");
        }

        return string.Join(" · ", parts);
    }

    private static IEnumerable<DocumentRow> Rows(Data data, Person person)
    {
        for (var week = 0; week < data.Weeks; week++)
        {
            var days = person.Days.Skip(7 * week).Take(7).ToList();
            var monday = data.From.AddDays(7 * week);
            yield return new DocumentRow(
                [$"KW {ISOWeek.GetWeekOfYear(monday.ToDateTime(TimeOnly.MinValue))} · {monday.ToString("dd.MM.", German)}–{monday.AddDays(6).ToString("dd.MM.", German)}", "", Hours(days.Sum(d => d.Hours))],
                Bold: true, Muted: true);
            foreach (var day in days)
            {
                // Grau hinterlegt ist nur eine ganztägige Abwesenheit; freie Tage bleiben weiß, sonst fielen sie mehr auf als die Dienste.
                var isAbsent = !day.Shifts.Any() && IsAbsent(day);
                yield return new DocumentRow([day.Date.ToString("ddd dd.MM.", German), Text(day, data), Hours(day.Hours)], MutedCells: isAbsent ? [1] : null);
            }
        }
    }

    private static string Hours(double hours) => hours > 0 ? DocumentBuilder.Number((decimal)Math.Round(hours, 2)) : "";

    /// <summary>Urlaub, Krankenstand oder Schulung (der Grund steht nie im Dokument).</summary>
    internal static bool IsAbsent(DayPlan day) => day.Entries.Any(e => e.Kind is RosterKind.Vacation or RosterKind.Sick or RosterKind.Training);

    private static string Text(DayPlan day, Data data)
    {
        var lines = new List<string>();
        if (day.Shifts.Any())
        {
            lines.Add(string.Join(", ", day.Shifts.Select(s => Shift(s, data))));
        }

        if (IsAbsent(day))
        {
            lines.Add("abwesend");
        }

        if (lines.Count == 0)
        {
            lines.Add("frei");
        }

        if (!string.IsNullOrWhiteSpace(day.Note))
        {
            lines.Add(day.Note.Trim());
        }

        return string.Join('\n', lines);
    }

    private static string Shift(RosterEntry entry, Data data)
    {
        var time = $"{entry.Start:HH:mm}–{entry.End:HH:mm}";
        return entry.LocationId is { } id && id != data.LocationId && data.LocationNames.TryGetValue(id, out var name) ? $"{time} {name}" : time;
    }
}
