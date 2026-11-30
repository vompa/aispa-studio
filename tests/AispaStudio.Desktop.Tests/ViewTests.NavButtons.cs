using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Ä58/Ä70 (Runde 6, Auftraggeber): die beiden Knöpfe unten in der Navigationsleiste (Farbschema, Benutzer) waren sichtbar breiter als die Einträge oben.
/// Der Test misst Breite und linke Kante der Einträge und der Knöpfe in der Leiste sowie Rundung der Hover-Fläche.
/// </summary>
public sealed partial class ViewTests
{
    private const double RailTolerance = 0.5;

    private sealed record RailBox(double Left, double Width, CornerRadius Radius);

    /// <summary>Lage eines Elements in der Leiste (Linke Kante relativ zur Leiste) und Rundung seiner Fläche.</summary>
    private static RailBox MeasureInRail(Visual rail, Control control)
    {
        var left = control.TranslatePoint(new Point(0, 0), rail)!.Value.X;
        var surface = control.GetVisualDescendants().OfType<ContentPresenter>().First(p => p.Name == "PART_ContentPresenter");
        return new RailBox(left, control.Bounds.Width, surface.CornerRadius);
    }

    [Fact]
    public Task Untere_Knoepfe_der_Navigationsleiste_sind_so_breit_wie_die_Eintraege() => Render("hell", "navigation-knoepfe", async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        await Pump(Settling);

        var rail = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("rail"));
        var navigation = rail.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("nav"));
        var item = MeasureInRail(rail, (Control)navigation.ContainerFromIndex(0)!);
        var buttons = rail.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("navbtn")).ToList();

        Assert.Equal(3, buttons.Count);
        var report = string.Join("; ", buttons.Select(b =>
        {
            var box = MeasureInRail(rail, b);
            return $"Knopf links {box.Left:0.##}, Breite {box.Width:0.##}, Rundung {box.Radius.TopLeft:0.##}";
        }));
        foreach (var button in buttons)
        {
            var box = MeasureInRail(rail, button);
            Assert.True(Math.Abs(box.Width - item.Width) <= RailTolerance, $"Eintrag: links {item.Left:0.##}, Breite {item.Width:0.##}, Rundung {item.Radius.TopLeft:0.##}; {report}");
            Assert.True(Math.Abs(box.Left - item.Left) <= RailTolerance, $"Eintrag: links {item.Left:0.##}, Breite {item.Width:0.##}; {report}");
            Assert.Equal(item.Radius, box.Radius);
        }

        return calendar;
    });

    [Theory]
    [InlineData(TextSize.Normal, "navigation-titel")]
    [InlineData(TextSize.Large, "navigation-titel-gross")]
    [InlineData(TextSize.ExtraLarge, "navigation-titel-sehr-gross")]
    public Task Kein_Titel_der_Navigationsleiste_ist_gekuerzt_und_jeder_hat_vier_Pixel_Luft_je_Seite(TextSize size, string shot) => Render("hell", shot, async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        try
        {
            ChooseTextSize(main, size);
            shell.Pages.Single(p => p.Title == "Anfragen").Badge = "2";
            await Pump(Settling);
            await Pump(Settling);
            AssertRailTitlesFit(window);
            AssertRailBadges(window);
        }
        finally
        {
            ResetTextSize();
        }

        return calendar;
    });

    /// <summary>Die Zahl-Plakette sitzt an der oberen rechten Ecke des Symbols: kein fremder Titel liegt darunter, das Symbol bleibt zum größten Teil frei, jeder Eintrag ist mindestens 40 hoch.</summary>
    private static void AssertRailBadges(Window window)
    {
        var rail = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("rail"));
        var navigation = rail.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("nav"));
        Rect Box(Control c) => new(c.TranslatePoint(new Point(0, 0), rail)!.Value, c.Bounds.Size);
        var report = new List<string>();
        var badges = 0;
        for (var i = 0; i < navigation.ItemCount; i++)
        {
            var item = (ListBoxItem)navigation.ContainerFromIndex(i)!;
            if (item.Bounds.Height < 40)
                report.Add($"Eintrag {i} nur {item.Bounds.Height:0.#} hoch");
            var badge = item.GetVisualDescendants().OfType<Border>().FirstOrDefault(b => b.IsEffectivelyVisible && b.Child is TextBlock { Text: "2" });
            if (badge is null)
                continue;
            badges++;
            var rect = Box(badge);
            var icon = Box(item.GetVisualDescendants().OfType<AispaStudio.Desktop.Controls.Icon>().First());
            var overlap = rect.Intersect(icon);
            if (overlap.Width * overlap.Height > rect.Width * rect.Height * 0.5)
                report.Add($"Plakette {rect} deckt Symbol {icon} zu {overlap.Width * overlap.Height:0}");
            if (rect.Top < icon.Top - rect.Height * 0.5 || rect.Right < icon.Right)
                report.Add($"Plakette {rect} sitzt nicht an der rechten oberen Ecke des Symbols {icon}");
            foreach (var other in navigation.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("navtitle") && !item.IsVisualAncestorOf(t) && t.IsEffectivelyVisible))
            {
                var hit = rect.Intersect(Box(other));
                if (hit.Width > 0 && hit.Height > 0)
                    report.Add($"Plakette {rect} stößt an den Titel „{other.Text}“ {Box(other)}");
            }
        }

        Assert.True(badges > 0, "keine Plakette gefunden");
        Assert.True(report.Count == 0, string.Join("; ", report));
    }

    private static void AssertRailTitlesFit(Window window)
    {
        var rail = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("rail"));
        var titles = rail.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Classes.Contains("navtitle") && t.IsEffectivelyVisible).ToList();
        Assert.Contains(titles, t => t.Text == "Verwaltung");
        var report = new List<string>();
        foreach (var title in titles)
        {
            title.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var host = title.GetVisualAncestors().OfType<Control>().First(c => c is ListBoxItem or Button);
            var padding = host is ListBoxItem item ? item.Padding : ((Button)host).Padding;
            var available = host.Bounds.Width - padding.Left - padding.Right;
            if (title.DesiredSize.Width + 8 > available + 0.5)
                report.Add($"„{title.Text}“ braucht {title.DesiredSize.Width:0.#} + 8 Luft, verfügbar {available:0.#}");
        }
        Assert.True(report.Count == 0, string.Join("; ", report));
    }

    [Theory]
    [InlineData(TextSize.Normal, "navigation-1100")]
    [InlineData(TextSize.Large, "navigation-1100-gross")]
    public Task Navigationsleiste_ueberdeckt_bei_1100_mal_680_den_unteren_Block_nicht_und_zeigt_jeden_Eintrag_ganz(TextSize size, string shot) => Render("hell", shot, async (window, main) =>
    {
        // Given das Fenster am Minimum und die Leiste der Inhaberin in der Schriftstufe (Sehr groß gilt erst ab 1440 × 900)
        var calendar = await SignedInCalendar(main);
        ChooseTextSize(main, size);
        window.MinWidth = window.MinHeight = 0;
        (window.Width, window.Height) = (1100, 680);
        await Pump(Settling);
        await Pump(Settling);

        // Then endet jeder Eintrag der oberen Liste über dem unteren Block und ist ganz sichtbar (die Abstände werden enger, bevor die Liste rollt)
        var rail = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("rail"));
        var navigation = rail.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("nav"));
        var lowest = rail.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("navbtn")).Min(b => b.TranslatePoint(new Point(0, 0), rail)!.Value.Y);
        var report = new List<string>();
        for (var i = 0; i < navigation.ItemCount; i++)
        {
            var item = (Control)navigation.ContainerFromIndex(i)!;
            var top = item.TranslatePoint(new Point(0, 0), rail)!.Value.Y;
            var bottom = top + item.Bounds.Height;
            if (bottom > lowest + 0.5 || top < 0 || item.Bounds.Height < 24)
                report.Add($"Eintrag {i} {top:0}–{bottom:0}, unterer Block ab {lowest:0}, Höhe {item.Bounds.Height:0}");
        }

        ResetTextSize();
        Assert.True(report.Count == 0, $"{navigation.ItemCount} Einträge; " + string.Join("; ", report));
        return calendar;
    });
}
