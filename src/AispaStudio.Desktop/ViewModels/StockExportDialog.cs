using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Eine der sieben Listen im Dialog „Lager exportieren“: Titel, ein Satz dazu und, wenn es sie noch nicht gibt, der Grund (die API nennt ihn).</summary>
public sealed partial class StockExportChoice(string list, string title, string description, bool isAvailable, string? reason, ITranslator translator) : ObservableObject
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
/// Dialog „Lager exportieren“ (P7, Entwurf Abschnitt 7): ein Inhalt aus sieben Listen als Optionsfelder mit kurzer Erklärung, das Format Excel oder CSV als Segment und bei den
/// Lagerbewegungen der Zeitraum (vorbelegt mit den letzten 30 Tagen). Was es an diesem Standort noch nicht gibt, ist gesperrt und nennt den Grund aus der API. „Exportieren“ prüft den
/// Zeitraum und schließt erst dann; die Maske holt danach die Datei.
/// </summary>
public sealed partial class StockExportDialogViewModel : ConfirmDialogViewModel
{
    private readonly ITranslator _translator;

    public const string Movements = "movements";

    /// <summary>Der Artikelstamm gilt für das ganze Spa, nicht für einen Standort.</summary>
    public const string Items = "items";

    public const string CountSheet = "countsheet";

    private static readonly (string List, string Title, string Description)[] Lists =
    [
        ("levels", TextKeys.Keys.Stock.ExportDialog.LevelsTitle, TextKeys.Keys.Stock.ExportDialog.LevelsText),
        (Movements, TextKeys.Keys.Stock.ExportDialog.MovementsTitle, TextKeys.Keys.Stock.ExportDialog.MovementsText),
        ("orders", TextKeys.Keys.Stock.ExportDialog.OrdersTitle, TextKeys.Keys.Stock.ExportDialog.OrdersText),
        ("expiry", TextKeys.Keys.Stock.ExportDialog.ExpiryTitle, TextKeys.Keys.Stock.ExportDialog.ExpiryText),
        ("count", TextKeys.Keys.Stock.ExportDialog.CountTitle, TextKeys.Keys.Stock.ExportDialog.CountText),
        (Items, TextKeys.Keys.Stock.ExportDialog.ItemsTitle, TextKeys.Keys.Stock.ExportDialog.ItemsText),
        (CountSheet, TextKeys.Keys.Stock.ExportDialog.CountSheetTitle, TextKeys.Keys.Stock.ExportDialog.CountSheetText),
    ];

    private bool _selecting;

    private readonly Guid? _placeId;

