using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Dialog „Lager exportieren“ (P7, Entwurf Abschnitt 7): ein Inhalt aus sieben Listen als Optionsfelder mit kurzer Erklärung, der Dateityp Excel oder CSV als zwei Optionsfelder und bei den
/// Lagerbewegungen der Zeitraum (vorbelegt mit den letzten 30 Tagen). Was es an diesem Standort noch nicht gibt, ist gesperrt und nennt den Grund aus der API. „Exportieren“ prüft den
/// Zeitraum und schließt erst dann; die Maske holt danach die Datei.
/// </summary>
public sealed class StockExportDialogViewModel : ListExportDialogViewModel
{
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

    private readonly Guid? _placeId;

    /// <param name="locationName">Der Standort, dessen Lager exportiert wird.</param>
    /// <param name="availability">Was die API je Liste meldet; eine Liste, die fehlt, gilt als verfügbar.</param>
    /// <param name="preselected">Die Liste, die zum offenen Bereich passt; ist sie gesperrt, steht die erste freie vorn.</param>
    /// <param name="excel">Das zuletzt gewählte Format: Excel (true) oder CSV.</param>
    /// <param name="place">Der Lagerort aus dem Filter der Seite; die Zählliste gilt dann für ihn, sonst für das Hauptlager.</param>
    public StockExportDialogViewModel(string locationName, IReadOnlyList<StockExportListAvailabilityDto> availability, string preselected, bool excel, DateOnly from, DateOnly until,
        Action<ConfirmResult> answer, ITranslator? translator = null, PlaceChoice? place = null)
        : base(RequestFor(locationName, translator ?? Translations.German), answer, translator ?? Translations.German)
    {
        var text = Translator;
        _placeId = place?.Id;
        IsExcel = excel;
        From = from;
        Until = until;
        Offer(
        [
            .. Lists.Select(l =>
            {
                var info = availability.FirstOrDefault(a => a.List == l.List);
                var description = l.List == CountSheet && place is { Id: not null }
                    ? text.Translate(TextKeys.Keys.Stock.ExportDialog.CountSheetPlaceText, new { place = place.Name })
                    : text.Translate(l.Description);
                return new ExportChoice(l.List, text.Translate(l.Title), description, text, info?.Available ?? true, info?.Reason);
            }),
        ], preselected);
    }

    private static ConfirmRequest RequestFor(string locationName, ITranslator translator) => new(translator.Translate(TextKeys.Keys.Stock.ExportDialog.Title),
        translator.Translate(TextKeys.Keys.Stock.ExportDialog.Message, new { location = locationName }), translator.Translate(TextKeys.Keys.Stock.ExportDialog.Confirm), IsDestructive: false);

    public override string ListLabel => Translator.Translate(TextKeys.Keys.Confirm.Dialog.TextBlock12.Text);

    /// <summary>Der Zeitraum gilt nur für die Lagerbewegungen.</summary>
    public override bool ShowRange => Selected == Movements;

    /// <summary>Das Kästchen „Soll-Bestand mitliefern“ gibt es nur bei der Zählliste.</summary>
    public override bool ShowIncludeStock => Selected == CountSheet;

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

    protected override Task CreateAsync()
    {
        Error = ShowRange ? AppointmentListDialogViewModel.RangeError(From, Until, Translator) : null;
        if (Error is null)
        {
            Answer(new ConfirmResult(ConfirmChoice.Confirmed));
        }

        return Task.CompletedTask;
    }
}
