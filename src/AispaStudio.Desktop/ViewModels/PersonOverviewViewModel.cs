using System.Globalization;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Kennzahl-Kachel der Übersicht; ein Klick springt in den Abschnitt, zu dem die Zahl gehört.</summary>
public sealed record OverviewTile(string Label, string Value, string? Hint, StatTileState State, IRelayCommand Command);

/// <summary>
/// Bereich „Übersicht“ der Personenkarte (ADR 0098, masken.md R15): Kennzahl-Kacheln aus <c>GET api/employees/{id}/overview</c>. Der Server rechnet und gibt jeden Teil nur mit dem
/// passenden Recht frei; ein Teil ohne Recht bekommt keine Kachel. Geladen wird beim ersten Zeigen und nach Änderungen an Dienstplan, Zeiten und Urlaubskonto.
/// </summary>
/// <param name="context">Zugang zur API und Zeitzone des Teams.</param>
/// <param name="employeeId">Die Person.</param>
/// <param name="jump">Sprung beim Klick auf eine Kachel: eine Abschnitts-Id der Karte oder <see cref="RequestsTarget"/>.</param>
public sealed partial class PersonOverviewViewModel(TeamContext context, Guid employeeId, Action<string> jump) : LocalizedViewModel(context.Translator)
{
    /// <summary>Sprungziel der Kachel „Offene Anträge“: die Ansicht „Anträge“ des Teams.</summary>
    public const string RequestsTarget = TeamViewModel.RequestsMode;

    /// <summary>So weit sucht der Server den nächsten Dienst voraus.</summary>
    private const int ShiftLookaheadDays = 31;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-AT");

    private bool _loaded;
    private int _version;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading))]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    /// <summary>Der Server gibt die Kennzahlen dieser Person nicht frei (403, z. B. anderer Standort; die Personenliste ist betriebsweit, die Kennzahlen gelten je Standort): kein Fehler, nur ein Hinweis.</summary>
    [ObservableProperty]
    public partial bool ShowsNoAccess { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading))]
    public partial IReadOnlyList<OverviewTile> Tiles { get; private set; } = [];

    /// <summary>„Wird geladen …“ nur, solange noch keine Kachel steht.</summary>
    public bool ShowsLoading => IsLoading && Tiles.Count == 0;

    public Task EnsureLoadedAsync() => _loaded ? Task.CompletedTask : LoadAsync();

    /// <summary>Nach einer Änderung auf der Karte: neu laden, wenn die Übersicht schon einmal geladen war.</summary>
    public Task RefreshAsync() => _loaded ? LoadAsync() : Task.CompletedTask;

    /// <summary>Eine andere Ansicht hat etwas geändert; beim nächsten Zeigen lädt die Übersicht neu.</summary>
    public void MarkStale() => _loaded = false;

    /// <summary>Lädt die Kennzahlen (beim ersten Zeigen, nach Änderungen und über „Erneut laden“).</summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        _loaded = true;
        var version = ++_version;
        IsLoading = true;
        LoadError = null;
        ShowsNoAccess = false;
        var result = await context.Api.GetAsync<EmployeeOverviewDto>($"api/employees/{employeeId}/overview").ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        IsLoading = false;
        if (result.Value is not { } overview)
        {
            Tiles = [];
            if (result.Status == HttpStatusCode.Forbidden)
            {
                ShowsNoAccess = true;
                return;
            }

            LoadError = result.Error ?? T(TextKeys.Keys.Person.Overview.LoadError);
            return;
        }

        Tiles = [.. TilesOf(overview)];
    }

    private IEnumerable<OverviewTile> TilesOf(EmployeeOverviewDto overview)
    {
        // Dienst, Stunden und Urlaub kommen mit demselben Recht; die Stunden zeigen, ob „kein Dienst“ heißt, dass keiner geplant ist.
        if (overview.WeekPlannedHours is not null)
        {
            yield return overview.NextShift is { } shift
                ? Tile(T(TextKeys.Keys.Person.Overview.TileLabel), $"{DayText(shift.Date)}, {Time(shift.Start)}–{Time(shift.End)}", shift.LocationName, StatTileState.None, PersonCardViewModel.RosterTab)
                : Tile(T(TextKeys.Keys.Person.Overview.TileLabel2), T(TextKeys.Keys.Person.Overview.NoShift), T(TextKeys.Keys.Person.Overview.TileHint, new { shiftLookaheadDays = ShiftLookaheadDays }), StatTileState.None, PersonCardViewModel.RosterTab);
            yield return Tile(T(TextKeys.Keys.Person.Overview.TileLabel3), T(TextKeys.Keys.Person.Overview.Planned, new { hours = Hours(overview.WeekPlannedHours.Value) }), T(TextKeys.Keys.Person.Overview.Recorded, new { hours = Hours(overview.WeekActualHours ?? 0) }), StatTileState.None,
                PersonCardViewModel.TimesTab);
        }

        if (overview.Leave is { } leave)
        {
            var planned = T(TextKeys.Keys.Person.Overview.LeavePlanned, new { days = LeaveAccountViewModel.Days(leave.Planned, context.Translator) });
            var leaveLabel = T(TextKeys.Keys.Person.Overview.LeaveLabel, new { year = leave.Year });
            yield return leave.Remaining is { } rest
                ? Tile(leaveLabel, LeaveAccountViewModel.Days(rest, context.Translator), planned, rest < 0 ? StatTileState.Warn : StatTileState.None, PersonCardViewModel.RosterTab)
                : Tile(leaveLabel, T(TextKeys.Keys.Person.Overview.NoEntitlement), planned, StatTileState.None, PersonCardViewModel.RosterTab);
        }

        if (overview.OpenAbsenceRequests is { } requests)
        {
            yield return Tile(T(TextKeys.Keys.Person.Overview.TileLabel4), requests.ToString(German), null, requests > 0 ? StatTileState.Warn : StatTileState.None, RequestsTarget);
        }

        if (overview.DueCertificates is { } due)
        {
            var expired = overview.ExpiredCertificates ?? 0;
            yield return due == 0
                ? Tile(T(TextKeys.Keys.Person.Overview.Certificates), T(TextKeys.Keys.Person.Overview.AllValid), null, StatTileState.Ok, PersonCardViewModel.DutiesTab)
                : Tile(T(TextKeys.Keys.Person.Overview.Certificates), T(TextKeys.Keys.Person.Overview.Due, new { count = due }), expired > 0 ? T(TextKeys.Keys.Person.Overview.TileHint2, new { expired }) : null, StatTileState.Warn, PersonCardViewModel.DutiesTab);
        }
    }

    private OverviewTile Tile(string label, string value, string? hint, StatTileState state, string target) =>
        new(label, value, hint, state, new RelayCommand(() => jump(target)));

    private string DayText(DateOnly date) => date == context.Today ? T(TextKeys.Keys.Person.Overview.Today) : DayLayout.ShortDay(date);

    private static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string Hours(decimal hours) => TimeDayEditorViewModel.Hours((double)hours);
}
