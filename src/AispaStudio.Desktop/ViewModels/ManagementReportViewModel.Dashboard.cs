using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Die Reiter der Maske (ADR 0107): der Überblick mit „Das fällt auf“ und die Einzelheiten in sechs Reitern.</summary>
public enum ReportArea
{
    Overview,
    Revenue,
    Utilization,
    Staff,
    Guests,
    Losses,
    Benchmark,
}

/// <summary>Ein Reiter mit seinem Titel.</summary>
public sealed record SectionTab(ReportArea Area, string Title);

/// <summary>Ein Reiter der Leiste mit dem Zustand „gewählt“; die Leiste bindet daran, <see cref="ManagementReportViewModel.SectionTabs"/> hält ihn aktuell.</summary>
public sealed partial class SectionTabItem(ReportArea area, string title) : ObservableObject
{
    public ReportArea Area { get; } = area;

    public string Title { get; } = title;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>Zeile der Tabellen „No-Shows und Stornos je Person“ und „je Behandlung“; <c>LostRevenue</c> ist „–“ ohne das Recht „Berichte mit Beträgen“.</summary>
public sealed record LossRow(string Name, string NoShows, string Cancellations, string CancelledByBusiness, string LostRevenue);

/// <summary>Ein Standort neben den anderen; <c>Revenue</c> (Umsatz ohne Gutscheinverkauf, netto) fehlt ohne das Recht „Berichte mit Beträgen“.</summary>
public sealed record LocationRow(string Name, string StaffUtilization, string Losses, string? Revenue, bool IsCurrent)
{
    public bool HasRevenue => Revenue is not null;
}

// ---------- Dashboard: Reiter, Auffälligkeiten, Leitkennzahlen, Balken, Standorte (ADR 0107) ----------
public sealed partial class ManagementReportViewModel
{
    private string VoucherNote => T(TextKeys.Keys.Management.Dash.VoucherNote);

    private const string ComparisonAlertStart = "Vergleich reicht vor den Beginn";

    private static readonly Dictionary<string, ReportArea> KpiAreas = BuildKpiAreas();

    private Dictionary<string, KpiRow> _tilesByKey = [];
    private Dictionary<string, ReportArea> _areaByLabel = [];

