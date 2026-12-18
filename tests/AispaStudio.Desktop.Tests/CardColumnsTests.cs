using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AispaStudio.Desktop.Tests;

/// <summary>Spaltenraster für Karten unterschiedlicher Höhe (<see cref="CardColumns"/>): reine Anordnung, ohne Fenster.</summary>
public sealed class CardColumnsTests
{
    private const double Spacing = 8;

    private static Border Card(double height, int span = 1)
    {
        var card = new Border { Height = height, Background = Brushes.Gray };
        CardColumns.SetColumnSpan(card, span);
        return card;
    }

    private static Task<bool> Run(Action body) => ViewTests.Session.Dispatch(() =>
    {
        body();
        return true;
    }, CancellationToken.None);

    private static CardColumns Layout(double width, params Control[] cards)
    {
        var panel = new CardColumns { MinColumnWidth = 380, Spacing = Spacing };
        panel.Children.AddRange(cards);
        panel.Measure(new Size(width, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, width, panel.DesiredSize.Height));
        return panel;
    }

    [Fact]
    public Task Spaltenzahl_haengt_an_der_Breite_ist_auf_die_sichtbaren_Karten_begrenzt_und_ausgeblendete_nehmen_keinen_Platz() => Run(() =>
    {
        // Given 1500 px Breite (Platz für drei Spalten), aber nur zwei sichtbare Karten und eine ausgeblendete
        var hidden = Card(500);
        hidden.IsVisible = false;
        var first = Card(100);
        var second = Card(60);

        // When angeordnet wird
        var panel = Layout(1500, first, hidden, second);

        // Then gibt es zwei Spalten, jede halb so breit wie die Breite abzüglich Abstand, und die Höhe ist die der höchsten Spalte
        Assert.Equal(2, panel.Columns);
        Assert.Equal((1500 - Spacing) / 2, first.Bounds.Width, 0.5);
        Assert.Equal(first.Bounds.Width + Spacing, second.Bounds.X, 0.5);
        Assert.Equal(100, panel.DesiredSize.Height, 0.5);
    });

    [Fact]
    public Task Jede_Karte_liegt_in_der_kuerzesten_Spalte_und_ist_so_hoch_wie_ihr_Inhalt() => Run(() =>
    {
        // Given zwei Spalten (800 px) und vier Karten, die erste hoch, die übrigen niedrig
        var a = Card(100);
        var b = Card(40);
        var c = Card(40);
        var d = Card(40);

        // When angeordnet wird
        var panel = Layout(800, a, b, c, d);

        // Then liegen b, c und d übereinander rechts neben a, jede mit ihrer eigenen Höhe
        Assert.Equal(2, panel.Columns);
        Assert.Equal((0, 0), (a.Bounds.X, a.Bounds.Y));
        Assert.Equal(b.Bounds.X, c.Bounds.X);
        Assert.Equal(b.Bounds.X, d.Bounds.X);
        Assert.Equal([0, 48, 96], [b.Bounds.Y, c.Bounds.Y, d.Bounds.Y]);
        Assert.Equal([100, 40, 40, 40], [a.Bounds.Height, b.Bounds.Height, c.Bounds.Height, d.Bounds.Height]);
        Assert.Equal(136, panel.DesiredSize.Height, 0.5);
    });

    [Fact]
    public Task Karte_mit_ColumnSpan_zwei_liegt_unter_der_hoeheren_Spalte_und_ueber_beiden_Spalten() => Run(() =>
    {
        // Given zwei Spalten, links 100 hoch, rechts 40 hoch, und danach eine Karte über beide Spalten sowie eine einfache
        var tall = Card(100);
        var low = Card(40);
        var wide = Card(30, span: 2);
        var after = Card(20);

        // When angeordnet wird
        var panel = Layout(800, tall, low, wide, after);

        // Then beginnt die breite Karte unter der höheren Spalte über die ganze Breite, und die nächste Karte steht links darunter
        Assert.Equal(108, wide.Bounds.Y, 0.5);
        Assert.Equal(0, wide.Bounds.X);
        Assert.Equal(800, wide.Bounds.Width, 0.5);
        Assert.Equal(146, after.Bounds.Y, 0.5);
        Assert.Equal(0, after.Bounds.X);
        Assert.Equal(166, panel.DesiredSize.Height, 0.5);
    });

