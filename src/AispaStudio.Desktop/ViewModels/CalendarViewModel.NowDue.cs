using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- „Jetzt zu tun“: Bereitstellen und Raumpflege, versäumt oder gleich fällig, als eigene Gruppe der Meldungen ----------
public partial class CalendarViewModel
{
    /// <summary>So oft holt der Kalender „Jetzt zu tun“ nach; was versäumt oder fällig ist, rechnet der Server.</summary>
    private static readonly TimeSpan NowDueRefresh = TimeSpan.FromMinutes(1);

    private IReadOnlyList<NowDueItemDto> _nowDue = [];
    private DateTimeOffset _nowDueLoadedAt = DateTimeOffset.MinValue;

    private async Task LoadNowDueAsync(Guid locationId)
    {
        _nowDueLoadedAt = _time.GetUtcNow();
        if (_api.IsOffline)
        {
            return;
        }

        // Ohne Antwort bleibt der letzte Stand; ein Fehler ist keine Meldung.
        var result = await _api.GetAsync<NowDueDto>($"api/locations/{locationId}/now-due").ConfigureAwait(true);
        if (locationId == Location?.Id && result.Value is { } nowDue)
        {
            _nowDue = nowDue.Items;
            RefreshMessages();
        }
    }

    /// <summary>Für den Takt des Kalenders: jede Minute neu holen.</summary>
    private void RefreshNowDueIfDue()
    {
        if (Location is { } location && _time.GetUtcNow() - _nowDueLoadedAt >= NowDueRefresh)
        {
            _ = LoadNowDueAsync(location.Id);
        }
    }

    /// <summary>
    /// Je Eintrag eine Karte in der Reihenfolge des Servers (Versäumtes zuerst). Versäumtes ist eine Warnung und zählt am Knopf, gleich Fälliges ist ein Hinweis
    /// und zählt nicht; versäumte Raumpflege zählt schon als „Raumpflege überfällig“. Nicht ausblendbar: ein Eintrag endet mit dem Haken.
    /// </summary>
    private void AddNowDue(List<MessageItem> all)
    {
        if (!IsToday)
        {
            return;
        }

        var offline = OfflineView;
        foreach (var item in _nowDue)
        {
            var missed = item.State == NowDueState.Missed;
            var serving = item.Kind == NowDueKind.Serving;
            // Der Text der Raumpflege nennt die Uhrzeit schon („Raum Zeder pflegen bis 12:20“); im Titel steht deshalb nur „Raumpflege“, der Raum darunter.
            var text = serving ? item.Text : T(TextKeys.Keys.Calendar.Messages.NowDue.Care);
            var title = T(TextKeys.Keys.Calendar.Messages.NowDue.Title, new { time = $"{DayLayout.Local(item.DueAt, _zone):HH:mm}", text });
            var subjects = new List<MessageSubject> { new(MessageSubjectKind.Room, item.RoomId, item.RoomName) };
            if (_day?.Appointments.FirstOrDefault(a => a.Id == item.AppointmentId) is { } appointment && _resources is not null)
            {
                subjects.Add(new(MessageSubjectKind.Person, appointment.EmployeeId, NameOfEmployee(appointment.EmployeeId)));
            }

            all.Add(new MessageItem
            {
                Texts = Translator,
                Key = $"now-due:{item.Kind}:{item.AppointmentId}:{item.ExtraId}",
                Trigger = item.State.ToString(),
                Kind = MessageKind.NowDue,
                Severity = missed ? MessageSeverity.Warning : MessageSeverity.Notice,
                Title = title,
                Text = item.CustomerName is { } guest ? T(TextKeys.Keys.Calendar.Messages.NowDue.GuestRoom, new { guest, room = item.RoomName }) : item.RoomName,
                ShortText = T(serving ? TextKeys.Keys.Calendar.Messages.NowDue.ServingMissed : TextKeys.Keys.Calendar.Messages.NowDue.CareMissed),
                Subjects = subjects,
                Since = item.DueAt,
                Help = ("kalender-meldungen", null),
                ActionLabel = T(TextKeys.Keys.Calendar.Messages.NowDue.Open),
                ActionCommand = new RelayCommand(() => OpenSearchHit(new CalendarSearchHit("", "", Date, item.AppointmentId))),
                OpenCommand = new RelayCommand(() => OpenSearchHit(new CalendarSearchHit("", "", Date, item.AppointmentId))),
                CheckCommand = CanCheckCare ? new RelayCommand(() => _ = CheckNowDueAsync(item), () => !offline) : null,
                CheckName = T(TextKeys.Keys.Calendar.Messages.NowDue.CheckName, new { title }),
                Counts = missed && serving,
            });
        }
    }

    /// <summary>Kästchen „Erledigt“: Bereitstellen über den Haken des Termins, Raumpflege wie am Streifen; danach „Jetzt zu tun“ und der Tag neu.</summary>
    private async Task CheckNowDueAsync(NowDueItemDto item)
    {
        if (item.Kind == NowDueKind.RoomCare && _day?.RoomCare?.Tasks.FirstOrDefault(t => t.AppointmentId == item.AppointmentId) is { } task)
        {
            await CheckCareAsync(task).ConfigureAwait(true);
        }
        else
        {
            var route = item.Kind == NowDueKind.Serving ? $"api/appointments/{item.AppointmentId}/extras/{item.ExtraId}/check" : $"api/appointments/{item.AppointmentId}/room-care";
            object body = item.Kind == NowDueKind.Serving ? new ServingCheck(true) : new RoomCareCheckInput(true);
            var result = await _api.PutAsync<object>(route, body).ConfigureAwait(true);
            if (!result.Ok)
            {
                ShowProblem(T(TextKeys.Keys.Calendar.View.ShowProblemTitle17), result.Error, action: () => _ = CheckNowDueAsync(item));
                return;
            }

            await ReloadOperationsAsync().ConfigureAwait(true);
        }

        if (Location is { } location)
        {
            await LoadNowDueAsync(location.Id).ConfigureAwait(true);
        }
    }
}
