using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Raumsperren im Kalender (ADR 0076): die schraffierte Fläche in der Spalte des Raums, die Meldung „n Termine im gesperrten Raum“ mit dem Knopf „Umbuchen …“ und die
/// Umbuchungshilfe (dasselbe Seitenfenster wie der Ausfall-Assistent). Der Kalender zeichnet nur, was der Server liefert; umgebucht wird erst nach „Gewählte übernehmen“.
/// </summary>
public partial class CalendarViewModel
{
    /// <summary>Sperren anlegen darf, wer Standorte verwaltet; der Kalender führt dazu in die Verwaltung (Reiter „Raumsperren“).</summary>
    public bool CanCloseRooms => AdminRequested is not null && _user.Rights.Contains(AccessRight.ManageLocation);

    /// <summary>
    /// Die Meldungen „n Termine im gesperrten Raum“: je Raumsperre des Tages und je fällige mit offenen Terminen, gleich wie fern sie beginnt. Eine Warnung, solange die Sperre später
    /// als in 14 Tagen beginnt, ein Fehler, wenn sie läuft oder in 14 Tagen beginnt (<see cref="RoomClosureBand.Urgent"/>, der Server rechnet es). Die Meldung bleibt, bis die Termine
    /// umgebucht sind; sie bucht nichts von selbst um.
    /// </summary>
    private void AddRoomClosures(MessageState state, List<MessageItem> all)
    {
        var bands = (_day?.RoomClosures ?? []).Concat(_day?.RoomClosuresDue ?? []).Where(b => b.OpenAppointments > 0).GroupBy(b => b.Id).Select(g => g.First()).OrderBy(b => b.From);
        foreach (var band in bands)
        {
            var termine = T(TextKeys.Keys.Closures.Cancelled.Appointments, new { count = band.OpenAppointments });
            var period = DayLayout.ClosurePeriod(band.From, band.Until, _zone, Translator);
            var lines = new List<string> { $"{band.RoomName}: {band.Title}, {period}" };
            if (!string.IsNullOrWhiteSpace(band.Reason))
            {
                lines.Add(T(TextKeys.Keys.Closures.Cancelled.Reason, new { reason = band.Reason }));
            }

            all.Add(Message(state, $"roomclosure:{band.Id}", MessageKind.RoomClosure, band.Urgent ? MessageSeverity.Error : MessageSeverity.Warning, T(TextKeys.Keys.Room.Calendar.Title),
                T(TextKeys.Keys.Calendar.View.Message28, new { roomName = band.RoomName, title = band.Title, period, termine }), T(TextKeys.Keys.Calendar.View.Message29, new { termine }), trigger: band.OpenAppointments.ToString(System.Globalization.CultureInfo.InvariantCulture),
                subjects: [new(MessageSubjectKind.Room, band.RoomId, band.RoomName)], lines: lines,
                actionLabel: CanBook ? T(TextKeys.Keys.Room.Calendar.Rebook) : null, action: CanBook ? () => OpenRoomClosureRebooking(band) : null));
        }
    }

    /// <summary>„n Termine umbuchen“ im Kopf des gesperrten Raums und „Umbuchen …“ der Meldung: die Umbuchungshilfe für die offenen Termine im Raum.</summary>
    private void OpenRoomClosureRebooking(RoomClosureBand band)
    {
        if (!CanBook || _resources is null)
        {
            return;
        }

        ClosePanels();
        Ghost = null;
        var zone = _zone;
        var assistant = new AbsenceAssistantViewModel(_api, _resources.Location.Id, band.Id, band.RoomName, texts => DayLayout.ClosurePeriod(band.From, band.Until, zone, texts), zone,
            async moved =>
            {
                ApplyAll(moved);
                await LoadAsync().ConfigureAwait(true);
            },
            () =>
            {
                Absence = null;
                Rebuild();
            }, translator: Translator);
        Absence = assistant;
        _ = assistant.LoadAsync();
        Rebuild();
    }

    /// <summary>Spaltenkopf eines gesperrten Raums: die Raumsperre mit den offenen Terminen suchen und die Umbuchungshilfe öffnen.</summary>
    private void OpenRoomClosureRebooking(CalendarColumn column)
    {
        var band = (_day?.RoomClosures ?? []).Concat(_day?.RoomClosuresDue ?? []).FirstOrDefault(b => b.Id == column.RoomClosureId);
        if (band is not null)
        {
            OpenRoomClosureRebooking(band);
        }
    }

    /// <summary>Rechtsklick auf den Kopf eines Raums: Termine umbuchen (wenn gesperrt mit offenen Terminen) und den Raum sperren.</summary>
    private List<CalendarAction> ActionsForRoomColumn(CalendarColumn column)
    {
        var actions = new List<CalendarAction>();
        if (CanBook && column.RoomClosureId is not null)
        {
            actions.Add(new(T(TextKeys.Keys.Room.Calendar.RebookAll), null, () => OpenRoomClosureRebooking(column)));
        }

        if (CanCloseRooms)
        {
            actions.Add(new(T(TextKeys.Keys.Room.Calendar.Close), null, () => AdminRequested!("masterData", "roomClosures", column.Id), Icon: Icons.Lock));
        }

        return actions;
    }
}
