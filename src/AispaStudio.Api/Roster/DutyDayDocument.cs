using System.Globalization;
using AispaStudio.Api.Documents;

namespace AispaStudio.Api.Roster;

/// <summary>
/// „Dienste am Tag“ als PDF: A4 quer, je Person mit Dienst am Standort eine Zeile mit Balken auf einer gemeinsamen Zeitachse (ein geteilter Dienst hat zwei Balken), darunter die Besetzung
/// je Stunde und die Namen der Abwesenden ohne Grund. Dienste an anderen Standorten stehen nicht darauf. Es gilt der veröffentlichte Stand.
/// </summary>
internal static class DutyDayDocument
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    /// <summary>Ein Dienst in Minuten ab Mitternacht der Ortszeit.</summary>
    public sealed record Duty(int From, int Until);

    public sealed record Lane(string Name, IReadOnlyList<Duty> Duties);

    /// <summary><paramref name="Counts"/> ist die Besetzung je Stunde von <paramref name="FromHour"/> bis <paramref name="UntilHour"/> (ausschließlich); die Achse ist leer, wenn niemand Dienst hat. Ohne <paramref name="Opening"/> und ohne Dienst ist der Standort geschlossen; mit Diensten ohne Öffnung (z. B. an einem Sonntag) bestimmen die Dienste die Achse.</summary>
    public sealed record Data(
        string LocationName, DateOnly Date, string? Opening, IReadOnlyList<Lane> Lanes, IReadOnlyList<string> Absent, int FromHour, int UntilHour, IReadOnlyList<int> Counts);

    public static string FileName(Data data) => DocumentFiles.PdfName("Dienste", data.LocationName, data.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public static byte[] Build(Data data, DocumentHeader header)
    {
        var pdf = new DocumentBuilder(PaperFormat.A4Landscape, header);
        pdf.Title(data.Date.ToString("dddd, d. MMMM yyyy", German));
        pdf.Paragraph(Subtitle(data), muted: true);
        if (data.Opening is null && data.Lanes.Count == 0)
        {
            pdf.Paragraph("Der Standort ist an diesem Tag geschlossen.");
            return pdf.Build();
        }

        if (data.Lanes.Count == 0)
        {
            pdf.Paragraph("An diesem Tag ist niemand im Dienst.");
        }
        else
        {
            pdf.Timeline(
                data.FromHour,
                data.UntilHour,
                data.Lanes.Select(l => new DocumentLane(l.Name, [.. l.Duties.Select(d => new DocumentSpan(d.From / 60.0, d.Until / 60.0, $"{Clock(d.From)}–{Clock(d.Until)}"))])),
                data.Counts);
        }

        if (data.Absent.Count > 0)
        {
            pdf.Space();
            pdf.Paragraph($"Abwesend: {string.Join(", ", data.Absent)}");
        }

        return pdf.Build();
    }

    private static string Subtitle(Data data) =>
        (data.Opening, data.Lanes.Count) switch
        {
            (null, 0) => data.LocationName,
            (null, _) => $"{data.LocationName} · {data.Lanes.Count} im Dienst",
            _ => $"{data.LocationName} · {data.Lanes.Count} im Dienst · geöffnet {data.Opening}",
        };

    private static string Clock(int minute) => $"{minute / 60:00}:{minute % 60:00}";
}
