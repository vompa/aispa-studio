using System.Windows.Input;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine Liste in einem Export-Dialog: Titel, ein Satz dazu und, wenn es sie noch nicht gibt, der Grund (die API nennt ihn).</summary>
public sealed partial class ExportChoice(string list, string title, string description, ITranslator translator, bool isAvailable = true, string? reason = null) : ObservableObject
{
    public string List { get; } = list;

    public string Title { get; } = title;

    public string Description { get; } = description;

    public bool IsAvailable { get; } = isAvailable;

    /// <summary>Der Grund, warum die Liste gesperrt ist, sonst leer.</summary>
    public string? Reason { get; } = reason;

    public bool HasReason => !IsAvailable && !string.IsNullOrEmpty(Reason);

    /// <summary>Was ein Screenreader beim Optionsfeld liest: Titel, Satz und gegebenenfalls der Grund.</summary>
    public string AutomationName => HasReason ? translator.Translate(TextKeys.Keys.Stock.ExportDialog.LockedName, new { title = Title, reason = Reason }) : $"{Title}, {Description}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>
/// Gemeinsames der Dialoge „Lager exportieren“ (P7) und „Kassa-Listen exportieren“ (T-529): die Listen als Optionsfelder mit kurzer Erklärung, der Zeitraum, der Dateityp und
/// „Exportieren“. Was nur eine der beiden Seiten hat, ist hier abgeschaltet und wird dort eingeschaltet; die Ansicht ist für beide dieselbe.
/// </summary>
public abstract partial class ListExportDialogViewModel(ConfirmRequest request, Action<ConfirmResult> answer, ITranslator translator) : ConfirmDialogViewModel(request, answer)
{
    private bool _selecting;

    protected ITranslator Translator { get; } = translator;

    public IReadOnlyList<ExportChoice> Choices { get; private set; } = [];

    /// <summary>Überschrift über den Optionsfeldern.</summary>
    public abstract string ListLabel { get; }

    /// <summary>Die gewählte Liste oder null, wenn es nichts zum Exportieren gibt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRange), nameof(ShowRangeArea), nameof(ShowPeriodNote), nameof(ShowIncludeStock), nameof(ShowsNotice))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial string? Selected { get; private set; }

    /// <summary>Gilt der Zeitraum für die gewählte Liste?</summary>
    public abstract bool ShowRange { get; }

    /// <summary>Bleibt der Platz des Zeitraums stehen, auch wenn die Liste keinen hat (der Dialog ändert seine Höhe nicht)?</summary>
    public virtual bool KeepsRangeSlot => false;

    public bool ShowRangeArea => ShowRange || KeepsRangeSlot;

    /// <summary>Statt der Felder steht an derselben Stelle, warum es keinen Zeitraum gibt.</summary>
    public bool ShowPeriodNote => KeepsRangeSlot && !ShowRange;

    /// <summary>Knöpfe, die Von und Bis füllen.</summary>
    public virtual bool HasQuickRanges => false;

    public virtual ICommand? RangeCommand => null;

    /// <summary>Das Kästchen „Soll-Bestand mitliefern“ (nur Zählliste im Lager).</summary>
    public virtual bool ShowIncludeStock => false;

    [ObservableProperty]
    public partial bool IncludeStock { get; set; } = true;

    /// <summary>Breite 600 statt 420.</summary>
    public virtual bool IsWide => false;

    /// <summary>Hinweis unter dem Dateityp; hat der Dialog einen, hält er den Platz auch bei anderen Listen frei.</summary>
    public virtual string? ExportHint => null;

    public bool HasNoticeSlot => ExportHint is not null && Failure is null;

    public virtual bool ShowsNotice => false;

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? Until { get; set; }

    /// <summary>Fehler am Feld „Bis“; Ändern eines Datums nimmt ihn weg.</summary>
    [ObservableProperty]
    public partial string? Error { get; protected set; }

    /// <summary>Fehler beim Erstellen der Datei; der Dialog bleibt offen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoticeSlot))]
    public partial string? Failure { get; protected set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv), nameof(Format))]
    public partial bool IsExcel { get; set; }

    public bool IsCsv
    {
        get => !IsExcel;
        set => IsExcel = !value;
    }

    /// <summary>„xlsx“ oder „csv“, wie die API es als <c>format</c> annimmt.</summary>
    public string Format => IsExcel ? "xlsx" : "csv";

    /// <summary>Solange die Datei entsteht, sind beide Knöpfe gesperrt und Esc tut nichts.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(CancelCommand))]
    public partial bool IsBusy { get; protected set; }

    public string ButtonText => IsBusy ? Translator.Translate(TextKeys.Keys.Pos.ExportDialog.Creating) : ConfirmText;

    protected override bool CanCancel() => !IsBusy;

    partial void OnFromChanged(DateOnly? value) => Error = null;

    partial void OnUntilChanged(DateOnly? value) => Error = null;

    /// <summary>Nimmt die Listen an und wählt die gewünschte; ist sie gesperrt oder unbekannt, die erste freie.</summary>
    protected void Offer(IReadOnlyList<ExportChoice> choices, string preselected)
    {
        Choices = choices;
        foreach (var choice in choices)
        {
            choice.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ExportChoice.IsSelected) && choice.IsSelected)
                {
                    Select(choice);
                }
            };
        }

        Select(choices.FirstOrDefault(c => c.List == preselected && c.IsAvailable) ?? choices.FirstOrDefault(c => c.IsAvailable));
    }

    private void Select(ExportChoice? choice)
    {
        if (_selecting)
        {
            return;
        }

        _selecting = true;
        foreach (var other in Choices)
        {
            other.IsSelected = other == choice;
        }

        _selecting = false;
        Failure = null;
        Selected = choice?.List;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private Task ExportAsync() => CreateAsync();

    public bool CanExport => Selected is not null && !IsBusy;

    protected abstract Task CreateAsync();
}
