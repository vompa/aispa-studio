using System.Xml;
using System.Xml.Linq;

namespace AispaStudio.Desktop.Tests;

/// <summary>Quelltext-Scans für das finale Design der Masken (Arbeitsanweisung „Masken final“, Paket M14): Feldbreiten, Hilfe-Knopf und Knopf-Ausrichtung in den Ansichten.</summary>
internal static partial class ArchitectureScan
{
    private static readonly string[] InputElements = ["TextBox", "ComboBox", "AutoCompleteBox", "DateField", "TimeField", "NumberField", "MoneyField", "PinField"];

    // Kurzfelder tragen ihre Breite im Konstruktor (TimeField 100, NumberField 120, MoneyField 140, DateField 160) und brauchen kein Size am FormField.
    private static readonly string[] ShortFieldElements = ["DateField", "TimeField", "NumberField", "MoneyField"];

    /// <summary>Alle AXAML-Ansichten der Windows-App.</summary>
    public static IEnumerable<string> ViewAxamlFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot, "src", "AispaStudio.Desktop", "Views"), "*.axaml", SearchOption.AllDirectories);

    /// <summary>
    /// Eingabeelemente mit <c>HorizontalAlignment="Stretch"</c> oder fester <c>Width</c>, auch außerhalb von <c>FormField</c>, als „Datei:Zeile: Element Attribut“.
    /// Bindungen zählen nicht; <c>MinWidth</c> und <c>MaxWidth</c> sind erlaubt.
    /// </summary>
    public static IReadOnlyList<string> InputsWithFixedWidth(string path, string xaml) =>
        [.. Elements(xaml).Where(e => InputElements.Contains(e.Name))
            .SelectMany(e => e.Attributes.Where(a => IsFixedWidth(a.Name, a.Value)).Select(a => $"{path}:{e.Line}: {e.Name} {a.Name}=\"{a.Value}\""))];

    /// <summary>
    /// Zeilen der <c>FormField</c> mit Inhalt (ein Eingabeelement) ohne <c>Size</c> und ohne Kurzfeld als Kind; ein Feld ohne Inhalt zeigt nur eine Meldung und braucht keine Breitenklasse.
    /// Ein Kurzfeld zählt nicht, solange es seine Breite selbst trägt: eine lokale <c>Width</c> oder <c>HorizontalAlignment="Stretch"</c> am Kind hebt das auf.
    /// </summary>
    public static IReadOnlyList<int> FormFieldsWithoutSize(string xaml) =>
        [.. Elements(xaml).Where(e => e.Name == "FormField" && e.HasChildren && !e.Attributes.Any(a => a.Name == "Size") && !HasSelfSizedChild(e)).Select(e => e.Line)];

    /// <summary><c>HelpButton</c> in einer Zeile mit <c>ColumnDefinitions="*,Auto"</c> (am rechten Rand statt am Titel) als „Datei:Zeile“.</summary>
    public static IReadOnlyList<string> HelpButtonsAtRowEnd(string path, string xaml) =>
        [.. Elements(xaml).Where(e => e.Name == "HelpButton" && e.ParentColumns is { } columns && columns.Replace(" ", "", StringComparison.Ordinal) == "*,Auto").Select(e => $"{path}:{e.Line}")];

    /// <summary><c>Button</c> mit eigenem <c>HorizontalContentAlignment</c> als „Datei:Zeile“.</summary>
    public static IReadOnlyList<string> ButtonsWithContentAlignment(string path, string xaml) =>
        [.. Elements(xaml).Where(e => e.Name == "Button" && e.Attributes.Any(a => a.Name == "HorizontalContentAlignment")).Select(e => $"{path}:{e.Line}")];

    /// <summary>
    /// Gekürzte Listennamen (<c>TextBlock</c> mit Klasse <c>listname</c> und <c>TextTrimming</c>) ohne <c>ToolTip.Tip</c> als „Datei:Zeile“.
    /// Der Brief erlaubt „…“ bei Listenzeilen nur mit dem vollen Text im Tooltip (design.md, „Abgeschnitten“).
    /// </summary>
    public static IReadOnlyList<string> TrimmedListNamesWithoutToolTip(string path, string xaml) =>
        [.. Elements(xaml).Where(e => e.Name == "TextBlock"
                && e.Attributes.Any(a => a.Name == "Classes" && a.Value.Split(' ').Contains("listname"))
                && e.Attributes.Any(a => a.Name == "TextTrimming" && a.Value != "None")
                && !e.Attributes.Any(a => a.Name == "ToolTip.Tip"))
            .Select(e => $"{path}:{e.Line}")];

    private static bool HasSelfSizedChild(AxamlElement field) =>
        field.FirstChildName is { } child && ShortFieldElements.Contains(child)
        && !field.FirstChildAttributes.Any(a => a.Name == "Width" || (a.Name == "HorizontalAlignment" && a.Value == "Stretch"));

    private static bool IsFixedWidth(string name, string value) =>
        (name == "HorizontalAlignment" && value == "Stretch")
        || (name == "Width" && double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out var width) && !double.IsNaN(width));

    private static List<AxamlElement> Elements(string xaml)
    {
        var document = XDocument.Parse(xaml, LoadOptions.SetLineInfo);
        return [.. document.Descendants().Select(e => new AxamlElement(
            e.Name.LocalName,
            ((IXmlLineInfo)e).LineNumber,
            AttributesOf(e),
            e.HasElements,
            e.Parent?.Attributes().FirstOrDefault(a => a.Name.LocalName == "ColumnDefinitions")?.Value,
            e.Elements().FirstOrDefault()?.Name.LocalName,
            e.Elements().FirstOrDefault() is { } child ? AttributesOf(child) : []))];
    }

    private static List<(string Name, string Value)> AttributesOf(XElement element) =>
        [.. element.Attributes().Where(a => !a.IsNamespaceDeclaration).Select(a => (a.Name.LocalName, a.Value))];

    private sealed record AxamlElement(
        string Name,
        int Line,
        IReadOnlyList<(string Name, string Value)> Attributes,
        bool HasChildren,
        string? ParentColumns,
        string? FirstChildName,
        IReadOnlyList<(string Name, string Value)> FirstChildAttributes);
}
