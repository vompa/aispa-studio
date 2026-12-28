using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Das Preisfeld des Materials für eine weitere Währung (T-510); leer heißt „kein Preis in dieser Währung bekannt“.</summary>
public sealed partial class CurrencyPriceField(string currency, string label, string help, string value, Action changed) : ObservableObject
{
    public string Currency { get; } = currency;

    public string Label { get; } = label;

    public string Help { get; } = help;

    /// <summary>Der Stand beim Öffnen: Nur ein geändertes Feld wird geschrieben.</summary>
    public string Saved { get; } = value;

    [ObservableProperty]
    public partial string Value { get; set; } = value;

    [ObservableProperty]
    public partial string? Error { get; set; }

    partial void OnValueChanged(string value)
    {
        Error = null;
        changed();
    }
}
