using AispaStudio.Contracts;

namespace AispaStudio.Desktop.Localization;

/// <summary>Die Namen der Sprachen für Gäste und Personen im Team aus dem Katalog, nach dem Kürzel aus <see cref="GuestLanguages.Codes"/>.</summary>
public static class GuestLanguageNames
{
    private static readonly Dictionary<string, string> Keys = new()
    {
        ["en"] = TextKeys.Keys.Choice.GuestLanguage.English,
        ["it"] = TextKeys.Keys.Choice.GuestLanguage.Italian,
        ["fr"] = TextKeys.Keys.Choice.GuestLanguage.French,
        ["es"] = TextKeys.Keys.Choice.GuestLanguage.Spanish,
        ["nl"] = TextKeys.Keys.Choice.GuestLanguage.Dutch,
        ["cs"] = TextKeys.Keys.Choice.GuestLanguage.Czech,
        ["sk"] = TextKeys.Keys.Choice.GuestLanguage.Slovak,
        ["hu"] = TextKeys.Keys.Choice.GuestLanguage.Hungarian,
        ["sl"] = TextKeys.Keys.Choice.GuestLanguage.Slovenian,
        ["hr"] = TextKeys.Keys.Choice.GuestLanguage.Croatian,
        ["pl"] = TextKeys.Keys.Choice.GuestLanguage.Polish,
        ["ro"] = TextKeys.Keys.Choice.GuestLanguage.Romanian,
        ["ru"] = TextKeys.Keys.Choice.GuestLanguage.Russian,
        ["uk"] = TextKeys.Keys.Choice.GuestLanguage.Ukrainian,
        ["tr"] = TextKeys.Keys.Choice.GuestLanguage.Turkish,
        ["ar"] = TextKeys.Keys.Choice.GuestLanguage.Arabic,
        ["zh"] = TextKeys.Keys.Choice.GuestLanguage.Chinese,
        ["ja"] = TextKeys.Keys.Choice.GuestLanguage.Japanese,
        ["sr"] = TextKeys.Keys.Choice.GuestLanguage.Serbian,
        ["bs"] = TextKeys.Keys.Choice.GuestLanguage.Bosnian,
        ["sq"] = TextKeys.Keys.Choice.GuestLanguage.Albanian,
        ["bg"] = TextKeys.Keys.Choice.GuestLanguage.Bulgarian,
        ["mk"] = TextKeys.Keys.Choice.GuestLanguage.Macedonian,
        ["el"] = TextKeys.Keys.Choice.GuestLanguage.Greek,
        ["pt"] = TextKeys.Keys.Choice.GuestLanguage.Portuguese,
        ["fa"] = TextKeys.Keys.Choice.GuestLanguage.Persian,
        ["ku"] = TextKeys.Keys.Choice.GuestLanguage.Kurdish,
        ["ps"] = TextKeys.Keys.Choice.GuestLanguage.Pashto,
        ["he"] = TextKeys.Keys.Choice.GuestLanguage.Hebrew,
        ["hi"] = TextKeys.Keys.Choice.GuestLanguage.Hindi,
        ["ur"] = TextKeys.Keys.Choice.GuestLanguage.Urdu,
        ["pa"] = TextKeys.Keys.Choice.GuestLanguage.Punjabi,
        ["bn"] = TextKeys.Keys.Choice.GuestLanguage.Bengali,
        ["th"] = TextKeys.Keys.Choice.GuestLanguage.Thai,
        ["vi"] = TextKeys.Keys.Choice.GuestLanguage.Vietnamese,
        ["tl"] = TextKeys.Keys.Choice.GuestLanguage.Tagalog,
        ["ko"] = TextKeys.Keys.Choice.GuestLanguage.Korean,
        ["sv"] = TextKeys.Keys.Choice.GuestLanguage.Swedish,
        ["hy"] = TextKeys.Keys.Choice.GuestLanguage.Armenian,
        ["ka"] = TextKeys.Keys.Choice.GuestLanguage.Georgian,
        ["so"] = TextKeys.Keys.Choice.GuestLanguage.Somali,
        ["ce"] = TextKeys.Keys.Choice.GuestLanguage.Chechen,
    };

    /// <summary>Der Name der Sprache in der Sprache der Oberfläche; <c>null</c> für leer, „de“ und unbekannte Kürzel.</summary>
    public static string? Name(ITranslator translator, string? code) =>
        code is not null && Keys.TryGetValue(code, out var key) ? translator.Translate(key) : null;
}