    [Fact]
    public Task Bei_gebrochener_Breite_knapp_unter_der_Spaltengrenze_wird_so_angeordnet_wie_gemessen() => Run(() =>
    {
        // Given 1155,5 px gemessen (zwei Spalten) und 1156 px angeordnet (rechnerisch drei Spalten) und drei Karten mit umbrechendem Text
        var text = string.Join(' ', Enumerable.Repeat("Aktueller Stand der offenen Gutscheine im ganzen Betrieb", 3));
        var cards = Enumerable.Range(0, 3).Select(_ => (Control)new Border { Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } }).ToArray();
        var panel = new CardColumns { MinColumnWidth = 380, Spacing = Spacing };
        panel.Children.AddRange(cards);

        // When so gemessen und angeordnet wird
        panel.Measure(new Size(1155.5, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 1156, panel.DesiredSize.Height));

        // Then bleibt es bei zwei Spalten und jede Karte ist so hoch wie ihr Inhalt bei ihrer tatsächlichen Breite
        Assert.Equal(2, panel.Columns);
        foreach (var card in cards)
        {
            var height = card.Bounds.Height;
            card.Measure(new Size(card.Bounds.Width, double.PositiveInfinity));
            Assert.Equal(card.DesiredSize.Height, height, 0.5);
        }
    });

    [Fact]
    public Task Feste_Spalte_und_Hoechstzahl_gelten_ab_zwei_Spalten_und_leere_Karten_lassen_keine_Luecke() => Run(() =>
    {
        // Given höchstens zwei Spalten, links fest 100 und 30 hoch, rechts fest 40, eine leere und 50 hoch
        static Border Fixed(double height, int column)
        {
            var card = Card(height);
            CardColumns.SetColumn(card, column);
            return card;
        }

        var tall = Fixed(100, 0);
        var right = Fixed(40, 1);
        var left = Fixed(30, 0);
        var empty = Fixed(0, 1);
        var last = Fixed(50, 1);
        Control[] cards = [tall, right, left, empty, last];
        var panel = new CardColumns { MinColumnWidth = 380, Spacing = Spacing, MaxColumns = 2 };
        panel.Children.AddRange(cards);

        // When bei 1500 px (Platz für drei Spalten) angeordnet wird
        panel.Measure(new Size(1500, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 1500, panel.DesiredSize.Height));

        // Then bleibt es bei zwei Spalten, jede Karte steht in ihrer Spalte, auch wenn die andere kürzer ist, und die leere nimmt keinen Abstand
        Assert.Equal(2, panel.Columns);
        var rightX = (1500 - Spacing) / 2 + Spacing;
        Assert.Equal((0, 108), (left.Bounds.X, left.Bounds.Y));
        Assert.Equal((rightX, 48), (last.Bounds.X, last.Bounds.Y));
        Assert.Equal(138, panel.DesiredSize.Height, 0.5);

        // When bei 500 px nur eine Spalte passt
        panel.Measure(new Size(500, double.PositiveInfinity));
        panel.Arrange(new Rect(0, 0, 500, panel.DesiredSize.Height));

        // Then stehen alle Karten in der Reihenfolge der Kinder untereinander, wie in einem StackPanel ohne die leere Karte
        Assert.Equal(1, panel.Columns);
        Assert.Equal([0, 108, 156, 194], [tall.Bounds.Y, right.Bounds.Y, left.Bounds.Y, last.Bounds.Y]);
        Assert.All(cards, c => Assert.Equal(0, c.Bounds.X));
    });
}
