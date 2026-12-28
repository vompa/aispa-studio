using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Die Wertetabelle der Schriftstufen (Größe, Zeilenhöhe, Mindesthöhen) je <see cref="TextSize"/> als reine Daten.
/// <c>Themes/Type.axaml</c> ist die Vorgabe für „Normal“; ein Test hält beide gleich.
/// </summary>
public static class TypeScale
{
    private static readonly string[] Keys =
    [
        "FontSizeTitle", "LineHeightTitle", "FontSizeHeading", "LineHeightHeading", "FontSizeSubheading", "LineHeightSubheading",
        "FontSizeText", "LineHeightText", "FontSizeSmall", "LineHeightSmall", "FontSizeLabel", "LineHeightLabel",
        "FontSizeMini", "LineHeightMini", "RowMinHeight", "ControlMinHeight", "ItemMinHeight", "ToggleMarkSize", "ToggleDotSize", "RailWidth", "SearchFieldWidth", "DateFieldWidth",
        "TableHeadWrapWidth", "TableHeadRoomyWidth", "WideTablesStackBelow", "TileMinWidth", "StockListMinWidth", "CompactSearchWidth", "RightsNameWidth", "CostNameWidth", "TreatmentListWidth",
    ];

    private static readonly double[] Normal = [22, 28, 18, 24, 16, 22, 14, 20, 13, 18, 14, 20, 12, 16, 40, 34, 32, 18, 8, 100, 300, 160, 110, 210, 1000, 171, 882, 110, 220, 200, 300];

    private static readonly double[] Large = [24, 30, 20, 26, 18, 24, 16, 22, 14, 20, 16, 22, 13, 18, 44, 38, 36, 20, 10, 108, 340, 164, 126, 210, 1120, 190, 906, 126, 250, 240, 310];

    private static readonly double[] ExtraLarge = [28, 34, 22, 28, 20, 26, 18, 24, 16, 22, 18, 24, 14, 20, 48, 42, 40, 22, 12, 120, 380, 180, 142, 142, 1240, 220, 930, 142, 290, 280, 330];

    /// <summary>Alle Ressourcen der Stufe: Schlüssel in <c>Type.axaml</c> auf Wert.</summary>
    public static IReadOnlyDictionary<string, double> For(TextSize size)
    {
        var values = size switch
        {
            TextSize.Large => Large,
            TextSize.ExtraLarge => ExtraLarge,
            _ => Normal,
        };
        return Keys.Zip(values).ToDictionary(pair => pair.First, pair => pair.Second);
    }

    /// <summary>Faktor der Kalender-Geometrie (Minutenhöhe, Spaltenbreite, Zeilenmaße): Normal 1,0, Groß 1,15, Sehr groß 1,3.</summary>
    public static double LayoutFactor(TextSize size) => size switch
    {
        TextSize.Large => 1.15,
        TextSize.ExtraLarge => 1.3,
        _ => 1.0,
    };

    /// <summary>
    /// Ordnet die Windows-Textgröße (Faktor 1,0 bis 2,25) einer Stufe zu: bis 110 % Normal, bis 130 % Groß, darüber Sehr groß.
    /// Der Faktor selbst wird nicht zusätzlich angewendet.
    /// </summary>
    public static TextSize ForFactor(double factor) => factor switch
    {
        <= 1.10 => TextSize.Normal,
        <= 1.30 => TextSize.Large,
        _ => TextSize.ExtraLarge,
    };
}

/// <summary>Eine Möglichkeit im Menü „Schriftgröße“; <c>Size</c> ist <c>null</c> bei „Wie Windows“.</summary>
public sealed record TextSizeOption(TextSize? Size, string Text, bool Selected)
{
    /// <summary>Name für den Screenreader: „Groß, gewählt“.</summary>
    public string AccessibleName => Selected ? Translations.Current.Translate(TextKeys.Keys.Controls.TextSize.Selected, new { text = Text }) : Text;
}
