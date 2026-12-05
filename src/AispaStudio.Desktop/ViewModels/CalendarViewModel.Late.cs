using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Verspätung: der Gast kommt später; der Termin bleibt an seiner Zeit, die Karte zeigt nur die Ankunft (Runde 6 Ä71) ----------
public partial class CalendarViewModel
{
    /// <summary>Auswahl im Rechtsklick „Kommt später“: drei Einträge, bei längerer Verspätung verschiebt die Rezeption den Termin (Runde 5 Ä32).</summary>
    public static readonly int[] LateChoices = [5, 10, 15];

    private List<CalendarAction> LateActions(AppointmentDto appointment)
    {
        var choices = LateChoices.Select(m => new CalendarAction(T(TextKeys.Keys.Calendar.Keyboard.MinutesLater, new { minutes = m }), null, () => _ = ReportLateAsync(appointment, m))).ToList();
        if (appointment.LateMinutes is not null)
        {
            choices.Add(new(T(TextKeys.Keys.Calendar.Keyboard.OnTimeAfterAll), null, () => _ = ReportLateAsync(appointment, 0)));
        }

        return choices;
    }

    /// <summary>Meldet die Verspätung an den Server (0 nimmt sie zurück); der Termin bleibt stehen.</summary>
    public async Task ReportLateAsync(AppointmentDto appointment, int minutes)
    {
        var result = await _api.PutAsync<AppointmentDto>($"api/appointments/{appointment.Id}/late", new ReportLateRequest(minutes)).ConfigureAwait(true);
        if (result.Value is not { } late)
        {
            ShowProblem(T(TextKeys.Keys.Calendar.View.ShowProblemTitle13), ConflictNotice.ToastText(result, _zone, Date, Translator), action: () => _ = ReportLateAsync(appointment, minutes));
            return;
        }

        Apply(late);
        if (minutes == 0)
        {
            ShowToast(T(TextKeys.Keys.Calendar.View.ShowToast9, new { customerName = late.CustomerName }));
            return;
        }

        var arrival = $"{DayLayout.Local(late.Start.AddMinutes(minutes), _zone):HH:mm}";
        ShowToast(T(TextKeys.Keys.Calendar.View.ShowToast10, new { customerName = late.CustomerName, minutes, arrival }));
    }
}
