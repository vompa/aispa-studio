using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Die vier Arten im Dialog „Dienstplan exportieren“ (Brief 5.27a, ADR 0123).</summary>
public enum RosterExportKind
{
    /// <summary>Aushang der Woche (Standortleitung).</summary>
    Notice,

    /// <summary>Persönlicher Dienstplan: die Leitung für alle oder eine Person, sonst „Mein Dienstplan“.</summary>
    Personal,

    /// <summary>Dienste am Tag: wer an einem Tag von wann bis wann da ist.</summary>
    DutyDay,

    /// <summary>Dienstplan oder Abwesenheiten als Excel oder CSV (Inhaberin, Geschäftsführung).</summary>
    Table,
}

/// <summary>Ein Eintrag der Optionsliste „Art“: Symbol, Name und ein Satz.</summary>
public sealed partial class RosterExportKindChoice(RosterExportKind kind, string title, string description, string icon) : ObservableObject
{
    public RosterExportKind Kind { get; } = kind;

    public string Title { get; } = title;

    public string Description { get; } = description;

    public string Icon { get; } = icon;

    public string AutomationName => $"{Title}, {Description}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>Was der Dialog über die Woche wissen muss: Standort, Woche, die erlaubten Arten, die Personen und ob die Leitung öffnet (alle Personen, Senden).</summary>
/// <param name="Week">Die geladene Woche; aus ihr entstehen die Personen, die Tage und die Zahl der Entwürfe.</param>
/// <param name="OwnEmployeeId">Die Person der Anmeldung; ohne sie gibt es „Mein Dienstplan“ nicht.</param>
/// <param name="IsLeadership">Standortleitung: persönliche Pläne aller Personen und Senden.</param>
/// <param name="OnlyEmployeeId">Auf der Personenkarte: Die Tabelle enthält nur diese Person, wie die Vorschau.</param>
public sealed record RosterExportSetup(
    Guid LocationId,
    string LocationName,
    DateOnly WeekStart,
    RosterWeek? Week,
    IReadOnlyList<RosterExportKind> Kinds,
    Guid? OwnEmployeeId,
    string? OwnName,
    bool IsLeadership,
    DateOnly Today,
    Guid? OnlyEmployeeId = null);

/// <summary>Die Dienste, mit denen der Dialog arbeitet; Tests geben eigene.</summary>
public sealed record RosterExportServices(IAispaApi Api, IPdfPageRenderer Renderer, IDocumentPrinter Printer, IFileSaver? Files, TimeProvider Time, Action<string> Toast);

/// <summary>Ein Tag in der Auswahl „Tag“ bei „Dienste am Tag“.</summary>
public sealed record RosterExportDay(DateOnly Date, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Dialog „Dienstplan exportieren“ (Brief 5.27a, ADR 0123): links die Art und ihre Einstellungen, rechts die echte Vorschau, unten die Aktionen. PDFs kommen vom Server und werden als Bild
/// gezeigt; Drucken und Speichern nehmen dieselben Bytes wie die Vorschau. Die Vorschau der Tabelle kommt fertig vom Server (ohne Eintrag im Protokoll, anders als der Export).
/// Vor dem Senden fragt der Dialog im selben Dialog nach; ein Doppelklick sendet einmal. Nach einer Aktion bleibt er offen, die Bestätigung ist der Toast.
/// </summary>
public sealed partial class RosterExportDialogViewModel : ConfirmDialogViewModel, IDisposable
{
    /// <summary>Breite der gezeichneten Seite in Pixeln.</summary>
    private const int PreviewWidth = 1200;

    /// <summary>Erst nach dieser Zeit erscheint der Ladebalken (Brief 5.27a).</summary>
    internal static readonly TimeSpan ProgressDelay = TimeSpan.FromMilliseconds(300);

    private static readonly string[] WeekdayNames = ["So.", "Mo.", "Di.", "Mi.", "Do.", "Fr.", "Sa."];

    private readonly RosterExportSetup _setup;
    private readonly RosterExportServices _services;
    private readonly ITranslator _texts;
    private CancellationTokenSource? _loading;
    private int _version;
    private bool _selecting;
    private readonly bool _ready;
    private ApiFile? _file;

    public RosterExportDialogViewModel(RosterExportSetup setup, RosterExportServices services, Action<ConfirmResult> answer, ITranslator? translator = null)
        : base(RequestFor(setup, translator ?? Translations.German), answer)
    {
        _setup = setup;
        _services = services;
        _texts = translator ?? Translations.German;
        Kinds = [.. setup.Kinds.Select(ChoiceFor)];
        foreach (var choice in Kinds)
        {
            choice.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(RosterExportKindChoice.IsSelected) && choice.IsSelected)
                {
                    Select(choice);
                }
            };
        }

        People = setup.IsLeadership
            ? [new Choice(null, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.Everyone)), .. (setup.Week?.Employees ?? []).Select(r => new Choice(r.EmployeeId, r.DisplayName))]
            : setup.OwnEmployeeId is { } own ? [new Choice(own, setup.OwnName ?? "")] : [];
        SelectedPerson = People.Count > 0 ? People[0] : null;
        Days = [.. DutyDates().Select(d => new RosterExportDay(d, DayLabel(d)))];
        SelectedDay = Days.FirstOrDefault(d => d.Date == setup.Today) ?? (Days.Count > 0 ? Days[0] : null);
        _ready = true;
        Select(Kinds.Count > 0 ? Kinds[0] : null);
    }

    private static ConfirmRequest RequestFor(RosterExportSetup setup, ITranslator texts) => new(
        texts.Translate(TextKeys.Keys.Roster.ExportDialog.Title),
        texts.Translate(TextKeys.Keys.Roster.ExportDialog.Subtitle, new { location = setup.LocationName, date = setup.WeekStart.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) }),
        "", IsDestructive: false);

    private RosterExportKindChoice ChoiceFor(RosterExportKind kind) => kind switch
    {
        RosterExportKind.Notice => new(kind, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.NoticeTitle), _texts.Translate(TextKeys.Keys.Roster.ExportDialog.NoticeText), Controls.Icons.Calendar),
        RosterExportKind.Personal when _setup.IsLeadership => new(kind, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PersonalTitle), _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PersonalText), Controls.Icons.Users),
        RosterExportKind.Personal => new(kind, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.OwnTitle), _texts.Translate(TextKeys.Keys.Roster.ExportDialog.OwnText), Controls.Icons.User),
        RosterExportKind.DutyDay => new(kind, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.DutyDayTitle), _texts.Translate(TextKeys.Keys.Roster.ExportDialog.DutyDayText), Controls.Icons.Clock),
        _ => new(kind, _texts.Translate(TextKeys.Keys.Roster.ExportDialog.TableTitle), _texts.Translate(TextKeys.Keys.Roster.ExportDialog.TableText), Controls.Icons.Download),
    };

    public IReadOnlyList<RosterExportKindChoice> Kinds { get; }

    /// <summary>Darf jemand nur eine Art, entfällt die Auswahl.</summary>
    public bool ShowsKinds => Kinds.Count > 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotice), nameof(IsPersonal), nameof(IsDutyDay), nameof(IsTable), nameof(IsPdf), nameof(ShowsSend), nameof(ShowsCalendarFile), nameof(DraftHint),
        nameof(HasDraftHint), nameof(ShowsEveryoneHint), nameof(ShowsMissing))]
    [NotifyCanExecuteChangedFor(nameof(SaveTableCommand), nameof(SendCommand), nameof(SaveCalendarFileCommand))]
    public partial RosterExportKind? SelectedKind { get; private set; }

    public bool IsNotice => SelectedKind == RosterExportKind.Notice;

    public bool IsPersonal => SelectedKind == RosterExportKind.Personal;

    public bool IsDutyDay => SelectedKind == RosterExportKind.DutyDay;

    public bool IsTable => SelectedKind == RosterExportKind.Table;

    public bool IsPdf => SelectedKind is not null and not RosterExportKind.Table;

    // ---------- Einstellungen ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsA4))]
    public partial bool IsA3 { get; set; }

    public bool IsA4 => !IsA3;

    [ObservableProperty]
    public partial bool WithNotes { get; set; }

    public IReadOnlyList<Choice> People { get; }

    /// <summary>Die Auswahl der Person gibt es nur für die Leitung; wer nur den eigenen Plan sieht, wählt nichts.</summary>
    public bool ShowsPeople => People.Count > 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCalendarFile), nameof(ShowsEveryoneHint), nameof(DraftHint), nameof(HasDraftHint))]
    public partial Choice? SelectedPerson { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOneWeek), nameof(DraftHint), nameof(HasDraftHint))]
    public partial bool IsFourWeeks { get; set; }

    public bool IsOneWeek => !IsFourWeeks;

    private int Weeks => IsFourWeeks ? 4 : 1;

    public IReadOnlyList<RosterExportDay> Days { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DraftHint), nameof(HasDraftHint))]
    public partial RosterExportDay? SelectedDay { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRosterTable), nameof(DraftHint), nameof(HasDraftHint))]
    public partial bool IsAbsenceTable { get; set; }

    public bool IsRosterTable => !IsAbsenceTable;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv))]
    public partial bool IsExcel { get; set; } = true;

    public bool IsCsv => !IsExcel;

    [RelayCommand]
    private void ChooseA4() => IsA3 = false;

    [RelayCommand]
    private void ChooseA3() => IsA3 = true;

    [RelayCommand]
    private void ChooseOneWeek() => IsFourWeeks = false;

    [RelayCommand]
    private void ChooseFourWeeks() => IsFourWeeks = true;

    [RelayCommand]
    private void ChooseRosterTable() => IsAbsenceTable = false;

    [RelayCommand]
    private void ChooseAbsenceTable() => IsAbsenceTable = true;

    [RelayCommand]
    private void ChooseExcel() => IsExcel = true;

    [RelayCommand]
    private void ChooseCsv() => IsExcel = false;

    partial void OnIsA3Changed(bool value) => Reload();

    partial void OnWithNotesChanged(bool value) => Reload();

    partial void OnSelectedPersonChanged(Choice? value) => Reload();

    partial void OnIsFourWeeksChanged(bool value) => Reload();

    partial void OnSelectedDayChanged(RosterExportDay? value) => Reload();

    partial void OnIsAbsenceTableChanged(bool value) => Reload();

    partial void OnIsExcelChanged(bool value)
    {
        if (IsTable)
        {
            FileName = TableFileName();
        }
    }

    // ---------- Hinweise ----------

    /// <summary>
    /// Die Entwürfe, die das gewählte Dokument betreffen: bei „Dienste am Tag“ die des Tages, persönlich mit einer Person nur ihre, sonst alle der Woche (Zahl des Servers).
    /// </summary>
    private int Drafts => SelectedKind switch
    {
        RosterExportKind.DutyDay => DraftCells(_ => true).Count(c => c.Date == SelectedDay?.Date),
        RosterExportKind.Personal when SelectedPerson?.Id is { } person => DraftCells(r => r.EmployeeId == person).Count(),
        _ => _setup.Week?.Drafts ?? 0,
    };

    private IEnumerable<RosterCell> DraftCells(Func<RosterRow, bool> row) => (_setup.Week?.Employees ?? []).Where(row).SelectMany(r => r.Days).Where(c => c.Draft);

    /// <summary>
    /// PDFs zeigen den veröffentlichten Stand, die Tabelle „Dienstplan“ enthält die Entwürfe (die Abwesenheiten nicht, wie der Server). Bei 4 Wochen kennt die App nur die geladene Woche:
    /// der Satz steht dann für die Leitung immer und ohne Zahl.
    /// </summary>
    public string? DraftHint => SelectedKind is null || (IsTable && IsAbsenceTable) || (Drafts == 0 && !(IsPersonal && IsFourWeeks && _setup.IsLeadership))
        ? null
        : IsTable
            ? Drafts == 1 ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.TableDraft) : _texts.Translate(TextKeys.Keys.Roster.ExportDialog.TableDrafts, new { count = Drafts })
            : IsPersonal && IsFourWeeks
                ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.DraftsUnknown)
                : Drafts == 1 ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.DraftMissing) : _texts.Translate(TextKeys.Keys.Roster.ExportDialog.DraftsMissing, new { count = Drafts });

    public bool HasDraftHint => DraftHint is not null;

    /// <summary>Persönlich mit „Alle“: beim Senden bekommt jede Person nur ihre eigene Seite.</summary>
    public bool ShowsEveryoneHint => IsPersonal && _setup.IsLeadership && SelectedPerson?.Id is null;

    // ---------- Vorschau ----------

    /// <summary>Die gezeigte Seite; beim Wechsel bleibt die alte stehen, bis die neue da ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewImage))]
    public partial Bitmap? PreviewImage { get; private set; }

    public bool HasPreviewImage => PreviewImage is not null && IsPdf && !HasPreviewError;

    /// <summary>Der Pfad des Dokuments, das die Vorschau zeigt (und das Drucken und Speichern nehmen).</summary>
    [ObservableProperty]
    public partial string? ShownPath { get; private set; }

    /// <summary>Eine neue Vorschau lädt: die Aktionen sind gesperrt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTableEmpty), nameof(PreviewBlockedReason))]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand), nameof(SavePdfCommand), nameof(SaveTableCommand), nameof(SendCommand), nameof(SaveCalendarFileCommand))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Lädt sie länger als 300 ms, erscheint der Ladebalken.</summary>
    [ObservableProperty]
    public partial bool ShowsProgress { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewError), nameof(HasPreviewImage), nameof(ShowsTable), nameof(IsTableEmpty), nameof(PreviewBlockedReason))]
    [NotifyCanExecuteChangedFor(nameof(SaveTableCommand))]
    public partial string? PreviewError { get; private set; }

    public bool HasPreviewError => PreviewError is not null;

    /// <summary>Solange die Vorschau lädt oder fehlt, sind Drucken und Speichern gesperrt; der Tooltip nennt den Grund.</summary>
    public string? PreviewBlockedReason => IsLoading || HasPreviewError ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewFirst) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    public partial int PageIndex { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    public partial int PageCount { get; private set; }

    public bool HasPages => IsPdf && PageCount > 1;

    public string PageText => _texts.Translate(TextKeys.Keys.Roster.ExportDialog.Page, new { page = PageIndex + 1, count = PageCount });

    /// <summary>Der Dateiname, den der Server liefert; bei der Tabelle der Name, den der Server beim Speichern vergibt (die Vorschau ruft den Export nicht auf).</summary>
    [ObservableProperty]
    public partial string? FileName { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> TableColumns { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTableEmpty))]
    public partial IReadOnlyList<IReadOnlyList<string>> TableRows { get; private set; } = [];

    public bool IsTableEmpty => ShowsTable && !IsLoading && TableRows.Count == 0;

    /// <summary>Die Tabelle steht, solange kein Fehler an ihrer Stelle steht; beim Wechsel bleibt die alte stehen, bis die neue da ist.</summary>
    public bool ShowsTable => IsTable && !HasPreviewError;

    /// <summary>Fehler einer Aktion (Speichern, Senden), fest über dem Fuß der linken Spalte, damit ihn niemand übersieht.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActionError))]
    public partial string? ActionError { get; private set; }

    public bool HasActionError => ActionError is not null;

    [RelayCommand]
    private void Retry() => Reload();

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task PreviousPageAsync() => ShowPageAsync(PageIndex - 1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task NextPageAsync() => ShowPageAsync(PageIndex + 1);

    private bool CanGoBack() => PageIndex > 0;

    private bool CanGoForward() => PageIndex + 1 < PageCount;

    private void Select(RosterExportKindChoice? choice)
    {
        if (_selecting)
        {
            return;
        }

        _selecting = true;
        foreach (var other in Kinds)
        {
            other.IsSelected = other == choice;
        }

        _selecting = false;
        SelectedKind = choice?.Kind;
        OnPropertyChanged(nameof(HasPreviewImage));
        OnPropertyChanged(nameof(HasPages));
        OnPropertyChanged(nameof(IsTableEmpty));
        OnPropertyChanged(nameof(ShowsTable));
        OnPropertyChanged(nameof(PreviewName));
        Reload();
    }

    /// <summary>Der Pfad des PDF für Art und Einstellungen; null bei der Tabelle.</summary>
    internal string? PdfPath()
    {
        var week = Day(_setup.WeekStart);
        var notes = WithNotes ? "&notes=true" : "";
        var paper = IsA3 ? "&format=a3" : "";
        return SelectedKind switch
        {
            RosterExportKind.Notice => $"api/locations/{_setup.LocationId}/roster/pdf?week={week}{notes}{paper}",
            RosterExportKind.Personal when SelectedPerson?.Id is { } person => $"api/employees/{person}/roster/pdf?from={week}&weeks={Weeks}",
            RosterExportKind.Personal => $"api/locations/{_setup.LocationId}/roster/personal/pdf?from={week}&weeks={Weeks}",
            RosterExportKind.DutyDay => $"api/locations/{_setup.LocationId}/roster/day/pdf?date={Day(SelectedDay?.Date ?? _setup.WeekStart)}",
            _ => null,
        };
    }

    /// <summary>Die Pfade der Tabelle, wie bisher im Menü „Ausgabe“.</summary>
    internal string TablePath()
    {
        var format = IsExcel ? "xlsx" : "csv";
        var person = _setup.OnlyEmployeeId is { } only ? $"&employeeId={only}" : "";
        var path = $"api/locations/{_setup.LocationId}/staff/export";
        return IsAbsenceTable
            ? $"{path}?list=absences&from={Day(_setup.WeekStart)}&until={Day(_setup.WeekStart.AddDays(6))}{person}&format={format}"
            : $"{path}?list=roster&from={Day(_setup.WeekStart)}{person}&format={format}";
    }

    /// <summary>Die Vorschau der Tabelle: dieselbe Tabelle wie der Export, als fertiger Text und ohne Eintrag im Protokoll.</summary>
    internal string TablePreviewPath()
    {
        var person = _setup.OnlyEmployeeId is { } only ? $"&employeeId={only}" : "";
        var list = IsAbsenceTable ? "absences" : "roster";
        return $"api/locations/{_setup.LocationId}/staff/export/preview?list={list}&from={Day(_setup.WeekStart)}&until={Day(_setup.WeekStart.AddDays(6))}{person}";
    }

    /// <summary>Der Name, den der Server der Datei gibt (<c>Dienstplan_2027-03-01.xlsx</c>).</summary>
    private string TableFileName()
    {
        var title = _texts.Translate(IsAbsenceTable ? TextKeys.Keys.Roster.ExportDialog.FileAbsences : TextKeys.Keys.Roster.ExportDialog.FileRoster);
        var extension = IsExcel ? "xlsx" : "csv";
        return $"{title}_{Day(_setup.WeekStart)}.{extension}";
    }

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private IEnumerable<DateOnly> WeekDates() => _setup.Week?.Dates is { Count: > 0 } dates ? dates : Enumerable.Range(0, 7).Select(_setup.WeekStart.AddDays);

    /// <summary>Die Tage für „Dienste am Tag“: geschlossene ohne Dienst am Standort fehlen. Ohne Öffnungszeiten und ohne Dienste stehen alle da, damit die Wahl nie leer ist.</summary>
    private List<DateOnly> DutyDates()
    {
        var dates = WeekDates().ToList();
        if (_setup.Week is not { Openings: { } openings } week)
        {
            return dates;
        }

        var onDuty = week.Employees.SelectMany(r => r.Days).Where(c => c.Entries.Any(e => e.Kind == RosterKind.Work && e.LocationId == _setup.LocationId)).Select(c => c.Date);
        var open = openings.Select(o => o.Date).Concat(onDuty).ToHashSet();
        return open.Count > 0 ? [.. dates.Where(open.Contains)] : dates;
    }

    private string DayLabel(DateOnly date)
    {
        var day = WithWeekday(date, date.ToString("dd.MM.", CultureInfo.InvariantCulture));
        return date == _setup.Today ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.TodayDay, new { day }) : day;
    }

    /// <summary>Name der Vorschau für Screenreader: „Vorschau: Aushang“.</summary>
    public string PreviewName => _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewOf, new { kind = Kinds.FirstOrDefault(k => k.IsSelected)?.Title ?? string.Empty });

    /// <summary>Lädt die Vorschau neu: die vorige Anfrage wird abgebrochen, eine überholte Antwort nie angezeigt.</summary>
    private void Reload()
    {
        if (!_ready)
        {
            return;
        }

        _loading?.Cancel();
        _loading?.Dispose();
        _loading = new CancellationTokenSource();
        var version = ++_version;
        ActionError = null;
        if (IsPersonal && _setup.IsLeadership)
        {
            _ = LoadRecipientsAsync(version, _loading.Token);
        }

        if (IsTable)
        {
            _ = LoadTableAsync(version, _loading.Token);
            return;
        }

        if (PdfPath() is { } path)
        {
            _ = LoadPdfAsync(path, version, _loading.Token);
        }
    }

    private async Task LoadTableAsync(int version, CancellationToken ct)
    {
        IsLoading = true;
        PreviewError = null;
        _file = null;
        ShownPath = null;
        FileName = TableFileName();
        _ = ShowProgressLaterAsync(version, ct);
        try
        {
            var result = await _services.Api.GetAsync<ExportPreview>(TablePreviewPath(), ct).ConfigureAwait(true);
            if (version != _version)
            {
                return;
            }

            if (result.Value is not { } preview)
            {
                Fail(result.Error ?? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewFailed));
                return;
            }

            TableColumns = preview.Columns;
            TableRows = preview.Rows;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Überholt: eine neuere Vorschau lädt schon.
        }
        catch (OperationCanceledException)
        {
            // Zeitüberschreitung: nichts Altes stehen lassen.
            FailUnanswered(version);
        }
        finally
        {
            if (version == _version)
            {
                IsLoading = false;
                ShowsProgress = false;
            }
        }
    }

    private async Task LoadPdfAsync(string path, int version, CancellationToken ct)
    {
        IsLoading = true;
        PreviewError = null;
        _ = ShowProgressLaterAsync(version, ct);
        try
        {
            var result = await _services.Api.GetFileAsync(path, ct).ConfigureAwait(true);
            if (version != _version)
            {
                return;
            }

            if (result.Value is not { } file)
            {
                Fail(result.Error ?? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewFailed));
                return;
            }

            var pages = await Task.Run(() => _services.Renderer.PageCount(file.Content), ct).ConfigureAwait(true);
            if (version != _version)
            {
                return;
            }

            var image = await _services.Renderer.RenderPageAsync(file.Content, 0, PreviewWidth, ct).ConfigureAwait(true);
            if (version != _version)
            {
                image.Dispose();
                return;
            }

            _file = file;
            FileName = file.FileName;
            ShownPath = path;
            PageCount = pages;
            PageIndex = 0;
            Show(image);
        }
        catch (PdfRenderException)
        {
            if (version == _version)
            {
                Fail(_texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewUnreadable));
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Überholt: eine neuere Vorschau lädt schon.
        }
        catch (OperationCanceledException)
        {
            // Zeitüberschreitung: das alte Dokument darf nicht stehen bleiben, sonst druckt jemand etwas anderes als gewählt.
            FailUnanswered(version);
        }
        finally
        {
            if (version == _version)
            {
                IsLoading = false;
                ShowsProgress = false;
            }
        }
    }

    /// <summary>Der Fehler steht an der Stelle der Vorschau; ohne Dokument gibt es auch keinen Dateinamen, nichts zu drucken und keine Tabelle.</summary>
    private void Fail(string error)
    {
        _file = null;
        FileName = null;
        ShownPath = null;
        TableColumns = [];
        TableRows = [];
        PreviewError = error;
    }

    private void FailUnanswered(int version)
    {
        if (version == _version)
        {
            Fail(_texts.Translate(TextKeys.Keys.Startup.Status.NoAnswer));
        }
    }

    private async Task ShowProgressLaterAsync(int version, CancellationToken ct)
    {
        try
        {
            await Task.Delay(ProgressDelay, _services.Time, ct).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (version == _version && IsLoading)
        {
            ShowsProgress = true;
        }
    }

    private async Task ShowPageAsync(int index)
    {
        if (_file is not { } file || index < 0 || index >= PageCount)
        {
            return;
        }

        var version = _version;
        try
        {
            var image = await _services.Renderer.RenderPageAsync(file.Content, index, PreviewWidth, _loading?.Token ?? CancellationToken.None).ConfigureAwait(true);
            if (version != _version)
            {
                image.Dispose();
                return;
            }

            PageIndex = index;
            Show(image);
        }
        catch (PdfRenderException)
        {
            if (version == _version)
            {
                Fail(_texts.Translate(TextKeys.Keys.Roster.ExportDialog.PreviewUnreadable));
            }
        }
        catch (OperationCanceledException)
        {
            // Überholt: der Renderer bricht nur ab, wenn eine neuere Vorschau lädt.
        }
    }

    /// <summary>Setzt das neue Bild; das alte wird erst nach dem nächsten Zeichnen freigegeben, wenn die Ansicht es nicht mehr hält.</summary>
    private void Show(Bitmap image)
    {
        var old = PreviewImage;
        PreviewImage = image;
        ReleaseLater(old);
    }

    private static void ReleaseLater(Bitmap? old)
    {
        if (old is not null)
        {
            Dispatcher.UIThread.Post(old.Dispose, DispatcherPriority.Background);
        }
    }

    /// <summary>Beim Schließen: laufende Anfragen abbrechen und das Bild freigeben, nachdem die Ansicht es losgelassen hat.</summary>
    public void Dispose()
    {
        _version++;
        _loading?.Cancel();
        _loading?.Dispose();
        _loading = null;
        var old = PreviewImage;
        PreviewImage = null;
        ReleaseLater(old);
    }

    /// <summary>„Mo. 01.03.“ für die Auswahl „Tag“, unabhängig von der Kultur.</summary>
    private static string WithWeekday(DateOnly date, string text) => $"{WeekdayNames[(int)date.DayOfWeek]} {text}";

    // ---------- Aktionen ----------

    /// <summary>Senden gibt es für die Leitung beim persönlichen Plan.</summary>
    public bool ShowsSend => IsPersonal && _setup.IsLeadership;

    /// <summary>Die Kalenderdatei gibt es nur für eine Person.</summary>
    public bool ShowsCalendarFile => IsPersonal && SelectedPerson?.Id is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand), nameof(SavePdfCommand), nameof(SaveTableCommand), nameof(SendCommand), nameof(SaveCalendarFileCommand), nameof(ConfirmSendCommand))]
    public partial bool IsBusy { get; private set; }

    private bool CanUsePdf() => !IsBusy && !IsLoading && _file is not null && !HasPreviewError;

    private bool CanUseTable() => !IsBusy && !IsLoading && IsTable && !HasPreviewError;

    [RelayCommand(CanExecute = nameof(CanUsePdf))]
    private async Task PrintAsync()
    {
        if (_file is not { } file)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var problem = await _services.Printer.PrintAsync(file.FileName ?? "Dienstplan.pdf", file.Content, CancellationToken.None).ConfigureAwait(true);
            _services.Toast(problem ?? _texts.Translate(TextKeys.Keys.Document.Actions.PrintDialogOpen));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUsePdf))]
    private async Task SavePdfAsync()
    {
        if (_file is not { } file || _services.Files is not { } files)
        {
            return;
        }

        var name = file.FileName ?? "Dienstplan.pdf";
        ActionError = null;
        IsBusy = true;
        try
        {
            if (await files.SaveAsync(name, _texts.Translate(TextKeys.Keys.Document.Actions.FileType), ["*.pdf"], file.Content).ConfigureAwait(true))
            {
                _services.Toast(_texts.Translate(TextKeys.Keys.Document.Actions.Saved, new { file = files.SavedName(name) }));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ActionError = _texts.Translate(TextKeys.Keys.Document.Actions.NotSaved, new { error = e.Message });
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseTable))]
    private Task SaveTableAsync() => SaveFileAsync(ExportOption.For(IsExcel ? ExportFormat.Xlsx : ExportFormat.Csv, TablePath, translator: _texts));

    private bool CanSaveCalendarFile() => !IsBusy && !IsLoading && ShowsCalendarFile;

    [RelayCommand(CanExecute = nameof(CanSaveCalendarFile))]
    private Task SaveCalendarFileAsync()
    {
        var from = _setup.WeekStart;
        var until = from.AddDays((7 * Weeks) - 1);
        var path = $"api/employees/{SelectedPerson!.Id}/ics?from={Day(from)}&until={Day(until)}&include=shifts";
        return SaveFileAsync(ExportOption.For(ExportFormat.Ics, () => path, translator: _texts));
    }

    private async Task SaveFileAsync(ExportOption option)
    {
        IsBusy = true;
        try
        {
            ActionError = null;
            var export = new ExportViewModel(_services.Api, [option], _texts) { Files = _services.Files, Saved = _services.Toast, Failed = text => ActionError = text };
            await export.ExportCommand.ExecuteAsync(option).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            // Der Dialog bricht das Speichern nie selbst ab: das ist die Zeitüberschreitung.
            ActionError = _texts.Translate(TextKeys.Keys.Startup.Status.NoAnswer);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---------- Senden (nur Leitung, nach Rückfrage im selben Dialog) ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecipients), nameof(SendBlockedReason), nameof(HasSendBlockedReason), nameof(ShowsMissing), nameof(MissingNames), nameof(MissingText), nameof(SendTitle))]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial PersonalRosterRecipients? Recipients { get; private set; }

    public bool HasRecipients => Recipients?.Recipients.Count > 0;

    /// <summary>Ohne Empfänger ist „Per E-Mail senden“ gesperrt und nennt den Grund.</summary>
    public string? SendBlockedReason => Recipients is { Recipients.Count: 0 } ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.NoRecipients) : null;

    public bool HasSendBlockedReason => SendBlockedReason is not null;

    public bool ShowsMissing => ShowsSend && Recipients?.Missing.Count > 0;

    /// <summary>Wer keine Adresse hat, steht namentlich in der Rückfrage und im festen Bereich unten, bevor jemand sendet.</summary>
    public string MissingNames => string.Join(", ", Recipients?.Missing.Select(m => m.Name) ?? []);

    /// <summary>„Ohne Mailadresse: Marco Berger, …“ als Warnhinweis über dem Fuß.</summary>
    public string MissingText => _texts.Translate(TextKeys.Keys.Roster.ExportDialog.MissingNames, new { names = MissingNames });

    /// <summary>Die Rückfrage vor dem Senden steht über der Vorschau; Esc schließt nur sie.</summary>
    [ObservableProperty]
    public partial bool IsConfirmingSend { get; private set; }

    public string SendTitle => Recipients?.Recipients.Count == 1
        ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.SendTitleOne)
        : _texts.Translate(TextKeys.Keys.Roster.ExportDialog.SendTitle, new { count = Recipients?.Recipients.Count ?? 0 });

    private async Task LoadRecipientsAsync(int version, CancellationToken ct)
    {
        Recipients = null;
        var employee = SelectedPerson?.Id is { } id ? $"&employeeId={id}" : "";
        try
        {
            var result = await _services.Api.GetAsync<PersonalRosterRecipients>(
                $"api/locations/{_setup.LocationId}/roster/personal/send?from={Day(_setup.WeekStart)}&weeks={Weeks}{employee}", ct).ConfigureAwait(true);
            if (version == _version)
            {
                Recipients = result.Value;
                ActionError = result.Value is null ? result.Error : null;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Überholt.
        }
        catch (OperationCanceledException)
        {
            if (version == _version)
            {
                ActionError = _texts.Translate(TextKeys.Keys.Startup.Status.NoAnswer);
            }
        }
    }

    private bool CanSend() => !IsBusy && !IsLoading && HasRecipients;

    /// <summary>„Per E-Mail senden“ öffnet nur die Rückfrage; gesendet wird erst mit „Senden“.</summary>
    [RelayCommand(CanExecute = nameof(CanSend))]
    private void Send()
    {
        ActionError = null;
        IsConfirmingSend = true;
    }

    [RelayCommand]
    private void CancelSend() => IsConfirmingSend = false;

    private bool CanConfirmSend() => !IsBusy;

    /// <summary>Sendet einmal: der Knopf sperrt vor dem ersten Warten, ein zweiter Klick geht ins Leere.</summary>
    [RelayCommand(CanExecute = nameof(CanConfirmSend))]
    private async Task ConfirmSendAsync()
    {
        if (IsBusy || !IsConfirmingSend)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var request = new SendPersonalRostersRequest(_setup.WeekStart, Weeks, SelectedPerson?.Id);
            var sent = await _services.Api.PostAsync<PersonalRosterSendResult>($"api/locations/{_setup.LocationId}/roster/personal/send", request).ConfigureAwait(true);
            IsConfirmingSend = false;
            if (sent.Value is not { } result)
            {
                ActionError = sent.Error;
                return;
            }

            var text = result.Queued == 1
                ? _texts.Translate(TextKeys.Keys.Roster.ExportDialog.SentOne)
                : _texts.Translate(TextKeys.Keys.Roster.ExportDialog.Sent, new { count = result.Queued });
            if (result.Skipped.Count > 0)
            {
                text += _texts.Translate(TextKeys.Keys.Roster.ExportDialog.Skipped, new { count = result.Skipped.Count });
            }

            _services.Toast(text);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Während der Rückfrage und beim Senden schließt Esc den Dialog nicht.</summary>
    protected override bool CanCancel() => !IsConfirmingSend && !IsBusy;

    partial void OnIsBusyChanged(bool value) => CancelCommand.NotifyCanExecuteChanged();

    partial void OnIsConfirmingSendChanged(bool value) => CancelCommand.NotifyCanExecuteChanged();
}
