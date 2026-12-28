using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Zahlen, Daten und Namen im Lager wie <c>stockFormat.ts</c> der Web-Maske: Schreibweise und Eingabe mit den Zeichen der Region.</summary>
public static class StockFormat
{
    /// <summary>So lang ist mindestens ein gescannter Code; eine Menge oder Zählung mit so vielen Ziffern ohne Komma und Punkt gibt es nicht.</summary>
    private const int ScannedCodeLength = 8;

    /// <summary>Hat der Scanner hier getippt statt eines Menschen? Nur Ziffern, mindestens <see cref="ScannedCodeLength"/>.</summary>
    public static bool LooksScanned(string text) => text.Trim() is { Length: >= ScannedCodeLength } digits && digits.All(char.IsAsciiDigit);

    /// <summary>Der Name einer Zeile für Screenreader: mit „Code …“ am Ende, wenn das Material einen Code hat.</summary>
    public static string WithCode(string code, string name, ITranslator translator) =>
        code.Length == 0 ? name : $"{name.TrimEnd('.')}, {translator.Translate(TextKeys.Keys.Stock.Code.Summary, new { code })}";

    /// <summary>Menge mit bis zu drei Nachkommastellen: „2,5“, „1.250“.</summary>
    public static string Quantity(decimal value) => value.ToString("#,##0.###", DisplayFormats.Current.Numbers);

    /// <summary>Menge mit Einheit: „2,5 ml“; ohne bekannte Einheit nur die Zahl.</summary>
    public static string Quantity(decimal value, string unit) => unit.Length == 0 ? Quantity(value) : $"{Quantity(value)} {unit}";

    /// <summary>Menge zum Bearbeiten ohne Tausendertrenner („1250“, „1,25“), damit <see cref="Parse"/> sie unverändert zurückliest.</summary>
    public static string Plain(decimal value) => value.ToString("0.###", DisplayFormats.Current.Numbers);

    /// <summary>Einstandspreis zum Bearbeiten: zwei bis vier Stellen („7,50“, „0,0039“); vier führt die API.</summary>
    public static string Cost(decimal value) => value.ToString("0.00##", DisplayFormats.Current.Numbers);

    /// <summary>Ein Betrag aus dem Lager; leer, wenn die API ihn diesem Zugang nicht nennt.</summary>
    public static string Amount(decimal? amount, string? currency) => amount is { } value ? Money.Format(value, currency) : "";

    public static string Date(DateOnly date) => DisplayFormats.Current.Date(date);

    public static string Kind(StockMovementKind kind, ITranslator? translator = null)
    {
        var key = kind switch
        {
            StockMovementKind.GoodsReceipt => TextKeys.Keys.Stock.Kind.GoodsReceipt,
            StockMovementKind.Consumption => TextKeys.Keys.Stock.Kind.Consumption,
            StockMovementKind.Sale => TextKeys.Keys.Stock.Kind.Sale,
            StockMovementKind.Count => TextKeys.Keys.Stock.Kind.Count,
            StockMovementKind.Correction => TextKeys.Keys.Stock.Kind.Correction,
            StockMovementKind.Transfer => TextKeys.Keys.Stock.Kind.Transfer,
            StockMovementKind.Refill => TextKeys.Keys.Stock.Kind.Refill,
            _ => null,
        };
        return key is null ? kind.ToString() : (translator ?? Translations.German).Translate(key);
    }

    public static string PlaceKind(StoragePlaceKind kind, ITranslator? translator = null) => (translator ?? Translations.German).Translate(kind switch
    {
        StoragePlaceKind.Main => TextKeys.Keys.Stock.PlaceKind.Main,
        StoragePlaceKind.Room => TextKeys.Keys.Stock.PlaceKind.Room,
        StoragePlaceKind.Sales => TextKeys.Keys.Stock.PlaceKind.Sales,
        _ => TextKeys.Keys.Stock.PlaceKind.Other,
    });

    public static string OrderChannel(SupplierOrderChannel channel, ITranslator? translator = null) => (translator ?? Translations.German).Translate(channel switch
    {
        SupplierOrderChannel.Email => TextKeys.Keys.Common.Channel.Mail,
        SupplierOrderChannel.Phone => TextKeys.Keys.Common.Channel.Phone,
        SupplierOrderChannel.Portal => TextKeys.Keys.Stock.OrderChannel.Portal,
        _ => TextKeys.Keys.Stock.OrderChannel.Representative,
    });

    public static string OrderStatus(PurchaseOrderStatus status, ITranslator? translator = null) => (translator ?? Translations.German).Translate(status switch
    {
        PurchaseOrderStatus.Draft => TextKeys.Keys.Stock.OrderStatus.Draft,
        PurchaseOrderStatus.Ordered => TextKeys.Keys.Stock.OrderStatus.Ordered,
        PurchaseOrderStatus.PartiallyReceived => TextKeys.Keys.Stock.OrderStatus.PartiallyReceived,
        PurchaseOrderStatus.Received => TextKeys.Keys.Stock.OrderStatus.Received,
        _ => TextKeys.Keys.Stock.OrderStatus.Cancelled,
    });

    /// <summary>Zahl aus einer Eingabe (<see cref="GermanNumbers.ReadQuantity"/>); <c>null</c>, wenn es keine eindeutige ist (leer eingeschlossen).</summary>
    public static decimal? Parse(string? text) => GermanNumbers.ReadQuantity(text);

    /// <summary>Eine leere Eingabe zählt als 0, wie im Formular „Material anlegen“; sonst wie <see cref="Parse"/>.</summary>
    public static decimal? ParseOrZero(string? text) => string.IsNullOrWhiteSpace(text) ? 0m : Parse(text);
}