    private IReadOnlyList<SectionTab> Sections =>
    [
        new(ReportArea.Overview, T(TextKeys.Keys.Management.Dash.Section.Overview)),
        new(ReportArea.Revenue, T(TextKeys.Keys.Management.Dash.Section.Revenue)),
        new(ReportArea.Utilization, T(TextKeys.Keys.Management.Dash.Section.Utilization)),
        new(ReportArea.Staff, T(TextKeys.Keys.Management.Dash.Section.Staff)),
        new(ReportArea.Guests, T(TextKeys.Keys.Management.Dash.Section.Guests)),
        new(ReportArea.Losses, T(TextKeys.Keys.Management.Dash.Section.Losses)),
        new(ReportArea.Benchmark, T(TextKeys.Keys.Management.Dash.Section.Benchmark)),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverview), nameof(IsRevenueSection), nameof(IsUtilizationSection), nameof(IsStaffSection), nameof(IsGuestsSection), nameof(IsLossesSection),
        nameof(IsBenchmarkSection))]
    public partial ReportArea SelectedSection { get; set; } = ReportArea.Overview;

    private IReadOnlyList<SectionTabItem>? _sectionTabs;

    /// <summary>Die Reiter der Leiste; „Vergleich mit anderen Spas“ nur, wenn der Betrieb vergleichen darf.</summary>
    public IReadOnlyList<SectionTabItem> SectionTabs => _sectionTabs ??=
    [
        .. Sections.Where(s => s.Area != ReportArea.Benchmark || CanCompare).Select(s => new SectionTabItem(s.Area, s.Title) { IsSelected = s.Area == SelectedSection }),
    ];

    /// <summary>Die Reiter tragen ihren Text fest; beim Sprachwechsel entstehen sie neu, die Wahl kommt aus <see cref="SelectedSection"/>.</summary>
    protected override void RenewChoiceLists()
    {
        _sectionTabs = null;
        OnPropertyChanged(nameof(SectionTabs));
        RenewRangeChoices();
    }

    partial void OnSelectedSectionChanged(ReportArea value)
    {
        foreach (var tab in _sectionTabs ?? [])
        {
            tab.IsSelected = tab.Area == value;
        }
    }

    public bool IsOverview => SelectedSection == ReportArea.Overview;

    public bool IsRevenueSection => SelectedSection == ReportArea.Revenue;

    public bool IsUtilizationSection => SelectedSection == ReportArea.Utilization;

    public bool IsStaffSection => SelectedSection == ReportArea.Staff;

    public bool IsGuestsSection => SelectedSection == ReportArea.Guests;

    public bool IsLossesSection => SelectedSection == ReportArea.Losses;

    public bool IsBenchmarkSection => SelectedSection == ReportArea.Benchmark;

    [RelayCommand]
    private void ShowSection(ReportArea section) => SelectedSection = section;

    /// <summary>Die Links „Alle Personen im Reiter Personal“ und „Alle Behandlungen im Reiter Umsatz“ unter den Rangbalken (ohne Parameter).</summary>
    [RelayCommand]
    private void ShowStaff() => SelectedSection = ReportArea.Staff;

    [RelayCommand]
    private void ShowRevenue() => SelectedSection = ReportArea.Revenue;

    /// <summary>„Das fällt auf“; der Link nennt den Reiter, in dem die Einzelheiten stehen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInsights))]
    public partial IReadOnlyList<InsightRow> Insights { get; private set; } = [];

    public bool HasInsights => Insights.Count > 0;

    [RelayCommand]
    private void OpenInsight(InsightRow? insight)
    {
        if (insight is not null && AreaOf(insight.Section) is { } area)
        {
            SelectedSection = area;
        }
    }

    /// <summary>Die fünf Leitkennzahlen des Überblicks; eine Kennzahl, die der Bericht nicht enthält, fehlt (keine Lücke).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KpiRow> LeadTiles { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RankBar> EmployeeBars { get; private set; } = [];

    /// <summary>„Alle Personen im Reiter Personal“, wenn der Bericht mehr Personen hat, als Balken stehen; sonst null.</summary>
    [ObservableProperty]
    public partial string? EmployeeBarsMore { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RankBar> TreatmentBars { get; private set; } = [];

    /// <summary>„Alle Behandlungen im Reiter Umsatz“, wenn der Bericht mehr Behandlungen hat, als Balken stehen; sonst null.</summary>
    [ObservableProperty]
    public partial string? TreatmentBarsMore { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLossesByEmployee))]
    public partial IReadOnlyList<LossRow> LossesByEmployee { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLossesByTreatment))]
    public partial IReadOnlyList<LossRow> LossesByTreatment { get; private set; } = [];

    /// <summary>Gäste mit No-Show oder Storno: Name, Tag, Behandlung, „No-Show“ oder „Storno“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLostGuests), nameof(ShowNoLostGuests))]
    public partial IReadOnlyList<ReportRow> LostGuests { get; private set; } = [];

    /// <summary>Gäste ohne Folgetermin: Name, letzter Besuch, Behandlung.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGuestsWithoutFollowUp), nameof(ShowNoGuestsWithoutFollowUp))]
    public partial IReadOnlyList<ReportRow> GuestsWithoutFollowUp { get; private set; } = [];

    /// <summary>Ohne das Recht auf die Kundenliste liefert der Server keine Namen; statt der Leertexte steht dann, wer sie sieht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowNoLostGuests), nameof(ShowNoGuestsWithoutFollowUp))]
    public partial bool GuestNamesHidden { get; private set; }

    public bool ShowNoLostGuests => !GuestNamesHidden && !HasLostGuests;

    public bool ShowNoGuestsWithoutFollowUp => !GuestNamesHidden && !HasGuestsWithoutFollowUp;

    /// <summary>„Liste zeigt 50 von 73“, wenn die Liste gekürzt ist; sonst null (auch ohne das Recht auf die Namen).</summary>
    [ObservableProperty]
    public partial string? GuestsWithoutFollowUpInfo { get; private set; }

    /// <summary>Auslastung der Räume je Tag für heute und die folgenden 13 Tage.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoomLoadAhead))]
    public partial IReadOnlyList<TrendBar> RoomLoadAhead { get; private set; } = [];

    /// <summary>Die drei Anzahlen des Reiters „No-Shows und Stornos“ (ohne Veränderung, auch ohne das Recht auf Beträge).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KpiRow> LossCountTiles { get; private set; } = [];

    /// <summary>Summenzeilen unter „Umsatz nach Erlöskonto“ und „… nach Zahlungsart“; null ohne Zeilen.</summary>
    [ObservableProperty]
    public partial RevenueRow? RevenueByAccountTotal { get; private set; }

    [ObservableProperty]
    public partial RevenueRow? RevenueByPaymentTotal { get; private set; }

    /// <summary>„Liste zeigt 50 von 73“, wenn die Kachel mehr abwandernde Stammgäste zählt, als die Liste zeigt; sonst null.</summary>
    [ObservableProperty]
    public partial string? LapsingGuestsInfo { get; private set; }

    /// <summary>„Lohnkosten“ (Reiter Personal); null ohne das Recht darauf.</summary>
    [ObservableProperty]
    public partial FigureTable? LaborCostTable { get; private set; }

    /// <summary>„Umsatzsteuer je Satz“ (Reiter Umsatz); null ohne das Recht auf Beträge.</summary>
    [ObservableProperty]
    public partial FigureTable? TaxTable { get; private set; }

    /// <summary>„Kassendifferenz je Tag“ (Reiter Umsatz); null ohne das Recht auf Beträge.</summary>
    [ObservableProperty]
    public partial FigureTable? CashDifferenceTable { get; private set; }

    /// <summary>„Offene Gutscheine“ (Reiter Umsatz); null ohne das Recht auf Beträge.</summary>
    [ObservableProperty]
    public partial FigureTable? VoucherTable { get; private set; }

    /// <summary>„Stornos unter 24 Stunden“ (Reiter No-Shows und Stornos).</summary>
    [ObservableProperty]
    public partial FigureTable? LateCancellationTable { get; private set; }

    /// <summary>„Krankenstand“ (Reiter Personal); null ohne das Recht darauf.</summary>
    [ObservableProperty]
    public partial FigureTable? SickLeaveTable { get; private set; }

    public bool HasLossesByEmployee => LossesByEmployee.Count > 0;

    public bool HasLossesByTreatment => LossesByTreatment.Count > 0;

    public bool HasLostGuests => LostGuests.Count > 0;

    public bool HasGuestsWithoutFollowUp => GuestsWithoutFollowUp.Count > 0;

    /// <summary>Verlauf ohne Umsätze (ohne das Recht auf Beträge): der Überblick zeigt dann die Behandlungen je Tag.</summary>
    public bool HasTrendAppointmentsOnly => HasTrend && !HasTrendRevenue;

    /// <summary>Bezug und Werte unter dem Titel „Umsatz im Verlauf“: „netto, ohne Gutscheinverkauf · höchster Tag 1.240,00 € · Summe 14.900,00 €“; ohne Beträge die Behandlungen.</summary>
    public string TrendSummary
    {
        get
        {
            if (Trend.Count == 0)
            {
                return "";
            }

            var weekly = Trend.Any(p => p.Until > p.From);
            return HasTrendRevenue
                ? T(weekly ? TextKeys.Keys.Management.Dash.Trend.RevenueWeek : TextKeys.Keys.Management.Dash.Trend.RevenueDay,
                    new { max = Money.Format(Trend.Max(p => p.RevenueNet ?? 0), _currency), total = Money.Format(Trend.Sum(p => p.RevenueNet ?? 0), _currency) })
                : T(weekly ? TextKeys.Keys.Management.Dash.Trend.TreatmentsWeek : TextKeys.Keys.Management.Dash.Trend.TreatmentsDay,
                    new { max = Number(Trend.Max(p => p.Appointments)), total = Number(Trend.Sum(p => p.Appointments)) });
        }
    }

    /// <summary>Legende unter der Tabelle „nach Wochentag und Tageszeit“.</summary>
    [ObservableProperty]
    public partial string LoadLegend { get; private set; } = "";

    public bool HasRoomLoadAhead => RoomLoadAhead.Count > 0;

    /// <summary>„01.10. bis 19.10.2026“: der Vergleichszeitraum ausgeschrieben; null ohne Vergleich.</summary>
    [ObservableProperty]
    public partial string? CompareRangeText { get; private set; }

    /// <summary>Der Satz, dass der Vergleich vor den Beginn der Aufzeichnung reicht; sonst null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasComparisonIncomplete))]
    public partial string? ComparisonIncompleteText { get; private set; }

    public bool HasComparisonIncomplete => ComparisonIncompleteText is not null;

    /// <summary>Alle Standorte des Betriebs, vom Reiter „Berichte“ gesetzt; nur mit mehr als einem entstehen <see cref="LocationRows"/>.</summary>
    public IReadOnlyList<LocationDto> AllLocations { get; set; } = [];

    /// <summary>Eine Zeile je Standort, wenn der Betrieb mehrere hat; ein Standort, dessen Bericht nicht kam, fehlt. Offene Gutscheine stehen nicht hier (sie gelten für den ganzen Betrieb).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocationRows))]
    public partial IReadOnlyList<LocationRow> LocationRows { get; private set; } = [];

    public bool HasLocationRows => LocationRows.Count > 1;

    /// <summary>Die Kachelgruppen eines Reiters; jede Kennzahl steht in genau einem (<see cref="KpiGroups"/> hat weiter alle).</summary>
    public IReadOnlyList<KpiGroupRow> KpiGroupsOf(ReportArea area)
    {
        List<KpiGroupRow> groups =
        [
            .. KpiGroups.Select(g => new KpiGroupRow(g.Title, [.. g.Kpis.Where(k => _areaByLabel.GetValueOrDefault(k.Label, ReportArea.Revenue) == area).Select(AsShownTile)])).Where(g => g.Kpis.Count > 0),
        ];

        // Eine einzige Gruppe braucht keine Überschrift: der Reiter heißt schon so (die erste Überschrift ist der Reitertitel).
        return groups.Count == 1 ? [groups[0] with { ShowTitle = false }] : groups;
    }

    public IReadOnlyList<KpiGroupRow> RevenueKpiGroups => KpiGroupsOf(ReportArea.Revenue);

    public IReadOnlyList<KpiGroupRow> UtilizationKpiGroups => KpiGroupsOf(ReportArea.Utilization);

    public IReadOnlyList<KpiGroupRow> StaffKpiGroups => KpiGroupsOf(ReportArea.Staff);

    public IReadOnlyList<KpiGroupRow> GuestsKpiGroups => KpiGroupsOf(ReportArea.Guests);

    public IReadOnlyList<KpiGroupRow> LossesKpiGroups => KpiGroupsOf(ReportArea.Losses);

    private static Dictionary<string, ReportArea> BuildKpiAreas()
    {
        var areas = new Dictionary<string, ReportArea>();
        foreach (var key in new[]
        {
            "revenue", "revenueNet", "averageTicket", "serviceRevenueNet", "serviceAverageTicket", "contributionMargin", "contributionMarginRate", "serviceRevenuePerShiftHour",
            "serviceRevenuePerTreatmentHour", "productShare", "productRevenuePerAppointment", "revenuePerGuest", "vouchersSold", "vouchersRedeemed", "voucherLiabilities",
        })
        {
            areas[key] = ReportArea.Revenue;
        }

        foreach (var key in new[] { "appointments", "staffUtilization", "roomUtilization", "openRequests" })
        {
            areas[key] = ReportArea.Utilization;
        }

        foreach (var key in new[] { "customers", "newCustomers", "returningRate", "rebookingRate", "lapsingRegulars" })
        {
            areas[key] = ReportArea.Guests;
        }

        foreach (var key in new[] { "noShowRate", "cancellationRate", "lostRevenueNoShow", "lostRevenueCancellation" })
        {
            areas[key] = ReportArea.Losses;
        }

        return areas;
    }

    private static ReportArea? AreaOf(string section) => section switch
    {
        ReportSections.Revenue => ReportArea.Revenue,
        ReportSections.Utilization => ReportArea.Utilization,
        ReportSections.Staff => ReportArea.Staff,
        ReportSections.Guests => ReportArea.Guests,
        ReportSections.Losses => ReportArea.Losses,
        _ => null,
    };

    private string TitleOf(ReportArea area) => Sections.First(s => s.Area == area).Title;

    private void ShowSectionOf(string label)
    {
        if (_areaByLabel.TryGetValue(label, out var area))
        {
            SelectedSection = area;
        }
    }

    private void ClearDashboard()
    {
        _tilesByKey = [];
        _areaByLabel = [];
        Insights = [];
        LeadTiles = [];
        EmployeeBars = [];
        EmployeeBarsMore = null;
        TreatmentBars = [];
        TreatmentBarsMore = null;
        LossesByEmployee = [];
        LossesByTreatment = [];
        LossCountTiles = [];
        LossBasisNote = null;
        EmployeesTotal = null;
        LoadLegend = "";
        OnPropertyChanged(nameof(TrendSummary));
        RevenueByAccountTotal = null;
        RevenueByPaymentTotal = null;
        LapsingGuestsInfo = null;
        GuestNamesHidden = false;
        LostGuests = [];
        GuestsWithoutFollowUp = [];
        GuestsWithoutFollowUpInfo = null;
        RoomLoadAhead = [];
        CompareRangeText = null;
        ComparisonIncompleteText = null;
        LocationRows = [];
        CashDifferenceTable = null;
        TaxTable = null;
        LaborCostTable = null;
        VoucherTable = null;
        _openVouchers = null;
        OnPropertyChanged(nameof(HasVoucherToggle));
        LateCancellationTable = null;
        SickLeaveTable = null;
        NotifyKpiGroups();
    }

    private void NotifyKpiGroups()
    {
        OnPropertyChanged(nameof(RevenueKpiGroups));
        OnPropertyChanged(nameof(UtilizationKpiGroups));
        OnPropertyChanged(nameof(StaffKpiGroups));
        OnPropertyChanged(nameof(GuestsKpiGroups));
        OnPropertyChanged(nameof(LossesKpiGroups));
    }

    private void ApplyDashboard(ManagementReportDto report)
    {
        _tilesByKey = [];
        _areaByLabel = [];
        for (var i = 0; i < report.Kpis.Count; i++)
        {
            _tilesByKey[report.Kpis[i].Key] = Kpis[i];
            _areaByLabel[report.Kpis[i].Label] = KpiAreas.GetValueOrDefault(report.Kpis[i].Key, ReportArea.Revenue);
        }

        NotifyKpiGroups();
        OnPropertyChanged(nameof(HasTrendAppointmentsOnly));
        OnPropertyChanged(nameof(TrendSummary));
        LoadLegend = report.WeakLoadBelow is { } weakBelow ? T(TextKeys.Keys.Management.Dash.LoadLegendWeak, new { percent = Number(weakBelow) }) : T(TextKeys.Keys.Management.Report.LoadLegend);
        var insights = report.Insights ?? [];
        Insights = [.. insights.Where(i => AreaOf(i.Section) is not null).Select(i => new InsightRow(i.Key, i.Text, i.Section, TitleOf(AreaOf(i.Section)!.Value)))];
        LeadTiles = LeadTilesOf(report);
        ApplyBars(report, insights);
        ApplyLists(report);
        CompareRangeText = report.CompareFrom is { } from && report.CompareUntil is { } until ? CompareRange(from, until) : null;
        ComparisonIncompleteText = report.ComparisonIncomplete
            ? report.Alerts.FirstOrDefault(a => a.StartsWith(ComparisonAlertStart, StringComparison.Ordinal)) ?? T(TextKeys.Keys.Management.Report.ComparisonIncompleteText)
            : null;
    }

    /// <summary>„01.10. bis 19.10.2026“; über einen Jahreswechsel hinweg mit beiden Jahren.</summary>
    private string CompareRange(DateOnly from, DateOnly until) => T(TextKeys.Keys.Management.Dash.CompareRange,
        new { from = DisplayFormats.Current.RangeStart(from, until), until = DisplayFormats.Current.Date(until) });

    private List<KpiRow> LeadTilesOf(ManagementReportDto report)
    {
        string[] keys = report.AmountsHidden
            ? ["staffUtilization", "roomUtilization", "losses", "openRequests", "lapsingRegulars"]
            : ["serviceRevenueNet", "staffUtilization", "losses", "serviceRevenuePerShiftHour", "voucherLiabilities"];
        List<KpiRow> tiles = [];
        foreach (var key in keys)
        {
            var tile = key switch
            {
                "losses" => LossesTile(report),
                "serviceRevenueNet" => OneLineTitle(WithNote(Tile(key), GrossNetNote(report, Translator, _currency))),
                "openRequests" => WithNote(Tile(key), OpenRequestNote(report.OldestOpenRequestDays, Translator)),
                "voucherLiabilities" => VoucherTile(Tile(key)),
                _ => Tile(key),
            };
            if (tile is not null)
            {
                tiles.Add(NonBreaking(tile));
            }
        }

        return tiles;
    }

    /// <summary>Offene Gutscheine gelten für den ganzen Betrieb und stehen „heute“: keine Veränderung, kein Vergleichswert, immer dieser Hinweis (ADR 0107).</summary>
    private KpiRow? VoucherTile(KpiRow? tile) =>
        tile is null
            ? null
            : tile.Value == NoValue
                ? tile with { Previous = null, Change = null, State = StatTileState.None, Spoken = $"{tile.Label}: {tile.Note}" }
                : new KpiRow(tile.Label, tile.Value, null, Note: VoucherNote, Spoken: $"{tile.Label}: {tile.Value}, {VoucherNote}");

    /// <summary>Geschütztes Leerzeichen vor „€“ und „%“, damit das Zeichen nie allein in der nächsten Zeile steht.</summary>
    private static KpiRow NonBreaking(KpiRow tile)
    {
        static string? Fix(string? text) => text?.Replace(" €", " €", StringComparison.Ordinal).Replace(" %", " %", StringComparison.Ordinal);
        return tile with { Value = Fix(tile.Value)!, Previous = Fix(tile.Previous), Note = Fix(tile.Note) };
    }

    private KpiRow AsShownTile(KpiRow tile) => tile.Label == _tilesByKey.GetValueOrDefault("voucherLiabilities")?.Label ? VoucherTile(tile)! : tile;

    /// <summary>Titel einzeilig halten: „… (netto)“ wandert in die Vergleichszeile („netto · Vormonat …“).</summary>
    private static KpiRow? OneLineTitle(KpiRow? tile) =>
        tile is not null && tile.Label.EndsWith(" (netto)", StringComparison.Ordinal)
            ? tile with { Label = tile.Label[..^" (netto)".Length], Previous = tile.Previous is { } previous ? $"netto · {previous}" : "netto" }
            : tile;

    private KpiRow? Tile(string key) => _tilesByKey.GetValueOrDefault(key);

    private static KpiRow? WithNote(KpiRow? tile, string? extra)
    {
        if (tile is null || extra is null)
        {
            return tile;
        }

        var note = tile.Note is { } existing ? $"{existing}{Environment.NewLine}{extra}" : extra;
        return tile with { Note = note, Spoken = tile.Spoken is { } spoken ? $"{spoken}, {extra}" : null };
    }

    private static string? GrossNetNote(ManagementReportDto report, ITranslator translator, string? currency)
    {
        var gross = report.Kpis.FirstOrDefault(k => k.Key == "revenue");
        var net = report.Kpis.FirstOrDefault(k => k.Key == "revenueNet");
        return gross is null || net is null ? null : $"{translator.Translate(TextKeys.Keys.Management.Dash.GrossTotal, new { value = KpiValue(gross.Value, gross.Unit, currency) })}{Environment.NewLine}{translator.Translate(TextKeys.Keys.Management.Dash.NetTotal, new { value = KpiValue(net.Value, net.Unit, currency) })}";
    }

    private static string? OpenRequestNote(int? days, ITranslator translator) => days switch
    {
        null => null,
        0 => translator.Translate(TextKeys.Keys.Management.Dash.OldestToday),
        var n => translator.Translate(TextKeys.Keys.Management.Dash.OldestDays, new { count = n }),
    };

    /// <summary>Leitkachel „No-Shows und Stornos“: die Quote mit ihrer Veränderung, darunter die Anzahlen, Absagen des Betriebs getrennt von den Stornos der Gäste.</summary>
    private KpiRow? LossesTile(ManagementReportDto report)
    {
        if (Tile("noShowRate") is not { } rate)
        {
            return null;
        }

        var guest = GuestCancellations(report);
        var basis = BookedAppointments(report) is { } booked ? T(TextKeys.Keys.Management.Dash.NoShowsOfBooked, new { noShows = report.NoShows, booked = Number(booked) }) : T(TextKeys.Keys.Management.Dash.NoShows, new { count = report.NoShows });
        // Umbruch nur an „·“: innerhalb eines Teils stehen geschützte Leerzeichen
        var note = string.Join(" · ", new[] { basis, T(TextKeys.Keys.Management.Dash.Cancellations, new { count = guest }).Replace(' ', ' '), T(TextKeys.Keys.Management.Dash.Refusals, new { count = report.CancelledByBusiness }).Replace(' ', ' ') });
        var spoken = string.Join(", ", T(TextKeys.Keys.Management.Dash.NoShows, new { count = report.NoShows }), T(TextKeys.Keys.Management.Dash.CancellationsByGuests, new { count = guest }),
            T(TextKeys.Keys.Management.Dash.RefusalsByBusiness, new { count = report.CancelledByBusiness }));
        return rate with
        {
            Label = T(TextKeys.Keys.Management.Report.Label),
            Previous = rate.Previous is { } previous ? T(TextKeys.Keys.Management.Dash.NoShowRate, new { value = previous }) : null,
            Note = note,
            Spoken = T(TextKeys.Keys.Management.Dash.LossesTileSpoken, new { rate = rate.Spoken ?? rate.Value, counts = spoken }),
        };
    }

    /// <summary>Gebuchte Termine im Zeitraum wie in der API: Behandlungen plus No-Shows plus Stornos (einschließlich Absagen des Betriebs); die Quoten beziehen sich darauf.</summary>
    private static int? BookedAppointments(ManagementReportDto report) =>
        report.Kpis.FirstOrDefault(k => k.Key == "appointments") is { } appointments ? (int)(appointments.Value ?? 0) + report.NoShows + report.Cancellations : null;

    /// <summary>Satz unter der Reiterüberschrift „No-Shows und Stornos“.</summary>
    [ObservableProperty]
    public partial string? LossBasisNote { get; private set; }

    /// <summary>Summenzeile der Tabelle „Dienst- und Behandlungsstunden“ (gewichtet); null ohne Personen.</summary>
    [ObservableProperty]
    public partial EmployeeKpiRow? EmployeesTotal { get; private set; }

    /// <summary>Die Stornos in <c>Cancellations</c> schließen die Absagen des Betriebs ein.</summary>
    private static int GuestCancellations(ManagementReportDto report) => Math.Max(0, report.Cancellations - report.CancelledByBusiness);

    private EmployeeKpiRow? EmployeesTotalOf(ManagementReportDto report)
    {
        if (report.Employees.Count == 0)
        {
            return null;
        }

        var shift = report.Employees.Sum(e => e.ShiftHours);
        var treatment = report.Employees.Sum(e => e.TreatmentHours);
        var utilization = shift > 0 ? Math.Round(treatment * 100 / shift, 1) : 0;
        var perHour = report.AmountsHidden || treatment <= 0 || report.Employees.Any(e => e.RevenuePerHour is null)
            ? "–"
            : Money.Format(Math.Round(report.Employees.Sum(e => e.RevenuePerHour!.Value * e.TreatmentHours) / treatment, 2), _currency);
        return new EmployeeKpiRow(T(TextKeys.Keys.Management.Figures.Total), Number(shift, 1), Number(treatment, 1), $"{Number(utilization, 1)} %", perHour);
    }

    private List<KpiRow> LossCountsOf(ManagementReportDto report)
    {
        KpiRow Count(string label, int value) => new(label, Number(value), null, Spoken: $"{label}: {value}");
        return [Count(T(TextKeys.Keys.Management.Dash.NoShowsLabel), report.NoShows), Count(T(TextKeys.Keys.Management.Dash.GuestCancellations), GuestCancellations(report)), Count(T(TextKeys.Keys.Management.Dash.BusinessCancellations), report.CancelledByBusiness)];
    }

    private void ApplyBars(ManagementReportDto report, IReadOnlyList<ReportInsight> insights)
    {
        var flagged = insights.Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        var people = report.Employees.OrderByDescending(e => e.Utilization).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        EmployeeBars = [.. people.Take(RankBars.MaxRows).Select(e =>
            new RankBar(e.Name, e.Utilization, $"{e.Utilization} %", flagged.Contains($"employeeUtilization:{e.EmployeeId}"), T(TextKeys.Keys.Management.Dash.EmployeeUtilization, new { name = e.Name, percent = e.Utilization })))];
        EmployeeBarsMore = people.Count > RankBars.MaxRows ? T(TextKeys.Keys.Management.Report.EmployeeBarsMore) : null;

        var treatments = report.AmountsHidden
            ? report.Treatments.OrderByDescending(t => t.Appointments).ToList()
            : [.. report.Treatments.OrderByDescending(t => t.NetRevenue ?? 0)];
        TreatmentBars = [.. treatments.Take(RankBars.MaxRows).Select(t =>
        {
            var text = report.AmountsHidden ? T(TextKeys.Keys.Management.Dash.Appointments, new { count = t.Appointments }) : Money.Format(t.NetRevenue ?? 0, _currency);
            var value = report.AmountsHidden ? t.Appointments : (double)(t.NetRevenue ?? 0);
            return new RankBar(t.Name, value, text, flagged.Contains($"treatmentMargin:{t.TreatmentId}"), $"{t.Name}: {text}");
        })];
        TreatmentBarsMore = treatments.Count > RankBars.MaxRows ? T(TextKeys.Keys.Management.Report.TreatmentBarsMore) : null;
    }

    private void ApplyLists(ManagementReportDto report)
    {
        LaborCostTable = LaborCostTableOf(report, Translator, _currency);
        TaxTable = TaxTableOf(report, Translator, _currency);
        CashDifferenceTable = CashDifferenceTableOf(report, Translator, _currency);
        _openVouchers = report.OpenVouchers;
        VoucherTable = VoucherTableOf(_openVouchers, VoucherShowAll, Translator, _currency);
        OnPropertyChanged(nameof(HasVoucherToggle));
        LateCancellationTable = LateCancellationTableOf(report, Translator);
        SickLeaveTable = SickLeaveTableOf(report, Translator);
        LossCountTiles = LossCountsOf(report);
        LossBasisNote = BookedAppointments(report) is { } booked ? T(TextKeys.Keys.Management.Dash.LossBasis, new { booked = Number(booked) }) : null;
        EmployeesTotal = EmployeesTotalOf(report);
        var lapsingCount = (int)(report.Kpis.FirstOrDefault(k => k.Key == "lapsingRegulars")?.Value ?? 0);
        LapsingGuestsInfo = lapsingCount > (report.LapsingGuests?.Count ?? 0) ? T(TextKeys.Keys.Management.Dash.ListShows, new { shown = report.LapsingGuests?.Count ?? 0, total = lapsingCount }) : null;
        RevenueByAccountTotal = report.RevenueByAccount.Count == 0 ? null : new RevenueRow(T(TextKeys.Keys.Management.Figures.Total), Money.Format(report.RevenueByAccount.Sum(r => r.Gross), _currency), T(TextKeys.Keys.Management.Figures.Net, new { amount = Money.Format(report.RevenueByAccount.Sum(r => r.Net), _currency) }));
        RevenueByPaymentTotal = report.RevenueByPayment.Count == 0 ? null : new RevenueRow(T(TextKeys.Keys.Management.Figures.Total), Money.Format(report.RevenueByPayment.Sum(r => r.Gross), _currency), "");
        LossesByEmployee = [.. (report.LossesByEmployee ?? []).Select(l => LossRowOf(l, _currency))];
        LossesByTreatment = [.. (report.LossesByTreatment ?? []).Select(l => LossRowOf(l, _currency))];
        GuestNamesHidden = report.GuestNamesHidden;
        LostGuests = [.. (report.LostGuests ?? []).Select(g => new ReportRow(g.Name, StockFormat.Date(g.Date), g.Treatment, g.NoShow ? T(TextKeys.Keys.Management.Dash.NoShow) : T(TextKeys.Keys.Management.Dash.Cancellation)))];
        var open = report.GuestsWithoutFollowUp ?? [];
        GuestsWithoutFollowUp = [.. open.Select(g => new ReportRow(g.Name, StockFormat.Date(g.LastVisit), g.Treatment))];
        GuestsWithoutFollowUpInfo = !GuestNamesHidden && report.GuestsWithoutFollowUpCount > open.Count ? T(TextKeys.Keys.Management.Dash.ListShows, new { shown = open.Count, total = report.GuestsWithoutFollowUpCount }) : null;
        RoomLoadAhead = [.. (report.RoomLoadAhead ?? []).Select(d =>
            new TrendBar($"{DisplayFormats.Names.DateTimeFormat.GetAbbreviatedDayName(d.Date.DayOfWeek)[..2]} {DisplayFormats.Current.PaddedDayMonth(d.Date)}", d.Utilization, $"{d.Utilization} %", d.Date))];
    }

    private static FigureTable? LaborCostTableOf(ManagementReportDto report, ITranslator translator, string? currency)
    {
        if (report.LaborCosts is not { } rows)
        {
            return null;
        }

        var withoutRate = rows.Count(r => r.Cost is null);
        var total = rows.Count == 0
            ? null
            : new ReportRow(withoutRate == 0 ? translator.Translate(TextKeys.Keys.Management.Figures.Total) : translator.Translate(TextKeys.Keys.Management.Figures.TotalWithoutRate, new { count = withoutRate }), Number(rows.Sum(r => r.Hours), 2), "",
                Money.Format(rows.Sum(r => r.Cost ?? 0), currency));
        return new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Labor.Title), translator.Translate(TextKeys.Keys.Management.Figures.Labor.Note),
            translator.Translate(TextKeys.Keys.Management.Figures.Labor.Empty), new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Labor.Person), translator.Translate(TextKeys.Keys.Management.Figures.Labor.Hours), translator.Translate(TextKeys.Keys.Management.Figures.Labor.HourlyRate), translator.Translate(TextKeys.Keys.Management.Figures.Labor.Title)),
            [.. rows.Select(r => new ReportRow(r.Name, Number(r.Hours, 2),
                r.HourlyCost is not { } rate ? translator.Translate(TextKeys.Keys.Management.Figures.Labor.NoRate) : r.DefaultRate ? translator.Translate(TextKeys.Keys.Management.Dash.DefaultRate, new { amount = Money.Format(rate, currency) }) : Money.Format(rate, currency),
                r.Cost is { } cost ? Money.Format(cost, currency) : "–"))],
            total);
    }

    private static FigureTable? TaxTableOf(ManagementReportDto report, ITranslator translator, string? currency)
    {
        if (report.TaxByRate is not { } taxes)
        {
            return null;
        }

        ReportRow Row(string name, decimal net, decimal tax, decimal gross) => new(name, Money.Format(net, currency), Money.Format(tax, currency), Money.Format(gross, currency));
        var note = translator.Translate(TextKeys.Keys.Management.Figures.Tax.Note);
        if (report.NotTaxable is { Count: > 0 } notTaxable)
        {
            var items = string.Join(", ", notTaxable.Select(n => $"{n.Label.Replace(" (nicht steuerbar)", "", StringComparison.Ordinal)} {Money.Format(n.Amount, currency)}"));
            note += $" {translator.Translate(TextKeys.Keys.Management.Figures.Tax.NotTaxable, new { items })}";
        }

        return new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Tax.Title), note, translator.Translate(TextKeys.Keys.Management.Figures.Tax.Empty),
            new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Tax.Rate), translator.Translate(TextKeys.Keys.Management.Figures.Tax.Net), translator.Translate(TextKeys.Keys.Management.Figures.Tax.Amount), translator.Translate(TextKeys.Keys.Management.Figures.Tax.Gross)),
            [.. taxes.Select(t => Row($"{t.Percent.ToString("0.##", DisplayFormats.Current.ThreadCulture)} %", t.Net, t.Tax, t.Gross))],
            taxes.Count == 0 ? null : Row(translator.Translate(TextKeys.Keys.Management.Figures.Total), taxes.Sum(t => t.Net), taxes.Sum(t => t.Tax), taxes.Sum(t => t.Gross)));
    }

    private static FigureTable? CashDifferenceTableOf(ManagementReportDto report, ITranslator translator, string? currency)
    {
        if (report.CashDifferences is not { } days)
        {
            return null;
        }

        ReportRow Row(string name, decimal surplus, decimal shortfall, decimal balance) => new(name, Money.Format(surplus, currency), Money.Format(shortfall, currency), Money.Format(balance, currency));
        return new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Cash.Title), translator.Translate(TextKeys.Keys.Management.Figures.Cash.Note), translator.Translate(TextKeys.Keys.Management.Figures.Cash.Empty),
            new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Cash.Day), translator.Translate(TextKeys.Keys.Management.Figures.Cash.Surplus), translator.Translate(TextKeys.Keys.Management.Figures.Cash.Shortfall), translator.Translate(TextKeys.Keys.Management.Figures.Cash.Balance)),
            [.. days.Select(d => Row($"{StockFormat.Date(d.Date)} · {translator.Translate(TextKeys.Keys.Management.Figures.Cash.Closings, new { count = d.Closings })}", d.Surplus, d.Shortfall, d.Balance))],
            days.Count == 0 ? null : Row(translator.Translate(TextKeys.Keys.Management.Figures.Total), days.Sum(d => d.Surplus), days.Sum(d => d.Shortfall), days.Sum(d => d.Balance)));
    }

    /// <summary>Die Tabelle „Offene Gutscheine“ zeigt zuerst <see cref="VoucherPreviewRows"/> Zeilen; mit „Alle zeigen“ stehen alle geladenen da (der Server liefert höchstens 100).</summary>
    private static FigureTable? VoucherTableOf(OpenVoucherList? open, bool showAll, ITranslator translator, string? currency)
    {
        if (open is null)
        {
            return null;
        }

        var rows = showAll ? open.Rows : [.. open.Rows.Take(VoucherPreviewRows)];
        var note = translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Note);
        if (open.Count > rows.Count)
        {
            note += $" {translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Shown, new { shown = Number(rows.Count), total = Number(open.Count) })}";
        }

        return new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Title), note, translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Empty),
            new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Voucher), translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Sold), translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.ValidUntil), translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.Balance)),
            [.. rows.Select(v => new ReportRow(
                v.UnitsLeft is { } units ? translator.Translate(TextKeys.Keys.Management.Dash.VoucherUnits, new { voucher = $"{v.MaskedCode} · {v.Kind}", units }) : $"{v.MaskedCode} · {v.Kind}",
                StockFormat.Date(v.SoldOn),
                v.ValidUntil is not { } until ? translator.Translate(TextKeys.Keys.Management.Dash.Unlimited) : v.Expired ? translator.Translate(TextKeys.Keys.Management.Dash.Expired, new { date = StockFormat.Date(until) }) : StockFormat.Date(until),
                Money.Format(v.Balance, v.Currency ?? currency)))],
            open.Count == 0
                ? null
                : open.Balance is { } balance
                    ? new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Vouchers.TotalOfAll, new { total = Number(open.Count) }), "", "", Money.Format(balance, currency))
                    : new ReportRow(translator.Translate(TextKeys.Keys.Common.NoSumDifferentCurrencies), "", "", ""));
    }

    private const int VoucherPreviewRows = 10;

    private OpenVoucherList? _openVouchers;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VoucherToggleText))]
    [NotifyPropertyChangedFor(nameof(VoucherToggleName))]
    public partial bool VoucherShowAll { get; private set; }

    /// <summary>Der Knopf unter der Tabelle steht erst, wenn mehr als zehn Zeilen geladen sind.</summary>
    public bool HasVoucherToggle => _openVouchers?.Rows.Count > VoucherPreviewRows;

    public string VoucherToggleText => T(VoucherShowAll ? TextKeys.Keys.Management.Figures.Vouchers.ShowLess : TextKeys.Keys.Management.Figures.Vouchers.ShowAll);

    public string VoucherToggleName => T(VoucherShowAll ? TextKeys.Keys.Management.Figures.Vouchers.ShowLessName : TextKeys.Keys.Management.Figures.Vouchers.ShowAllName);

    [RelayCommand]
    private void ToggleVoucherRows()
    {
        VoucherShowAll = !VoucherShowAll;
        VoucherTable = VoucherTableOf(_openVouchers, VoucherShowAll, Translator, _currency);
    }

    private static FigureTable? LateCancellationTableOf(ManagementReportDto report, ITranslator translator)
    {
        if (report.LateCancellations is not { } notice)
        {
            return null;
        }

        var total = notice.Late + notice.Earlier + notice.AfterStart + notice.Unknown;
        ReportRow Row(string name, int count) => new(name, Number(count), total == 0 ? "–" : $"{Number(Math.Round(count * 100m / total))} %");
        List<ReportRow> rows = total + notice.Automatic == 0
            ? []
            : [Row(translator.Translate(TextKeys.Keys.Management.Figures.Late.Under24), notice.Late), Row(translator.Translate(TextKeys.Keys.Management.Figures.Late.Earlier), notice.Earlier),
                Row(translator.Translate(TextKeys.Keys.Management.Figures.Late.AfterStart), notice.AfterStart)];
        if (notice.Unknown > 0)
        {
            rows.Add(Row(translator.Translate(TextKeys.Keys.Management.Figures.Late.Unknown), notice.Unknown));
        }

        if (notice.Automatic > 0)
        {
            rows.Add(new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Late.Automatic), Number(notice.Automatic), "–"));
        }

        return new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Late.Title), translator.Translate(TextKeys.Keys.Management.Figures.Late.Note),
            translator.Translate(TextKeys.Keys.Management.Figures.Late.Empty), new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Late.Cancellation), translator.Translate(TextKeys.Keys.Management.Figures.Late.Count), translator.Translate(TextKeys.Keys.Management.Figures.Late.Share)), rows,
            total == 0 ? null : Row(translator.Translate(TextKeys.Keys.Management.Figures.Late.Total), total));
    }

    private static FigureTable? SickLeaveTableOf(ManagementReportDto report, ITranslator translator) => report.SickLeave is not { } sick
        ? null
        : new FigureTable(translator.Translate(TextKeys.Keys.Management.Figures.Sick.Title), translator.Translate(TextKeys.Keys.Management.Figures.Sick.Note), "",
            new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Sick.Period), translator.Translate(TextKeys.Keys.Management.Figures.Sick.Days)),
            [new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Sick.Current), Number(sick.Days)), new ReportRow(translator.Translate(TextKeys.Keys.Management.Figures.Sick.Previous), Number(sick.PreviousDays))], null);

    private static LossRow LossRowOf(LossBreakdown loss, string? currency) =>
        new(loss.Name, Number(loss.NoShows), Number(loss.Cancellations), Number(loss.CancelledByBusiness), loss.LostRevenue is { } lost ? Money.Format(lost, currency) : "–");

    // ---------- Standorte ----------

    private async Task LoadLocationRowsAsync(LocationDto location, DateOnly from, DateOnly until, CompareChoice comparison, ManagementReportDto own, int version)
    {
        LocationRows = [];
        var locations = AllLocations;
        if (locations.Count <= 1)
        {
            return;
        }

        var reports = await Task.WhenAll(locations.Select(async other => (Location: other, Report: other.Id == location.Id ? own : await FetchOtherAsync(other, from, until, comparison))))
            .ConfigureAwait(true);
        if (version != Version)
        {
            return;
        }

        LocationRows = [.. reports.Where(r => r.Report is not null).Select(r => LocationRowOf(r.Location, r.Report!, r.Location.Id == location.Id))];
    }

    private async Task<ManagementReportDto?> FetchOtherAsync(LocationDto other, DateOnly from, DateOnly until, CompareChoice comparison) =>
        (await Api.GetAsync<ManagementReportDto>(ReportPath(other, from, until, comparison)).ConfigureAwait(true)).Value;

    private static LocationRow LocationRowOf(LocationDto location, ManagementReportDto report, bool isCurrent)
    {
        Kpi? Find(string key) => report.Kpis.FirstOrDefault(k => k.Key == key);
        var utilization = Find("staffUtilization") is { } load ? KpiValue(load.Value, load.Unit, location.Currency) : "–";
        var revenue = report.AmountsHidden || Find("serviceRevenueNet") is not { } net ? null : KpiValue(net.Value, net.Unit, location.Currency);
        return new LocationRow(location.Name, utilization, Number(report.NoShows + report.Cancellations), revenue, isCurrent);
    }
}
