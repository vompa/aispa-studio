using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Kachel einer Kennzahl. <c>Change</c> ist die Veränderung zum Vergleich mit Pfeil („↓ 24 %“, bei Quoten in Prozentpunkten), <c>State</c> ihre Richtung (Haken: besser, Warnzeichen:
/// schlechter, sonst keines), <c>Spoken</c> der Satz für Screenreader („24 % unter der Vorperiode“). Pfeil, Text und Zeichen sagen dasselbe wie die Farbe.
/// </summary>
public sealed record KpiRow(string Label, string Value, string? Previous, string? Change = null, StatTileState State = StatTileState.None, string? Spoken = null, string? Note = null)
{
    public bool HasPrevious => Previous is not null;

    /// <summary>Hinweiszeile der Kachel: Vergleichswert, darunter der Zusatz der API („ganzer Betrieb“ bei den Gutscheinen eines Betriebs mit mehreren Standorten); der Zusatz steht auch im Namen für Screenreader (T-129).</summary>
    public string? TileHint => Previous is not null && Note is not null ? $"{Previous}{Environment.NewLine}{Note}" : Previous ?? Note;

    /// <summary>Zeilen unter dem Wert: Veränderung und darunter der Vergleichswert („↓ 24 %“, „Vorjahr 25.371,00 €“).</summary>
    public string? Hint => Change is not null && Previous is not null ? $"{Change}{Environment.NewLine}{Previous}" : Change ?? Previous;
}

/// <summary>Wählbarer Vergleich (API-Parameter <c>compare</c>): Zeitraum davor, Vormonat bis zum selben Tag oder Vorjahr.</summary>
public sealed record CompareChoice(string Key, string Label)
{
    public static IReadOnlyList<CompareChoice> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new("previous", text.Translate(TextKeys.Keys.Management.Compare.Choice.Previous)),
            new("month", text.Translate(TextKeys.Keys.Management.Compare.Choice.Month)),
            new("year", text.Translate(TextKeys.Keys.Management.Compare.Choice.Year)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Die Sätze zu einer Vergleichsart: je Art ganze Sätze, weil Fall und Wortstellung von der Sprache abhängen.</summary>
internal sealed record ComparePhrases(string Value, string UnchangedSpoken, string RoseFromZero, string FellFromZero, string Above, string Below)
{
    public static ComparePhrases Of(CompareChoice comparison) => comparison.Key switch
    {
        "previous" => new(
            TextKeys.Keys.Management.CompareWith.Previous.Value,
            TextKeys.Keys.Management.CompareWith.Previous.UnchangedSpoken,
            TextKeys.Keys.Management.CompareWith.Previous.RoseFromZero,
            TextKeys.Keys.Management.CompareWith.Previous.FellFromZero,
            TextKeys.Keys.Management.CompareWith.Previous.Above,
            TextKeys.Keys.Management.CompareWith.Previous.Below),
        "month" => new(
            TextKeys.Keys.Management.CompareWith.Month.Value,
            TextKeys.Keys.Management.CompareWith.Month.UnchangedSpoken,
            TextKeys.Keys.Management.CompareWith.Month.RoseFromZero,
            TextKeys.Keys.Management.CompareWith.Month.FellFromZero,
            TextKeys.Keys.Management.CompareWith.Month.Above,
            TextKeys.Keys.Management.CompareWith.Month.Below),
        _ => new(
            TextKeys.Keys.Management.CompareWith.Year.Value,
            TextKeys.Keys.Management.CompareWith.Year.UnchangedSpoken,
            TextKeys.Keys.Management.CompareWith.Year.RoseFromZero,
            TextKeys.Keys.Management.CompareWith.Year.FellFromZero,
            TextKeys.Keys.Management.CompareWith.Year.Above,
            TextKeys.Keys.Management.CompareWith.Year.Below),
    };
}

/// <summary>Schnellwahl für den Zeitraum; <c>Range</c> rechnet Von und Bis aus dem heutigen Tag, beim eigenen Zeitraum fehlt es.</summary>
public sealed record QuickRange(string Label, Func<DateOnly, (DateOnly From, DateOnly Until)>? Range)
{
    /// <summary>Die Schnellwahlen; die letzte ist der eigene Zeitraum.</summary>
    public static IReadOnlyList<QuickRange> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(text.Translate(TextKeys.Keys.Management.QuickRange.ThisMonth), today => (new DateOnly(today.Year, today.Month, 1), today)),
            new(text.Translate(TextKeys.Keys.Management.QuickRange.LastMonth), today =>
            {
                var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
                return (first, first.AddMonths(1).AddDays(-1));
            }),
            new(text.Translate(TextKeys.Keys.Management.QuickRange.ThisQuarter), today => (new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1), today)),
            new(text.Translate(TextKeys.Keys.Management.QuickRange.ThisYear), today => (new DateOnly(today.Year, 1, 1), today)),
            new(text.Translate(TextKeys.Keys.Management.QuickRange.LastTwelveMonths), today => (today.AddYears(-1).AddDays(1), today)),
            new(text.Translate(TextKeys.Keys.Management.QuickRange.Custom), null),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Kacheln einer Gruppe mit ihrer Überschrift („Umsatz und Ertrag“, „Auslastung“, „Gäste“, „Ausfälle“), wie die API sie ordnet.</summary>
public sealed record KpiGroupRow(string Title, IReadOnlyList<KpiRow> Kpis, bool ShowTitle = true);

public sealed record RevenueRow(string Label, string Gross, string Net);

public sealed record EmployeeKpiRow(string Name, string ShiftHours, string TreatmentHours, string Utilization, string RevenuePerHour);

public sealed record TreatmentKpiRow(string Name, string Appointments, string Revenue, string Margin, bool IsLoss);

/// <summary>Wirkung einer Aktion: Positionen, Gäste (davon neu), Rabatt und Umsatz; „–“ ohne das Recht „Berichte mit Beträgen“.</summary>
public sealed record PromotionKpiRow(string Name, string Positions, string Guests, string NewGuests, string Discount, string Revenue);

/// <summary>Ein Feld der Tabelle Wochentag × Tageszeit: „33,3 % · schwach“ trägt die Kennzeichnung im Text, nicht nur in der Farbe; <c>Spoken</c> für Screenreader.</summary>
public sealed record LoadCell(string Text, bool IsWeak, string Spoken);

/// <summary>Zeile der Tabelle Wochentag × Tageszeit (Vormittag, Mittag, Nachmittag, Abend).</summary>
public sealed record WeekdayLoadRow(string Day, LoadCell Morning, LoadCell Midday, LoadCell Afternoon, LoadCell Evening);

/// <summary>Zeile einer einfachen Tabelle mit Name und bis zu drei Werten (Räume, Kanäle, Gäste, Vorschau); leere Spalten bleiben leer.</summary>
public sealed record ReportRow(string Name, string First, string Second = "", string Third = "");

/// <summary>Eine Tabelle mit Namensspalte und drei Zahlenspalten: Kopf, Zeilen, Summe, ein Satz zur Herkunft und der Text ohne Zeilen.</summary>
public sealed record FigureTable(string Title, string Note, string EmptyText, ReportRow Head, IReadOnlyList<ReportRow> Rows, ReportRow? Total)
{
    public bool HasRows => Rows.Count > 0;

    public bool HasTotal => Total is not null;
}

public sealed record BenchmarkPeriod(int Days, string Label)
{
    public override string ToString() => Label;
}

public sealed record BenchmarkRow(string Label, string Own, string Rating, string Range, string? Tip)
{
    public bool HasTip => Tip is not null;
}

/// <summary>Reiter „Management“ nach web/src/reports/ManagementView.tsx und BenchmarkView.tsx: Kennzahlen eines Zeitraums, auf Wunsch mit dem Vergleich zu anderen Spas.</summary>
public sealed partial class ManagementReportViewModel(IWorkstationApi api, TimeProvider time, ITranslator? translator = null) : ReportTabViewModel(api, time, translator, nameof(TrendSummary), nameof(BenchmarkTitle), nameof(BenchmarkSummary))
{
    /// <summary>So oft fragt der Reiter nach dem KI-Kommentar, solange er aussteht (wie im Tagesstart).</summary>
    private const int AiAttempts = 15;

    /// <summary>Die Pflichtberichte für die Karten Gutscheine und Arbeitszeit im Überblick (ohne Recht darauf null); sie laden selbst und folgen dem Datum der Pflichtberichte, nicht dem Zeitraum hier.</summary>
    public ComplianceReportViewModel? Compliance { get; init; }

    /// <summary>Kommentar der KI aus genau diesen Zahlen (ab sieben Tagen, nur mit KI); die Zahlen selbst kommen nie von der KI.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAiSummary))]
    public partial string? AiSummary { get; private set; }

    [ObservableProperty]
    public partial string? AiNotice { get; private set; }

    [ObservableProperty]
    public partial bool IsAiPending { get; private set; }

    public bool HasAiSummary => AiSummary is not null;

    // ---------- Grenzwerte von „Das fällt auf“ (T-147) ----------

    /// <summary>Mit dem Recht, den Standort zu verwalten, steht bei „Das fällt auf“ der Knopf „Grenzwerte“; die API prüft das Recht selbst.</summary>
    public bool CanEditThresholds { get; init; }

    private InsightThresholdsViewModel? _thresholds;

    /// <summary>Die Seitenleiste „Grenzwerte“; sie und „Mit KI auswerten“ sind nie zugleich offen.</summary>
    public InsightThresholdsViewModel Thresholds => _thresholds ??= CreateThresholds();

    private InsightThresholdsViewModel CreateThresholds()
    {
        var thresholds = new InsightThresholdsViewModel(Api, translator: Translator) { Saved = ReloadAsync, ShowToast = text => ShowToast?.Invoke(text) };
        thresholds.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(InsightThresholdsViewModel.IsOpen) && thresholds.IsOpen)
            {
                Analysis.IsOpen = false;
            }
        };
        Analysis.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ManagementAnalysisViewModel.IsOpen) && Analysis.IsOpen)
            {
                thresholds.IsOpen = false;
            }
        };
        return thresholds;
    }

    // ---------- „Mit KI auswerten“ (T-096 E2) ----------

    private ManagementAnalysisViewModel? _analysis;

    /// <summary>Die Seitenleiste „Mit KI auswerten“; ihre übernommene Auswertung geht an PDF, Word und Excel, ein Kennzahl-Chip markiert die Kachel dazu.</summary>
    public ManagementAnalysisViewModel Analysis => _analysis ??= new ManagementAnalysisViewModel(Api, Time, Translator)
    {
        AdoptedChanged = OnAnalysisAdoptedChanged,
        FindTile = TileLabel,
        MarkTile = MarkKpi,
    };

    /// <summary>
    /// Die Kachel, die ein Kennzahl-Chip der KI-Auswertung markiert hat (T-104); die Ansicht hebt sie hervor und rollt zu ihr. Ein neuer Bericht nimmt die Markierung weg.
    /// </summary>
    [ObservableProperty]
    public partial string? MarkedKpi { get; private set; }

    /// <summary>Markiert die Kachel und meldet es auch, wenn sie schon markiert war, damit die Ansicht wieder zu ihr rollt.</summary>
    public void MarkKpi(string label)
    {
        MarkedKpi = label;
        ShowSectionOf(label);
        OnPropertyChanged(nameof(MarkedKpi));
    }

    /// <summary>
    /// Die Beschriftung der Kachel, die die KI mit <paramref name="kpi"/> meint: gleicher Name ohne Groß- und Kleinschreibung, sonst null (dann ist der Chip nur Text).
    /// Die KI bekommt die Kennzahlen mit ihrem Namen (Fakten der Auswertung) und nennt sie so.
    /// </summary>
    private string? TileLabel(string kpi) => Kpis.FirstOrDefault(k => string.Equals(k.Label, kpi.Trim(), StringComparison.OrdinalIgnoreCase))?.Label;

    /// <summary>Ohne Claude-Schlüssel im Server ist „Mit KI auswerten“ gesperrt (Hinweis am Knopf in der Ansicht).</summary>
    [ObservableProperty]
    public partial bool AiAnalysisAvailable { get; private set; }

    private void OnAnalysisAdoptedChanged() => RebuildDocument();

    private void RebuildDocument()
    {
        if (Location is { } location && From is { } from && Until is { } until)
        {
            UpdateDocument(location, from, until, Comparison);
        }
    }

    private IReadOnlyList<CompareChoice>? _compareChoices;
    private IReadOnlyList<QuickRange>? _quickRanges;

    public IReadOnlyList<CompareChoice> CompareChoices => CachedChoices(ref _compareChoices, CompareChoice.For);

    public IReadOnlyList<QuickRange> QuickRanges => CachedChoices(ref _quickRanges, QuickRange.For);

    /// <summary>Steht in der Schnellwahl, wenn Von und Bis zu keiner anderen Wahl passen; die Schnellwahl zeigt so immer einen Wert.</summary>
    public QuickRange CustomRange => QuickRanges[^1];

    /// <summary>Womit der Zeitraum verglichen wird; wirkt auf alle Kacheln. Die Maske beginnt mit dem Vormonat im selben Abschnitt (ADR 0107) und sendet <c>compare</c> immer.</summary>
    public CompareChoice? SelectedComparison
    {
        get => _selectedComparison;
        set
        {
            if (SetChoice(ref _selectedComparison, value))
            {
                ReloadAfterRangeChange();
            }
        }
    }

    private CompareChoice? _selectedComparison = CompareChoice.For(translator)[1];

    private CompareChoice DefaultComparison => CompareChoices[1];

    private CompareChoice Comparison => SelectedComparison ?? DefaultComparison;

    /// <summary>Schnellwahl für Von und Bis; sie bleibt stehen, solange die Daten ihrem Zeitraum entsprechen.</summary>
    public QuickRange? SelectedQuickRange
    {
        get => _selectedQuickRange;
        set
        {
            if (SetChoice(ref _selectedQuickRange, value))
            {
                ApplyQuickRange();
            }
        }
    }

    private QuickRange? _selectedQuickRange;
    private bool _applyingQuickRange;

    /// <summary>
    /// Beim Sprachwechsel entstehen Vergleich und Schnellwahl neu; der Vergleich folgt seinem Schlüssel, die Schnellwahl ihrer Stelle. Beide werden am Setter
    /// vorbei gesetzt: Die Wahl ändert sich nicht, es wird nichts neu geladen und kein Zeitraum neu gerechnet.
    /// </summary>
    private void RenewRangeChoices()
    {
        var comparison = Comparison.Key;
        var quickRange = _selectedQuickRange is { } selected ? PositionOf(_quickRanges, selected) : (int?)null;
        _compareChoices = null;
        _quickRanges = null;
        OnPropertyChanged(nameof(CompareChoices));
        OnPropertyChanged(nameof(QuickRanges));
        _selectedComparison = CompareChoices.First(c => c.Key == comparison);
        OnPropertyChanged(nameof(SelectedComparison));
        if (quickRange is { } position)
        {
            _selectedQuickRange = QuickRanges[position];
            OnPropertyChanged(nameof(SelectedQuickRange));
        }
    }

    /// <summary>Reicht „Bis“ bis heute oder darüber, fehlt dem heutigen Tag noch der Rest: Umsatz und Termine können noch wachsen.</summary>
    public bool IsTodayOpen => Until is { } until && until >= Today();

    /// <summary>„Vergleich: Vormonat · 01.10.2026 bis 26.10.2026“, damit klar ist, womit die Kacheln rechnen.</summary>
    [ObservableProperty]
    public partial string? CompareInfo { get; private set; }

    /// <summary>Öffnet den Ordner der gespeicherten Datei („Ordner öffnen“ neben „Gespeichert: …“); Tests setzen einen eigenen.</summary>
    public IFolderOpener FolderOpener { get; set; } = new ExplorerFolderOpener();

    // ---------- Wochen- und Monatsbericht per Mail ----------

    /// <summary>Den Haken gibt es nur für Rollen, die den Bericht per Mail bekommen (Inhaber, Manager, Standortleitung).</summary>
    [ObservableProperty]
    public partial bool CanMailReports { get; private set; }

    /// <summary>Wochen- und Monatsbericht per Mail; ändern speichert sofort für die angemeldete Person.</summary>
    [ObservableProperty]
    public partial bool MailReports { get; set; }

    private bool _settingMail;

    /// <summary>Das Kästchen im Menü „Ausgabe“ (T-104) schaltet über diesen Befehl um; so wirkt ein Klick genau einmal, auch wenn das Menü selbst den Haken setzt.</summary>
    [RelayCommand]
    private void ToggleMailReports() => MailReports = !MailReports;

    private async Task LoadMailSubscriptionAsync()
    {
        var result = await Api.GetAsync<ReportMailSubscription>("api/reports/mail-subscription").ConfigureAwait(true);
        _settingMail = true;
        CanMailReports = result.Value?.Available == true;
        MailReports = result.Value?.Enabled == true;
        _settingMail = false;
    }

    partial void OnMailReportsChanged(bool value)
    {
        if (!_settingMail)
        {
            _ = SaveMailSubscriptionAsync(value);
        }
    }

    private async Task SaveMailSubscriptionAsync(bool enabled)
    {
        var result = await Api.PutAsync<ReportMailSubscription>("api/reports/mail-subscription", new ReportMailSubscriptionInput(enabled)).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Management.Report.LoadError);
            _settingMail = true;
            MailReports = !enabled;
            _settingMail = false;
            return;
        }

        _settingMail = true;
        MailReports = saved.Enabled;
        _settingMail = false;
    }

    private bool _rangeIsSet;
    private int _benchmarkVersion;

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTodayOpen))]
    public partial DateOnly? Until { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> Alerts { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<KpiRow> Kpis { get; private set; } = [];

    /// <summary>Die Kacheln nach Gruppen mit Überschrift; Kennzahlen ohne Gruppe (ältere API) stehen unter „Kennzahlen“.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KpiGroupRow> KpiGroups { get; private set; } = [];

    /// <summary>Verlauf je Tag (über 62 Tage je Woche) als drei Reihen; der Umsatz fehlt ohne das Recht „Berichte mit Beträgen“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTrend), nameof(HasTrendRevenue))]
    public partial IReadOnlyList<TrendPoint> Trend { get; private set; } = [];

    public bool HasTrend => Trend.Count > 0;

    public bool HasTrendRevenue => Trend.Any(p => p.RevenueNet is not null);

    /// <summary>Währung des Standorts, zu dem die angezeigten Zahlen gehören; die API nennt Beträge in jedem Land mit der Einheit „€“.</summary>
    private string? _currency;

    /// <summary>Einheit an der Skala des Umsatzverlaufs.</summary>
    public string CurrencyUnit => _currency is null or Money.Euro ? "€" : _currency;

    public IReadOnlyList<TrendBar> TrendRevenue => [.. Trend.Select(p => new TrendBar(TrendLabel(p), (double)(p.RevenueNet ?? 0), Money.Format(p.RevenueNet ?? 0, _currency), p.From))];

    public IReadOnlyList<TrendBar> TrendAppointments => [.. Trend.Select(p => new TrendBar(TrendLabel(p), p.Appointments, Number(p.Appointments), p.From))];

    public IReadOnlyList<TrendBar> TrendUtilization => [.. Trend.Select(p => new TrendBar(TrendLabel(p), (double)p.StaffUtilization, $"{Number(p.StaffUtilization, 1)} %", p.From))];

    /// <summary>„Mo 02.11.“ für einen Tag, „02.11.–08.11.“ für eine Woche.</summary>
    private static string TrendLabel(TrendPoint point) => point.From == point.Until
        ? $"{DisplayFormats.Names.DateTimeFormat.GetAbbreviatedDayName(point.From.DayOfWeek)[..2]} {DisplayFormats.Current.PaddedDayMonth(point.From)}"
        : $"{DisplayFormats.Current.PaddedDayMonth(point.From)}–{DisplayFormats.Current.PaddedDayMonth(point.Until)}";

    partial void OnTrendChanged(IReadOnlyList<TrendPoint> value)
    {
        OnPropertyChanged(nameof(TrendRevenue));
        OnPropertyChanged(nameof(TrendAppointments));
        OnPropertyChanged(nameof(TrendUtilization));
    }

    [ObservableProperty]
    public partial IReadOnlyList<RevenueRow> RevenueByAccount { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<RevenueRow> RevenueByPayment { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<EmployeeKpiRow> Employees { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<TreatmentKpiRow> Treatments { get; private set; } = [];

    /// <summary>Aktionen an der Kassa im Zeitraum (ADR 0071); leer, wenn keine kassiert wurde.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PromotionKpiRow> Promotions { get; private set; } = [];

    /// <summary>Auslastung Personal je Wochentag und Tageszeit; schwache Felder (unter der Schwelle der API) tragen „schwach“ im Text.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WeekdayLoadRow> LoadByWeekday { get; private set; } = [];

    /// <summary>„Schwach: unter 50 % ausgelastet, Lücken für Aktionen.“</summary>
    [ObservableProperty]
    public partial string? WeakLoadInfo { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ReportRow> Rooms { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ReportRow> Channels { get; private set; } = [];

    /// <summary>Beste Gäste und abwandernde Stammgäste; leer ohne das Recht, Kunden zu sehen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ReportRow> TopGuests { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ReportRow> LapsingGuests { get; private set; } = [];

    /// <summary>Gebuchter Stand der nächsten vier Wochen; <c>ForecastInfo</c> nennt den Stand („Stand heute, 26.11.2026“).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ReportRow> Forecast { get; private set; } = [];

    [ObservableProperty]
    public partial string? ForecastInfo { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowAmounts))]
    public partial bool AmountsHidden { get; private set; }

    public bool ShowAmounts => !AmountsHidden;

    [ObservableProperty]
    public partial bool Compare { get; set; }

    /// <summary>Das Kästchen „Mit anderen Spas vergleichen“; ohne das Modul Vergleich (z. B. im Einzelplatz, ADR 0041) fehlt es, der Server antwortete dort mit 404.</summary>
    public bool CanCompare { get; init; } = true;

    public IReadOnlyList<BenchmarkPeriod> BenchmarkPeriods { get; } = [
        new(30, (translator ?? Translations.German).Translate(TextKeys.Keys.Management.Benchmark.Days, new { count = 30 })),
        new(90, (translator ?? Translations.German).Translate(TextKeys.Keys.Management.Benchmark.Days, new { count = 90 })),
        new(365, (translator ?? Translations.German).Translate(TextKeys.Keys.Management.Benchmark.Months, new { count = 12 })),
    ];

    [ObservableProperty]
    public partial BenchmarkPeriod? SelectedPeriod { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBenchmark), nameof(BenchmarkTitle), nameof(BenchmarkSummary), nameof(BenchmarkIsSample))]
    public partial BenchmarkReport? Benchmark { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<BenchmarkRow> BenchmarkRows { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBenchmarkError))]
    public partial string? BenchmarkError { get; private set; }

    public bool HasBenchmark => Compare && Benchmark is not null;

    public bool HasBenchmarkError => BenchmarkError is not null;

    public bool BenchmarkIsSample => Benchmark?.IsSampleData == true;

    public string BenchmarkTitle => Benchmark is { } report
        ? T(TextKeys.Keys.Management.Compare.BenchmarkTitle, new { group = report.PeerGroup, spas = report.PeerCount, from = StockFormat.Date(report.From), until = StockFormat.Date(report.Until) })
        : "";

    public string BenchmarkSummary
    {
        get
        {
            var metrics = Benchmark?.Metrics ?? [];
            var top = metrics.Count(m => m.Rating == BenchmarkRating.Top);
            var levers = metrics.Count(m => m.Rating is BenchmarkRating.BelowMedian or BenchmarkRating.Bottom);
            return T(TextKeys.Keys.Management.Compare.BenchmarkSummary, new { count = top, levers });
        }
    }

    public IReadOnlyList<string> BenchmarkNotes => Benchmark?.Notes ?? [];

    /// <summary>Zeitraum eines Sprungs („Im Bericht öffnen“); ohne Angabe bleibt der Standard Monatserster bis heute.</summary>
    public void SetRange(DateOnly? from, DateOnly? until)
    {
        _rangeIsSet = true;
        var today = Today();
        (From, Until) = (from ?? new DateOnly(today.Year, today.Month, 1), until ?? today);
        MatchQuickRange();
    }

    protected override async Task ReloadAsync()
    {
        if (!_rangeIsSet)
        {
            SetRange(null, null);
        }

        if (Location is not { } location || From is not { } from || Until is not { } until)
        {
            return;
        }

        Thresholds.SetLocation(location);
        var version = NextVersion();
        LoadError = null;
        var comparison = Comparison;
        var path = ReportPath(location, from, until, comparison);
        var result = await Api.GetAsync<ManagementReportDto>(path).ConfigureAwait(true);
        if (version != Version)
        {
            return;
        }

        if (result.Value is not { } report)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Management.Report.LoadError2);
            Alerts = [];
            AiSummary = null;
            AiAnalysisAvailable = false;
            IsAiPending = false;
            Kpis = [];
            KpiGroups = [];
            Trend = [];
            RevenueByAccount = [];
            RevenueByPayment = [];
            Employees = [];
            Treatments = [];
            Promotions = [];
            LoadByWeekday = [];
            WeakLoadInfo = null;
            Rooms = [];
            Channels = [];
            TopGuests = [];
            LapsingGuests = [];
            Forecast = [];
            ForecastInfo = null;
            CompareInfo = null;
            ClearDashboard();
            Document = null;
            return;
        }

        _currency = location.Currency;
        OnPropertyChanged(nameof(CurrencyUnit));
        Apply(report, comparison);
        Analysis.SetScope(new AnalysisScope(location.Id, from, until, comparison.Key));
        UpdateDocument(location, from, until, comparison);
        IsLoaded = true;
        await LoadLocationRowsAsync(location, from, until, comparison, report, version).ConfigureAwait(true);
        await LoadBenchmarkAsync().ConfigureAwait(true);
        await LoadMailSubscriptionAsync().ConfigureAwait(true);

        // Den KI-Kommentar schreibt der Server im Hintergrund; solange er aussteht, fragt der Reiter nach.
        for (var attempt = 1; report.AiSummaryPending && attempt <= AiAttempts; attempt++)
        {
            await Task.Delay(PollInterval, Time).ConfigureAwait(true);
            if (version != Version)
            {
                return;
            }

            var again = await Api.GetAsync<ManagementReportDto>(path).ConfigureAwait(true);
            if (version != Version || again.Value is not { } next)
            {
                return;
            }

            report = next;
            Apply(report, comparison);
            UpdateDocument(location, from, until, comparison);
        }
    }

    partial void OnFromChanged(DateOnly? value) => RangeEdited();

    partial void OnUntilChanged(DateOnly? value) => RangeEdited();

    private void ApplyQuickRange()
    {
        if (_applyingQuickRange || SelectedQuickRange?.Range is not { } range)
        {
            return;
        }

        _applyingQuickRange = true;
        _rangeIsSet = true;
        (From, Until) = range(Today());
        _applyingQuickRange = false;
        ReloadAfterRangeChange();
    }

    private void RangeEdited()
    {
        if (_applyingQuickRange)
        {
            return;
        }

        MatchQuickRange();
        ReloadAfterRangeChange();
    }

    /// <summary>Stellt die Schnellwahl auf die Wahl, deren Zeitraum Von und Bis entspricht; passt keine (oder fehlt ein Datum), auf „Eigener Zeitraum“.</summary>
    private void MatchQuickRange()
    {
        var range = (From ?? default, Until ?? default);
        var match = SelectedQuickRange?.Range?.Invoke(Today()) == range
            ? SelectedQuickRange
            : QuickRanges.FirstOrDefault(q => q.Range?.Invoke(Today()) == range) ?? CustomRange;
        _applyingQuickRange = true;
        SelectedQuickRange = match;
        _applyingQuickRange = false;
    }

    private static string ReportPath(LocationDto location, DateOnly from, DateOnly until, CompareChoice comparison) =>
        $"api/reports/locations/{location.Id}/management?from={Iso(from)}&until={Iso(until)}&compare={comparison.Key}";

    partial void OnCompareChanged(bool value)
    {
        OnPropertyChanged(nameof(HasBenchmark));
        if (Document is not null)
        {
            RebuildDocument();
        }

        _ = LoadBenchmarkAsync();
    }

    partial void OnSelectedPeriodChanged(BenchmarkPeriod? value)
    {
        if (!_settingDefaultPeriod)
        {
            _ = LoadBenchmarkAsync();
        }
    }

    partial void OnBenchmarkChanged(BenchmarkReport? value) => OnPropertyChanged(nameof(BenchmarkNotes));

    private void ReloadAfterRangeChange()
    {
        if (IsLoaded && From is not null && Until is not null)
        {
            _ = ReloadAsync();
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(Time.GetLocalNow().DateTime);

    private void Apply(ManagementReportDto report, CompareChoice comparison)
    {
        CompareInfo = report.CompareFrom is { } compareFrom && report.CompareUntil is { } compareUntil
            ? T(TextKeys.Keys.Management.Compare.Info, new { comparison = comparison.Label, from = DisplayFormats.Current.Date(compareFrom), until = DisplayFormats.Current.Date(compareUntil) })
            : null;
        AmountsHidden = report.AmountsHidden;
        Alerts = report.Alerts;
        AiSummary = report.AiSummary;
        AiNotice = report.AiNotice;
        IsAiPending = report.AiSummaryPending;
        AiAnalysisAvailable = report.AiAnalysisAvailable;
        MarkedKpi = null;
        Kpis = [.. report.Kpis.Select(k => KpiTile(k, comparison, Translator, _currency))];
        KpiGroups = [.. report.Kpis.Select((k, i) => (Kpi: k, Tile: Kpis[i])).GroupBy(k => k.Kpi.Group ?? T(TextKeys.Keys.Management.Report.Figures))
            .Select(g => new KpiGroupRow(g.Key, [.. g.Select(k => k.Tile)]))];
        Trend = report.Trend ?? [];
        RevenueByAccount = [.. report.RevenueByAccount.Select(r => new RevenueRow(r.CostCenter is { } center ? $"{r.Label} ({center})" : r.Label, Money.Format(r.Gross, _currency), T(TextKeys.Keys.Management.Figures.Net, new { amount = Money.Format(r.Net, _currency) })))];
        RevenueByPayment = [.. report.RevenueByPayment.Select(r => new RevenueRow(r.Label, Money.Format(r.Gross, _currency), ""))];
        Employees = [.. report.Employees.Select(e => new EmployeeKpiRow(
            e.Name, Number(e.ShiftHours, 1), Number(e.TreatmentHours, 1), $"{e.Utilization} %", e.RevenuePerHour is { } revenue ? Money.Format(revenue, _currency) : "–"))];
        Treatments = [.. report.Treatments.Select(t => new TreatmentKpiRow(
            t.Name, Number(t.Appointments), t.NetRevenue is { } net ? Money.Format(net, _currency) : "–", t.MarginPerAppointment is { } margin ? Money.Format(margin, _currency) : "–", t.MarginPerAppointment < 0))];
        Promotions = [.. (report.Promotions ?? []).Select(p => new PromotionKpiRow(p.Name, Number(p.Positions), Number(p.Guests), Number(p.NewGuests),
            p.Discount is { } discount ? Money.Format(discount, _currency) : "–", p.Revenue is { } revenue ? Money.Format(revenue, _currency) : "–"))];
        var weakBelow = report.WeakLoadBelow;
        LoadByWeekday = [.. (report.LoadByWeekday ?? []).Select(d =>
        {
            var day = DisplayFormats.Names.DateTimeFormat.GetDayName(d.Day);
            return new WeekdayLoadRow(day, Cell(day, T(TextKeys.Keys.Management.DayPart.Morning), d.Morning, weakBelow, Translator), Cell(day, T(TextKeys.Keys.Management.DayPart.Midday), d.Midday, weakBelow, Translator),
                Cell(day, T(TextKeys.Keys.Management.DayPart.Afternoon), d.Afternoon, weakBelow, Translator), Cell(day, T(TextKeys.Keys.Management.DayPart.Evening), d.Evening, weakBelow, Translator));
        })];
        WeakLoadInfo = weakBelow is { } below ? T(TextKeys.Keys.Management.Compare.WeakLoad, new { percent = Number(below) }) : null;
        Rooms = [.. (report.Rooms ?? []).Select(r => new ReportRow(r.Name, $"{r.Utilization} %", Number(r.Appointments)))];
        Channels = [.. (report.Channels ?? []).Select(c => new ReportRow(c.Label, Number(c.Appointments)))];
        TopGuests = [.. (report.TopGuests ?? []).Select(g => new ReportRow(g.Name, Number(g.Visits), g.Spent is { } spent ? Money.Format(spent, _currency) : "–"))];
        LapsingGuests = [.. (report.LapsingGuests ?? []).Select(g => new ReportRow(g.Name, StockFormat.Date(g.LastVisit), Number(g.Visits)))];
        Forecast = [.. (report.Forecast ?? []).Select(w => new ReportRow($"{DisplayFormats.Current.PaddedDayMonth(w.From)}–{DisplayFormats.Current.PaddedDayMonth(w.Until)}", Number(w.Appointments),
            w.BookedRevenue is { } revenue ? Money.Format(revenue, _currency) : "–", $"{Number(w.StaffUtilization, 1)} %"))];
        ForecastInfo = report.ForecastAsOf is { } asOf ? T(TextKeys.Keys.Management.Compare.Forecast, new { date = StockFormat.Date(asOf) }) : null;
        ApplyDashboard(report);
    }

    /// <summary>„33,3 %“, unter der Schwelle „33,3 % · schwach“, ohne Dienst „–“; der Screenreader hört Tag, Tageszeit und Wert.</summary>
    private static LoadCell Cell(string day, string daypart, decimal? value, decimal? weakBelow, ITranslator translator)
    {
        if (value is not { } load)
        {
            return new LoadCell("–", false, translator.Translate(TextKeys.Keys.Management.Compare.NoShift, new { day, daypart }));
        }

        var weak = load < weakBelow;
        var text = $"{Number(load, 1)} %{(weak ? " · schwach" : "")}";
        return new LoadCell(text, weak, $"{day} {daypart}: {text.Replace(" · ", ", ", StringComparison.Ordinal)}");
    }

    /// <summary>
    /// Kachel mit Veränderung zum Vergleich: Quoten (Einheit %) in Prozentpunkten, alles andere in Prozent des Vergleichswerts; ein Vergleichswert 0 hat keine Prozent.
    /// Der Haken (besser) oder das Warnzeichen (schlechter) kommt nur bei Kennzahlen, deren Richtung die API kennt (<c>HigherIsBetter</c>); gleiche Werte bleiben ohne Zeichen.
    /// </summary>
    private static KpiRow KpiTile(Kpi kpi, CompareChoice comparison, ITranslator translator, string? currency)
    {
        var tile = KpiTileWithoutNote(kpi, comparison, translator, currency);
        // Ohne Wert steht der Grund in der Sprache der App, nicht die Anmerkung des Servers: fehlender Einkaufspreis oder zwei Währungen.
        var text = kpi.Value is not null ? kpi.Note
            : translator.Translate(kpi.Note == StockPriceHints.NoPrice ? TextKeys.Keys.Stock.NoPrice : TextKeys.Keys.Common.NoSumDifferentCurrencies);
        return text is not { } note ? tile : tile with { Note = note, Spoken = tile.Spoken is { } spoken ? $"{spoken}, {note}" : null };
    }

    private static KpiRow KpiTileWithoutNote(Kpi kpi, CompareChoice comparison, ITranslator translator, string? currency)
    {
        var value = KpiValue(kpi.Value, kpi.Unit, currency);
        if (kpi.Value is not { } amountNow || kpi.Previous is not { } previous)
        {
            return new KpiRow(kpi.Label, value, null);
        }

        var phrases = ComparePhrases.Of(comparison);
        var shown = translator.Translate(phrases.Value, new { value = KpiValue(previous, kpi.Unit, currency) });
        var delta = amountNow - previous;
        var points = kpi.Unit == "%";
        var size = points ? Math.Abs(delta) : previous == 0 ? 0 : Math.Abs(delta / previous * 100);
        var digits = size < 10 ? 1 : 0;
        var same = delta == 0 || ((previous != 0 || points) && Math.Round(size, digits) == 0);
        if (same)
        {
            return new KpiRow(kpi.Label, value, shown, translator.Translate(TextKeys.Keys.Management.Compare.Unchanged), StatTileState.None, translator.Translate(phrases.UnchangedSpoken));
        }

        var up = delta > 0;
        var arrow = up ? "↑" : "↓";
        var state = kpi.HigherIsBetter is { } higherIsBetter ? up == higherIsBetter ? StatTileState.Ok : StatTileState.Warn : StatTileState.None;
        if (!points && previous == 0)
        {
            return new KpiRow(kpi.Label, value, shown, translator.Translate(TextKeys.Keys.Management.Compare.FromZero, new { arrow }), state, translator.Translate(up ? phrases.RoseFromZero : phrases.FellFromZero));
        }

        var amount = points ? translator.Translate(TextKeys.Keys.Management.Compare.Points, new { value = Number(size, 1) }) : $"{Number(size, digits)} %";
        return new KpiRow(kpi.Label, value, shown, $"{arrow} {amount}", state, translator.Translate(up ? phrases.Above : phrases.Below, new { amount }));
    }

    /// <summary>Kachel ohne Zahl: Beträge verschiedener Währungen haben keine Summe.</summary>
    private const string NoValue = "–";

    private static string KpiValue(decimal? amount, string unit, string? currency) => amount is not { } value ? NoValue : unit switch
    {
        "€" => Money.Format(value, currency),
        "%" => $"{Number(value, 1)} %",
        "" => Number(value),
        _ => $"{Number(value)} {unit}",
    };

    private bool _settingDefaultPeriod;

    private async Task LoadBenchmarkAsync()
    {
        var version = ++_benchmarkVersion;
        BenchmarkError = null;
        if (!Compare || Location is not { } location)
        {
            return;
        }

        // Vorgabe wie im Web: 30 Tage. Das Setzen der Vorgabe löst keinen zweiten Abruf aus.
        if (SelectedPeriod is null)
        {
            _settingDefaultPeriod = true;
            SelectedPeriod = BenchmarkPeriods[0];
            _settingDefaultPeriod = false;
        }

        var result = await Api.GetAsync<BenchmarkReport>($"api/reports/locations/{location.Id}/benchmark?days={SelectedPeriod.Days}").ConfigureAwait(true);
        if (version != _benchmarkVersion)
        {
            return;
        }

        Benchmark = result.Value;
        BenchmarkError = result.Value is null ? result.Error ?? T(TextKeys.Keys.Management.Report.BenchmarkError) : null;
        BenchmarkRows = [.. (result.Value?.Metrics ?? []).Select(m => new BenchmarkRow(
            m.Label,
            m.Own is { } own ? BenchmarkValue(own, m.Unit, result.Value!.Currency) : "–",
            RatingText(m.Rating, Translator),
            T(m.HigherIsBetter ? TextKeys.Keys.Management.Compare.Middle : TextKeys.Keys.Management.Compare.MiddleLowerIsBetter, new
            {
                median = BenchmarkValue(m.Median, m.Unit, result.Value!.Currency),
                low = BenchmarkValue(Math.Min(m.P25, m.P75), m.Unit, result.Value!.Currency),
                high = BenchmarkValue(Math.Max(m.P25, m.P75), m.Unit, result.Value!.Currency),
            }),
            m.Tip))];
    }

    private static string BenchmarkValue(decimal value, string unit, string currency) => unit switch
    {
        "€" or "money" => Money.Format(value, currency),
        "%" => $"{Number(value, 1)} %",
        "" => Number(value, 1),
        _ => $"{Number(value, 1)} {unit}",
    };

    private static string RatingText(BenchmarkRating? rating, ITranslator translator) => translator.Translate(rating switch
    {
        BenchmarkRating.Top => TextKeys.Keys.Management.Compare.Rating.Top,
        BenchmarkRating.AboveMedian => TextKeys.Keys.Management.Compare.Rating.AboveMedian,
        BenchmarkRating.BelowMedian => TextKeys.Keys.Management.Compare.Rating.BelowMedian,
        BenchmarkRating.Bottom => TextKeys.Keys.Management.Compare.Rating.Bottom,
        _ => TextKeys.Keys.Management.Compare.Rating.NoData,
    });
}
