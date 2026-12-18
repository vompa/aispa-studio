using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Gemeinsame Breite der Seitenleisten (Design-Brief 5.12, T-341): Mindestbreite und je Arbeitsplatz gemerkt.</summary>
public sealed class SidePanelWidthTests
{
    [Fact]
    public void Breite_ist_mindestens_360_und_wird_je_Arbeitsplatz_gemerkt()
    {
        var store = new MemorySettingsStore();
        var layout = new SidePanelLayout(store);

        layout.Width = 200;
        Assert.Equal(360, layout.Width);

        layout.Width = 480;
        layout.IsWide = true;
        layout.Save();

        var next = new SidePanelLayout(store);
        Assert.Equal((480d, true), (next.Width, next.IsWide));
    }
}
