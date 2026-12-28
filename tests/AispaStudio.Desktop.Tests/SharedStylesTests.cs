using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Fluchten gemeinsamer Bausteine (Masken-Befunde 23.12.2026): sie stehen an einer Stelle und wirken auf jede Maske.</summary>
public partial class ViewTests
{
    [Fact]
    public Task Panelkopf_Titel_beginnt_an_der_Inhaltskante_und_steht_auf_der_Mitte_der_Kopfknoepfe() => InWindow("hell", () => new StackPanel
    {
        Width = 360,
        Children =
        {
            new SidePanelHeader { Title = "Sperren" },
            new SidePanelHeader { Title = "Lücken schließen", Subtitle = "Wien Innere Stadt" },
        },
    }, 400, 300, window =>
    {
        var headers = window.GetVisualDescendants().OfType<SidePanelHeader>().ToList();
        Assert.Equal(2, headers.Count);
        foreach (var header in headers)
        {
            var title = header.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == header.Title);
            var close = header.GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible);
            var titleBox = new Rect(title.TranslatePoint(default, header)!.Value, title.Bounds.Size);
            var closeBox = new Rect(close.TranslatePoint(default, header)!.Value, close.Bounds.Size);
            Assert.Equal(0, titleBox.X, 0.5);
            Assert.Equal(closeBox.Center.Y, titleBox.Center.Y, 1.0);
        }

        return Task.CompletedTask;
    });

    [Fact]
    public Task Hilfetext_unter_dem_Feld_beginnt_an_der_Kante_der_Beschriftung() => InWindow("hell", () => new StackPanel
    {
        Width = 300,
        Children = { new FormField { Label = "Region", Help = "Leer: überall.", Content = new TextBox() } },
    }, 400, 300, window =>
    {
        var label = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_Label");
        var help = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Name == "PART_MessageText");
        Assert.Equal(label.TranslatePoint(default, window)!.Value.X, help.TranslatePoint(default, window)!.Value.X, 0.5);
        return Task.CompletedTask;
    });
}
