using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AispaStudio.Desktop.Controls;

/// <summary>
/// Tabelle in der Antwort des Assistenten (höchstens zehn Zeilen, ADR 0072). In der schmalen Leiste „KI und Hilfe“ stehen mehrspaltige Tabellen als Liste:
/// je Zeile die erste Zelle fett, darunter die übrigen Zellen mit ihrer Spalte (<c>Rabatt: −10 %</c>); beginnt die Tabelle mit „Platz“, ist die Überschrift
/// der Zeile „1. Name“. Tabellen mit zwei Spalten stehen als Beschriftung links und Wert rechts, wie die Kennzahlen einer Auswertung; die Beschriftung behält ihre
/// Breite, ein langer Wert („Zuständig für: Wasserschaden, Heizung, Warmwasser“) bricht in der Wertspalte um.
/// </summary>
public sealed partial class AnswerTable : ContentControl
{
    public static readonly StyledProperty<AssistantTable?> TableProperty = AvaloniaProperty.Register<AnswerTable, AssistantTable?>(nameof(Table));

    static AnswerTable()
    {
        TableProperty.Changed.AddClassHandler<AnswerTable>((table, _) => table.Rebuild());
    }

    public AnswerTable()
    {
        this.Bind(AutomationProperties.NameProperty, new TExtension(TextKeys.Keys.Controls.AnswerTable.Name).ProvideValue());
    }

    public AssistantTable? Table
    {
        get => GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    private void Rebuild()
    {
        if (Table is not { } table || table.Rows.Count == 0)
        {
            Content = null;
            return;
        }

        AutomationProperties.SetName(this, Translations.Current.Translate(TextKeys.Keys.Controls.AnswerTable.Summary,
            new { rows = table.Rows.Count, columns = string.Join(", ", table.Columns) }));
        Content = table.Columns.Count == 2 ? Pairs(table) : Stacked(table);
    }

    private static Grid Pairs(AssistantTable table)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        var header = table.Columns.Any(c => c.Length > 0);
        var numeric = table.Rows.All(row => IsNumber(row[1]));
        if (header)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.Children.Add(HeaderCell(table.Columns[0], 0, HorizontalAlignment.Left));
            grid.Children.Add(HeaderCell(table.Columns[1], 1, numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left));
        }

        for (var i = 0; i < table.Rows.Count; i++)
        {
            var row = i + (header ? 1 : 0);
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            grid.Children.Add(Cell(table.Rows[i][0], row, 0, secondary: true));
            var value = Cell(table.Rows[i][1], row, 1, secondary: false);
            value.Classes.Add("num");
            value.FontWeight = FontWeight.SemiBold;
            if (numeric)
            {
                value.HorizontalAlignment = HorizontalAlignment.Right;
                value.TextAlignment = TextAlignment.Right;
            }

            grid.Children.Add(value);
        }

        return grid;
    }

    /// <summary>Zahl oder Betrag mit höchstens einer Einheit („12,5 %“, „−10 €“): nur sie steht rechtsbündig, Text steht links (Brief 5.5).</summary>
    private static bool IsNumber(string text) => NumberPattern().IsMatch(text.Trim());

    [GeneratedRegex(@"^[−+-]?\d[\d.,]*(\s?(€|%|\p{L}{1,4}\.?))?$")]
    private static partial Regex NumberPattern();

    /// <summary>Kopfzelle der Tabelle: ruhig, halbfett, in der Ausrichtung ihrer Spalte (Zahlen rechts).</summary>
    private static TextBlock HeaderCell(string text, int column, HorizontalAlignment alignment)
    {
        var cell = new TextBlock
        {
            Text = text,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = alignment,
            TextAlignment = alignment == HorizontalAlignment.Right ? TextAlignment.Right : TextAlignment.Left,
            Margin = new Thickness(0, 2),
        };
        cell.Classes.Add("muted");
        cell.Classes.Add("small");
        Grid.SetRow(cell, 0);
        Grid.SetColumn(cell, column);
        return cell;
    }

    private static StackPanel Stacked(AssistantTable table)
    {
        var stack = new StackPanel { Spacing = 8 };
        foreach (var row in table.Rows)
        {
            var ranked = table.Columns[0] == "Platz" && row.Count > 1;
            var block = new StackPanel { Spacing = 1 };
            block.Children.Add(new TextBlock { Text = ranked ? $"{row[0]}. {row[1]}" : row[0], FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            for (var c = ranked ? 2 : 1; c < row.Count; c++)
            {
                var line = new TextBlock { Text = $"{table.Columns[c]}: {row[c]}", TextWrapping = TextWrapping.Wrap };
                line.Classes.Add("secondary");
                line.Classes.Add("small");
                block.Children.Add(line);
            }

            stack.Children.Add(block);
        }

        return stack;
    }

    private static TextBlock Cell(string text, int row, int column, bool secondary)
    {
        var cell = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2) };
        if (secondary)
        {
            cell.Classes.Add("secondary");
        }

        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        return cell;
    }
}
