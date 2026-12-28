using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Krankmeldung aus dem Kalender und Ausfall-Assistent für die Termine einer abwesenden Person.</summary>
public partial class CalendarViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPanel))]
    public partial AbsenceAssistantViewModel? Absence { get; private set; }

    /// <summary>Krank melden ändert den Dienstplan und braucht deshalb das Recht der Standortleitung.</summary>
    public bool CanReportSick => _user.Rights.Contains(AccessRight.ManageLocation);

    /// <summary>Aktion der Meldung „Abwesenheit“: der Ausfall-Assistent für diese Person, auch aus der Raumansicht (dort ohne Personenspalte).</summary>
    private void OpenAbsenceOf(Guid employeeId)
    {
        if (ByRoom)
        {
            ShowTeam();
        }

        if (Columns.FirstOrDefault(c => c.Id == employeeId) is { } column)
        {
            OpenAbsence(column);
        }
    }

    /// <summary>„3 Termine umbuchen“ im Spaltenkopf oder Rechtsklick: Ersatz für die Termine dieser Person vorschlagen.</summary>
    public void OpenAbsence(CalendarColumn column)
    {
        if (!CanBook || _resources is null)
        {
            return;
        }

        if (column.IsRoom)
        {
            OpenRoomClosureRebooking(column);
            return;
        }

        ClosePanels();
        Ghost = null;
        var assistant = new AbsenceAssistantViewModel(_api, _resources.Location.Id, column.Id, column.Title, Date, _zone,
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
        // „Ohne Ersatz: informieren“ fragt nach, bevor Nachrichten hinausgehen.
        assistant.Dialogs = Dialogs;
        Absence = assistant;
        _ = assistant.LoadAsync();
        Rebuild();
    }

    /// <summary>
    /// Krank melden fragt nach (L10): Ein Fehlklick im Rechtsklick-Menü am Spaltenkopf ändert sonst sofort den Dienstplan, und zurücknehmen kann das nur
    /// die Leitung dort. Fokus auf „Abbrechen“ wie bei jeder zerstörenden Rückfrage.
    /// </summary>
    public async Task AskReportSickAsync(CalendarColumn column)
    {
        if (!CanReportSick || column.IsRoom || column.IsSick)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Calendar.View.Text, new { title = column.Title }),
            T(TextKeys.Keys.Calendar.Sick.Message, new { date = DisplayFormats.Current.PaddedDayMonth(Date) }),
            T(TextKeys.Keys.Calendar.View.Text2))).ConfigureAwait(true);
        if (answer.IsConfirmed)
        {
            await ReportSickAsync(column).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Krank melden für den angezeigten Tag: Der Dienstplan bekommt einen Krankenstand (sofort gültig), danach öffnet der
    /// Ausfall-Assistent für die offenen Termine.
    /// </summary>
    public async Task ReportSickAsync(CalendarColumn column)
    {
        if (!CanReportSick || _resources is null || column.IsRoom)
        {
            return;
        }

        var result = await _api.PutAsync<RosterDayResult>($"api/locations/{_resources.Location.Id}/roster/{column.Id}/{WireFormat.Date(Date)}",
            new RosterDayInput([new RosterEntry(RosterKind.Sick, null, null, null)], null)).ConfigureAwait(true);
        if (result.Value is null)
        {
            ShowProblem(T(TextKeys.Keys.Calendar.View.ShowProblemTitle), result.Error, action: () => _ = ReportSickAsync(column));
            return;
        }

        await LoadAsync().ConfigureAwait(true);
        var open = result.Value.AppointmentsOutsideShift.Count(a => a.Status is AppointmentStatus.Booked or AppointmentStatus.CheckedIn);
        ShowToast(T(TextKeys.Keys.Calendar.View.ShowToast, new { title = column.Title }));
        if (open > 0 && Columns.FirstOrDefault(c => c.Id == column.Id) is { } current)
        {
            OpenAbsence(current);
        }
    }

    /// <summary>Rechtsklick auf den Spaltenkopf einer Person.</summary>
    public IReadOnlyList<CalendarAction> ActionsForColumn(CalendarColumn column)
    {
        if (column.IsDay)
        {
            return [];
        }

        if (column.IsRoom)
        {
            return ActionsForRoomColumn(column);
        }

        if (!CanBook)
        {
            return [];
        }

        var actions = new List<CalendarAction>();
        if (column.Items.Any(i => i.Appointment is { Status: AppointmentStatus.Booked or AppointmentStatus.CheckedIn }))
        {
            actions.Add(new(T(TextKeys.Keys.Calendar.Sick.FindCover), null, () => OpenAbsence(column)));
        }

        if (CanReportSick && !column.IsSick)
        {
            actions.Add(new(T(TextKeys.Keys.Calendar.Sick.Report, new { title = column.Title }), null, () => _ = AskReportSickAsync(column), IsDanger: true));
        }

        return actions;
    }
}
