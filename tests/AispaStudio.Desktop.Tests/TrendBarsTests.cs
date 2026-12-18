using AispaStudio.Desktop.Controls;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Datumsmarken und Werteskala der Verlaufsdiagramme (T-152, Paket 3), ohne Oberfläche.</summary>
public sealed class TrendBarsTests
{
    [Fact]
    public void Datumsmarken_stehen_je_Montag_und_am_ersten_und_letzten_Tag()
    {
        // Given 19 Tage ab Dienstag, 13.10.2026
        var bars = Enumerable.Range(0, 19).Select(i => new TrendBar($"Tag {i}", i, $"{i}", new DateOnly(2026, 10, 13).AddDays(i))).ToList();

        // Then tragen der erste Tag, die Montage 19.10. und 26.10. und der letzte Tag eine Marke, in der Form „Mo 19.10.“
        var indexes = TrendBars.MarkerIndexes(bars);
        Assert.Equal([0, 6, 13, 18], indexes);
        Assert.Equal(["Di 13.10.", "Mo 19.10.", "Mo 26.10.", "Sa 31.10."], indexes.Select(i => TrendBars.MarkerText(bars[i])));
    }

    [Fact]
    public void Ohne_Tag_stehen_nur_erste_und_letzte_Beschriftung()
    {
        var bars = new[] { new TrendBar("A", 1, "1"), new TrendBar("B", 2, "2"), new TrendBar("C", 3, "3") };

        Assert.Equal([0, 2], TrendBars.MarkerIndexes(bars));
        Assert.Equal("C", TrendBars.MarkerText(bars[2]));
    }

    [Theory]
    [InlineData(14900.0, "€", "14.900 €|7.450 €|0 €")]
    [InlineData(67.2, "%", "67 %|34 %|0 %")]
    [InlineData(7.0, "", "7|3,5|0")]
    public void Skala_zeigt_Hoechstwert_Mitte_und_Null_im_Format_des_Diagramms(double max, string unit, string expected) =>
        Assert.Equal(expected, string.Join('|', TrendBars.ScaleTexts(max, unit)));

    [Fact]
    public Task Pseudoklassen_bauen_die_Saeulen_nicht_neu_nur_die_Klasse_compact_tut_es() => ViewTests.Session.Dispatch(() =>
    {
        // Given ein Diagramm mit Säulen
        var chart = new TrendBars { Bars = [new TrendBar("A", 1, "1"), new TrendBar("B", 2, "2")] };
        var plot = () => chart.GetLogicalDescendants().OfType<Grid>().First(g => g.Name == "TrendPlot");
        var column = plot().Children[0];

        // When der Zeiger darüber steht (Pseudoklasse), Then bleibt dieselbe Säule samt Tooltip erhalten
        ((IPseudoClasses)chart.Classes).Set(":pointerover", true);
        Assert.Same(column, plot().Children[0]);

        // When die Klasse compact gesetzt wird, Then werden die Säulen neu gebaut
        chart.Classes.Add("compact");
        Assert.NotSame(column, plot().Children[0]);
        return true;
    }, CancellationToken.None);
}
