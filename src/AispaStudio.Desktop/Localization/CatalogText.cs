using System.Globalization;
using Avalonia.Data.Converters;

namespace AispaStudio.Desktop.Localization;

/// <summary>
/// Katalogtexte um gebundene Werte, statt <c>StringFormat</c> mit deutschem Text:
/// <c>Converter={x:Static loc:CatalogText.Sentence}, ConverterParameter=devices.view.unpairName</c>; der Wert steht im Satz als
/// <c>{{value}}</c>. Wie <c>StringFormat</c> gilt der Wortlaut beim Eintreffen des Werts.
/// </summary>
public static class CatalogText
{
    /// <summary>Der Satz zum Schlüssel mit dem Wert; ohne Wert bleibt seine Stelle leer.</summary>
    public static readonly IValueConverter Sentence = SentenceWith("");

    /// <summary>Wie <see cref="Sentence"/>; ohne Wert steht „0“ an seiner Stelle.</summary>
    public static readonly IValueConverter SentenceOrZero = SentenceWith("0");

    /// <summary>Wie <see cref="Sentence"/>; ohne Wert steht ein Gedankenstrich an seiner Stelle.</summary>
    public static readonly IValueConverter SentenceOrDash = SentenceWith("–");

    /// <summary>Wie <see cref="Sentence"/>; ohne Wert steht gar kein Text da.</summary>
    public static readonly IValueConverter SentenceOrNothing =
        new FuncValueConverter<object?, string, string>((value, key) => value is null ? "" : Translate(key!, value));

    /// <summary>Der Satz zum Schlüssel mit der gebundenen Zahl als <c>{{count}}</c>, in der passenden Mehrzahl.</summary>
    public static readonly IValueConverter Count =
        new FuncValueConverter<int, string, string>((count, key) => Translations.Current.Translate(key!, new { count }));

    /// <summary>Der gebundene Wert selbst; ohne Wert der Text zum Schlüssel.</summary>
    public static readonly IValueConverter ValueOrText =
        new FuncValueConverter<object?, string, string>((value, key) => value?.ToString() ?? Translations.Current.Translate(key!));

    private static FuncValueConverter<object?, string, string> SentenceWith(string missing) =>
        new((value, key) => Translate(key!, value ?? missing));

    private static string Translate(string key, object value) =>
        Translations.Current.Translate(key, new { value = Convert.ToString(value, CultureInfo.CurrentCulture) });
}
