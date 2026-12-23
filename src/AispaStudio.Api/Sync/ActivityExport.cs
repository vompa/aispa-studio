using System.Globalization;
using AispaStudio.Api.Exports;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Sync;

/// <summary>
/// Der Verlauf als Tabelle für Excel und CSV (ADR 0091): liest die Seiten des <see cref="ActivityFeed"/> mit den Filtern der Liste, ohne Zeilen zu Gesundheitsdaten
/// (Entscheidung des Auftraggebers, 29.11.2026), und macht je Eintrag eine Zeile, bei geänderten Werten je Wert eine. Mehr als <see cref="TableExport.MaxRows"/> Zeilen ergeben <c>null</c>.
/// </summary>
internal sealed class ActivityExport(ActivityFeed feed)
{
    private const int PageSize = 1000;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    private static readonly ExportColumn[] Columns =
    [
        new("Datum", ColumnKind.Date), new("Uhrzeit", ColumnKind.Time), new("Standort", ColumnKind.Text), new("Art", ColumnKind.Text), new("Text", ColumnKind.Text),
        new("Gast", ColumnKind.Text), new("Person", ColumnKind.Text), new("Kanal", ColumnKind.Text), new("Feld", ColumnKind.Text), new("Alt", ColumnKind.Text),
        new("Neu", ColumnKind.Text), new("Betrag", ColumnKind.Money), new("Zahlart", ColumnKind.Text), new("Beleg", ColumnKind.Text),
        new("Originalbeleg", ColumnKind.Text),
    ];

    public async Task<ExportTable?> TableAsync(ActivityFeed.Query query, TimeZoneInfo zone, CancellationToken ct)
    {
        var rows = new List<object?[]>();
        var page = query with { Before = null, Take = PageSize, ExcludeHealth = true, WithTotals = false };
        while (true)
        {
            var result = (await feed.ReadAsync(page, ct))!;
            foreach (var entry in result.Items)
            {
                rows.AddRange(RowsOf(entry, zone));
            }

            if (rows.Count > TableExport.MaxRows)
            {
                return null;
            }

            if (result.NextBefore is not { } next)
            {
                return new ExportTable("Verlauf", Columns, rows);
            }

            page = page with { Before = next };
        }
    }

    private static IEnumerable<object?[]> RowsOf(ActivityEntry entry, TimeZoneInfo zone)
    {
        var at = TimeZoneInfo.ConvertTime(entry.At, zone).DateTime;
        IReadOnlyList<ActivityValue> values = entry.Values.Count == 0 ? [new ActivityValue("", null, null)] : entry.Values;
        return values.Select(v => new object?[]
        {
            DateOnly.FromDateTime(at), TimeOnly.FromDateTime(at), entry.LocationName, KindText(entry.Kind), TextOf(entry), entry.CustomerName, entry.Actor, ChannelText(entry.Channel),
            v.Label.Length == 0 ? null : v.Label, v.Old, v.New, entry.Amount, Capitalized(entry.PaymentMethod), entry.ReceiptNumber, entry.OriginalReceiptNumber,
        });
    }

    /// <summary>Wie in der App steht die geänderte Behandlung bzw. die Person des Zugangs vor dem Satz. Beim Dienstplan fehlt die Person: Krankenstand ist ein Gesundheitsdatum und gehört nicht mit Namen in die Datei.</summary>
    private static string TextOf(ActivityEntry entry)
    {
        var subject = entry.Kind switch
        {
            ActivityKind.TreatmentChanged => entry.TreatmentName,
            ActivityKind.AccessChanged => entry.EmployeeName,
            _ => null,
        };
        return string.IsNullOrWhiteSpace(subject) ? entry.Text : $"{subject} · {entry.Text}";
    }

    private static string? Capitalized(string? text) => string.IsNullOrEmpty(text) ? text : $"{char.ToUpper(text[0], German)}{text[1..]}";

    /// <summary>Die Bezeichnungen der Seite „Verlauf“ in der App.</summary>
    private static string KindText(ActivityKind kind) => kind switch
    {
        ActivityKind.Booked => "Buchung",
        ActivityKind.Moved => "Verschoben",
        ActivityKind.Cancelled => "Storno",
        ActivityKind.Restored => "Storno zurückgenommen",
        ActivityKind.StatusChanged => "Status",
        ActivityKind.AppointmentChanged => "Termin geändert",
        ActivityKind.Paid => "Zahlung",
        ActivityKind.Deposit => "Anzahlung",
        ActivityKind.ReceiptVoided => "Beleg storniert",
        ActivityKind.CustomerCreated => "Neuer Kunde",
        ActivityKind.CustomerChanged => "Kundendaten",
        ActivityKind.TreatmentChanged => "Behandlung",
        ActivityKind.RosterChanged => "Dienstplan",
        ActivityKind.AccessChanged => "Zugang",
        ActivityKind.Request => "Anfrage",
        ActivityKind.Exported => "Export",
        ActivityKind.Imported => "Import",
        _ => "Firmendaten",
    };

    private static string ChannelText(ActivityChannel channel) => channel switch
    {
        ActivityChannel.Online => "Online",
        ActivityChannel.Assistant => "Terminannahme",
        ActivityChannel.Background => "Automatisch",
        _ => "Rezeption",
    };
}
