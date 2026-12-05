using System.Globalization;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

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
    /// Eine Warnung je offenem Fall, nur am heutigen Tag, auch wenn der Termin an einem anderen Tag lag. Nicht ausblendbar: sie endet erst, wenn ein Ersatztermin steht
    /// oder jemand „Kein Ersatz gewünscht“ bestätigt (T-180).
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
            all.Add(Message(state, $"failed-restore:{failure.AppointmentId}", MessageKind.FailedRestore, MessageSeverity.Warning, T(TextKeys.Keys.Calendar.View.Message7),
                T(TextKeys.Keys.Calendar.View.Message8, new { customerName = failure.CustomerName, treatmentName = failure.TreatmentName, when }),
                T(TextKeys.Keys.Calendar.View.Message9, new { customerName = failure.CustomerName }), trigger: failure.FailedAt.ToString("O", CultureInfo.InvariantCulture), since: failure.FailedAt,
                actionLabel: CanBook ? T(TextKeys.Keys.Calendar.View.Message10) : null, action: CanBook ? () => _ = FindReplacementAsync(failure) : null, dismissable: false,
                secondary: CanBook ? (T(TextKeys.Keys.Calendar.FailedRestore.NoReplacement), () => _ = DismissFailedRestoreAsync(failure)) : null));
        }
    }

    /// <summary>
    /// „Kein Ersatz gewünscht“ (T-180): fragt nach, weil es sich nicht zurücknehmen lässt; der Server schließt den Fall mit Name und Zeit.
    /// </summary>
    private async Task DismissFailedRestoreAsync(FailedRestoreDto failure)
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Calendar.FailedRestore.NoReplacementTitle),
            T(TextKeys.Keys.Calendar.View.Text3, new { customerName = failure.CustomerName }),
            T(TextKeys.Keys.Calendar.View.Text4), IsDestructive: false)).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _api.PostAsync<object>($"api/appointments/{failure.AppointmentId}/restoration/dismissal", null).ConfigureAwait(true);
        if (result.Ok)
        {
            ShowToast(T(TextKeys.Keys.Calendar.View.ShowToast5));
        }
        else if (result.Status != HttpStatusCode.NotFound)
        {
            // 404: den Fall gibt es nicht mehr (anderswo wiederhergestellt); das Nachladen nimmt die Warnung weg.
            ShowProblem(T(TextKeys.Keys.Calendar.View.ShowProblemTitle8), result.Error, action: () => _ = DismissFailedRestoreAsync(failure));
        }

        ReloadFailedRestores();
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
            ShowProblem(T(TextKeys.Keys.Calendar.View.ShowProblemTitle9), result.Error ?? T(TextKeys.Keys.Calendar.View.ShowProblemMessage2));
            return;
        }

        await ShowRestoreAtNewTimeAsync(new NewTimeRequest(appointment, SendCorrection: true, Conflict: null)).ConfigureAwait(true);
    }
}
