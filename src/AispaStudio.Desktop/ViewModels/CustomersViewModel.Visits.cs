using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Termin in „Alle Termine“ der Kundenkarte.</summary>
/// <param name="Date">Leer ab dem zweiten Termin desselben Tages.</param>
/// <param name="HasLine">Linie über dem ersten Termin eines Tages, nicht am Anfang der Gruppe.</param>
/// <param name="Status">Nur bei Abweichung: storniert, nicht erschienen, eingecheckt.</param>
/// <param name="Name">Der ganze Termin in einem Satz für Vorleseprogramme, immer mit vollem Datum.</param>
public sealed record CustomerVisit(
    string Date, bool HasLine, string Time, string Treatment, string? Person, string? Status, bool IsProblem, string Price, string Name);

/// <summary>Gruppe in „Alle Termine“: „Geplant“ oder ein Jahr; die erste Gruppe nach „Geplant“ nennt dazu die Stammperson.</summary>
public sealed record CustomerVisitGroup(string Title, string? Note, IReadOnlyList<CustomerVisit> Visits);

// ---------- „Alle Termine“ der Kundenkarte (Auftraggeber, 23.12.2026): Geplantes zuerst, dann je Jahr; ein Tag steht zusammen ----------
public partial class CustomersViewModel
{
    /// <summary>So viele Termine nach „Geplant“ stehen gleich da, die übrigen hinter „Ältere Termine zeigen“.</summary>
    private const int RecentVisitLimit = 10;

    /// <summary>Alle geladenen Termine des Gastes (höchstens die letzten 100), wie sie der Server liefert.</summary>
    public ObservableCollection<AppointmentDto> Visits { get; } = [];

    public ObservableCollection<CustomerVisitGroup> VisitGroups { get; } = [];

    /// <summary>Zahl der geladenen Termine, die erst „Ältere Termine zeigen“ einblendet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisitsCutHint))]
    public partial int OlderVisitCount { get; private set; }

    private bool _showOlderVisits;

    [RelayCommand]
    private void ShowOlderVisits()
    {
        _showOlderVisits = true;
        ShowVisitGroups();
    }

    private void ShowVisitGroups()
    {
        VisitGroups.Clear();
        var now = time.GetUtcNow();
        var zone = time.LocalTimeZone;
        var thisYear = LocalDate(now, zone).Year;

        var planned = Visits.Where(a => IsUpcoming(a, now)).OrderBy(a => a.Start).ToList();
        if (planned.Count > 0)
        {
            VisitGroups.Add(new CustomerVisitGroup(T(TextKeys.Keys.Customers.View.PlannedVisits), null, Rows(planned, zone, date => date.Year != thisYear)));
        }

        // Neueste Tage zuerst, innerhalb eines Tages in der Reihenfolge des Ablaufs (Spa-Tag).
        var others = Visits.Where(a => !IsUpcoming(a, now)).OrderByDescending(a => LocalDate(a.Start, zone)).ThenBy(a => a.Start).ToList();
        var shown = _showOlderVisits ? others.Count : Math.Min(RecentVisitLimit, others.Count);
        while (shown > 0 && shown < others.Count && LocalDate(others[shown].Start, zone) == LocalDate(others[shown - 1].Start, zone))
        {
            shown++;
        }

        OlderVisitCount = others.Count - shown;
        var note = MainPersonText;
        foreach (var year in others.Take(shown).GroupBy(a => LocalDate(a.Start, zone).Year))
        {
            VisitGroups.Add(new CustomerVisitGroup(year.Key.ToString(CultureInfo.InvariantCulture), note, Rows([.. year], zone, _ => false)));
            note = null;
        }
    }

    private List<CustomerVisit> Rows(List<AppointmentDto> visits, TimeZoneInfo zone, Func<DateOnly, bool> withYear)
    {
        var rows = new List<CustomerVisit>();
        DateOnly? previous = null;
        foreach (var a in visits)
        {
            var date = LocalDate(a.Start, zone);
            var isNewDay = date != previous;
            var timeText = DayLayout.TimeText(a.Start, a.End, zone);
            var status = PastStatus(a);
            var price = Money.Format(a.Price, _currencies?.GetValueOrDefault(a.LocationId));
            rows.Add(new CustomerVisit(
                isNewDay ? $"{date.ToString("ddd", DisplayFormats.Names)} {(withYear(date) ? DisplayFormats.Current.Date(date) : DisplayFormats.Current.DayMonth(date))}" : "",
                isNewDay && previous is not null,
                timeText,
                TreatmentText(a),
                EmployeeName(a.EmployeeId),
                status,
                a.Status is AppointmentStatus.NoShow or AppointmentStatus.Cancelled,
                price,
                string.Join(" · ", new[] { $"{date.ToString("ddd", DisplayFormats.Names)} {DisplayFormats.Current.Date(date)}", timeText, VisitText(a), status, price }.Where(part => !string.IsNullOrEmpty(part)))));
            previous = date;
        }

        return rows;
    }
}
