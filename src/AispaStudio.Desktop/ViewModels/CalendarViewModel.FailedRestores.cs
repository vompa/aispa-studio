using System.Globalization;
using AispaStudio.Contracts;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Gescheitertes Zurücknehmen nach zugestellter Absage (T-156): Warnung „Ersatztermin fehlt“ ----------
public partial class CalendarViewModel
{
    /// <summary>So oft holt der Kalender die offenen Fälle nach, auch ohne neues Laden des Tages (ein anderer Rechner kann sie anlegen oder erledigen).</summary>
    private static readonly TimeSpan FailedRestoresRefresh = TimeSpan.FromMinutes(5);

    private List<FailedRestoreDto> _failedRestores = [];
    private DateTimeOffset _failedRestoresLoadedAt = DateTimeOffset.MinValue;

    private async Task LoadFailedRestoresAsync(LocationDto location)
    {
        _failedRestoresLoadedAt = _time.GetUtcNow();
        if (!CanBook)
        {
            _failedRestores = [];
            return;
        }

        // Welcher Fall offen ist, entscheidet der Server; ohne Antwort bleibt der letzte Stand.
        var result = await _api.GetAsync<List<FailedRestoreDto>>($"api/locations/{location.Id}/failed-restores").ConfigureAwait(true);
        if (location.Id == Location?.Id && result.Value is { } failures)
        {
            _failedRestores = failures;
            RefreshMessages();
        }
    }

    /// <summary>Für den Takt des Kalenders: alle paar Minuten die offenen Fälle neu holen.</summary>
    private void RefreshFailedRestoresIfDue()
    {
        if (Location is { } location && _time.GetUtcNow() - _failedRestoresLoadedAt >= FailedRestoresRefresh)
        {
            _ = LoadFailedRestoresAsync(location);
        }
    }

    /// <summary>Nach einem Versuch, eine Stornierung zurückzunehmen: der Fall kann entstanden oder erledigt sein.</summary>
    private void ReloadFailedRestores()
    {
        if (Location is { } location)
        {
            _ = LoadFailedRestoresAsync(location);
        }
    }

    /// <summary>
    /// Eine Warnung je offenem Fall, nur am heutigen Tag, auch wenn der Termin an einem anderen Tag lag. Nicht ausblendbar: sie endet erst, wenn ein Ersatztermin steht.
    /// </summary>
    private void AddFailedRestores(MessageState state, List<MessageItem> all)
    {
        if (!IsToday)
        {
            return;
        }

        foreach (var failure in _failedRestores)
        {
            var when = DayLayout.ShortDayTime(failure.Start, _zone);
            all.Add(Message(state, $"failed-restore:{failure.AppointmentId}", MessageKind.FailedRestore, MessageSeverity.Warning, "Ersatztermin fehlt",
                $"{failure.CustomerName} hat die Absage für {failure.TreatmentName}, {when} bekommen. Der Termin ließ sich nicht wiederherstellen. Ersatztermin buchen.",
                $"{failure.CustomerName}: Ersatztermin fehlt", trigger: failure.FailedAt.ToString("O", CultureInfo.InvariantCulture), since: failure.FailedAt,
                actionLabel: CanBook ? "Ersatztermin suchen" : null, action: CanBook ? () => _ = FindReplacementAsync(failure) : null, dismissable: false));
        }
    }

    /// <summary>
    /// „Ersatztermin suchen“: die bestehende Suche nach freier Zeit für den stornierten Termin (Vorschläge unter der Verschieben-Karte). Bestätigen nimmt die Stornierung
    /// zur neuen Zeit zurück; erst danach geht die Korrektur an den Gast.
    /// </summary>
    private async Task FindReplacementAsync(FailedRestoreDto failure)
    {
        var result = await _api.GetAsync<AppointmentDto>($"api/appointments/{failure.AppointmentId}").ConfigureAwait(true);
        if (result.Value is not { } appointment)
        {
            ShowProblem("Termin nicht geladen", result.Error ?? "Der Termin ließ sich nicht laden.");
            return;
        }

        await ShowRestoreAtNewTimeAsync(new NewTimeRequest(appointment, SendCorrection: true, Conflict: null)).ConfigureAwait(true);
    }
}
