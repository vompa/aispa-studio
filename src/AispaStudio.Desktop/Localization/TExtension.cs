using Avalonia.Data;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Text aus dem Katalog in AXAML: <c>Text="{loc:T login.welcome}"</c> mit <c>xmlns:loc="using:AispaStudio.Desktop.Localization"</c>
/// (ADR 0112). Liefert eine Bindung, die dem Sprachwechsel zur Laufzeit folgt; der Schlüssel steht wie im Katalog <c>i18n/de.json</c>.
/// </summary>
public sealed class TExtension(string key)
{
    /// <summary>Der Schlüssel in der Schreibweise des Katalogs, z. B. <c>login.setup.title</c>.</summary>
    public string Key { get; } = key;

    /// <summary>Bindung an den Text des Schlüssels; wird von Avalonia beim Laden der Ansicht aufgerufen.</summary>
    public BindingBase ProvideValue(IServiceProvider serviceProvider) => ProvideValue();

    /// <summary>Dieselbe Bindung ohne XAML-Lader, z. B. für Steuerelemente aus Code.</summary>
    public BindingBase ProvideValue() =>
        new ReflectionBinding(nameof(TranslatedText.Value)) { Source = Translations.Text(Key), Mode = BindingMode.OneWay };
}