    /// <param name="locationName">Der Standort, dessen Lager exportiert wird.</param>
    /// <param name="availability">Was die API je Liste meldet; eine Liste, die fehlt, gilt als verfügbar.</param>
    /// <param name="preselected">Die Liste, die zum offenen Bereich passt; ist sie gesperrt, steht die erste freie vorn.</param>
    /// <param name="excel">Das zuletzt gewählte Format: Excel (true) oder CSV.</param>
    /// <param name="place">Der Lagerort aus dem Filter der Seite; die Zählliste gilt dann für ihn, sonst für das Hauptlager.</param>
    public StockExportDialogViewModel(string locationName, IReadOnlyList<StockExportListAvailabilityDto> availability, string preselected, bool excel, DateOnly from, DateOnly until,
        Action<ConfirmResult> answer, ITranslator? translator = null, PlaceChoice? place = null)
        : base(RequestFor(locationName, translator ?? Translations.German), answer)
    {
        var text = translator ?? Translations.German;
        _translator = text;
        _placeId = place?.Id;
        Choices =
        [
            .. Lists.Select(l =>
            {
                var info = availability.FirstOrDefault(a => a.List == l.List);
                var description = l.List == CountSheet && place is { Id: not null }
                    ? text.Translate(TextKeys.Keys.Stock.ExportDialog.CountSheetPlaceText, new { place = place.Name })
                    : text.Translate(l.Description);
                return new StockExportChoice(l.List, text.Translate(l.Title), description, info?.Available ?? true, info?.Reason, text);
            }),
        ];
        foreach (var choice in Choices)
        {
            choice.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(StockExportChoice.IsSelected) && choice.IsSelected)
                {
                    Select(choice);
                }
            };
        }

        IsExcel = excel;
        From = from;
        Until = until;
        Select(Choices.FirstOrDefault(c => c.List == preselected && c.IsAvailable) ?? Choices.FirstOrDefault(c => c.IsAvailable));
    }

    private static ConfirmRequest RequestFor(string locationName, ITranslator translator) => new(translator.Translate(TextKeys.Keys.Stock.ExportDialog.Title),
        translator.Translate(TextKeys.Keys.Stock.ExportDialog.Message, new { location = locationName }), translator.Translate(TextKeys.Keys.Stock.ExportDialog.Confirm), IsDestructive: false);

    public IReadOnlyList<StockExportChoice> Choices { get; }

    /// <summary>Die gewählte Liste (<c>levels</c>, <c>movements</c>, …) oder null, wenn der Standort noch nichts zum Exportieren hat.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowRange), nameof(ShowIncludeStock), nameof(CanExport))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial string? Selected { get; private set; }

    public bool CanExport => Selected is not null;

    /// <summary>Der Zeitraum gilt nur für die Lagerbewegungen.</summary>
    public bool ShowRange => Selected == Movements;

    /// <summary>Das Kästchen „Soll-Bestand mitliefern“ gibt es nur bei der Zählliste.</summary>
    public bool ShowIncludeStock => Selected == CountSheet;

    [ObservableProperty]
    public partial bool IncludeStock { get; set; } = true;

    [ObservableProperty]
    public partial DateOnly? From { get; set; }

    [ObservableProperty]
    public partial DateOnly? Until { get; set; }

    /// <summary>Fehler am Feld „Bis“; Ändern eines Datums nimmt ihn weg.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv), nameof(Format))]
    public partial bool IsExcel { get; set; }

    public bool IsCsv => !IsExcel;

    /// <summary>„xlsx“ oder „csv“, wie die API es als <c>format</c> annimmt.</summary>
    public string Format => IsExcel ? "xlsx" : "csv";

    /// <summary>Der Pfad der API für die gewählte Liste und das Format; der Artikelstamm hängt an keinem Standort.</summary>
    public string PathFor(Guid locationId) => Selected switch
    {
        Items => $"api/stock/items/export?format={Format}",
        Movements => $"api/stock/locations/{locationId}/export?list={Movements}&from={ListExportOptions.Day(From!.Value)}&until={ListExportOptions.Day(Until!.Value)}&format={Format}",
        CountSheet => string.Create(CultureInfo.InvariantCulture,
            $"api/stock/locations/{locationId}/export?list={CountSheet}{PlaceQuery}&includeStock={IncludeStock.ToString().ToLowerInvariant()}&format={Format}"),
        _ => $"api/stock/locations/{locationId}/export?list={Selected}&format={Format}",
    };

    /// <summary>Der Lagerort aus dem Filter als Teil der Abfrage, ohne Filter leer (dann gilt das Hauptlager).</summary>
    private string PlaceQuery => _placeId is { } placeId ? $"&placeId={placeId}" : string.Empty;

    partial void OnFromChanged(DateOnly? value) => Error = null;

    partial void OnUntilChanged(DateOnly? value) => Error = null;

    [RelayCommand]
    private void ChooseExcel() => IsExcel = true;

    [RelayCommand]
    private void ChooseCsv() => IsExcel = false;

    private void Select(StockExportChoice? choice)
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
        Selected = choice?.List;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private void Export()
    {
        Error = ShowRange ? AppointmentListDialogViewModel.RangeError(From, Until, _translator) : null;
        if (Error is null)
        {
            Answer(new ConfirmResult(ConfirmChoice.Confirmed));
        }
    }
}
