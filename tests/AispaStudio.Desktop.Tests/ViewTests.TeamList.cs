using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-424: Zählzeile der Personenliste im Team mit „Filter zurücksetzen“.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public async Task Team_Zaehlzeile_zeigt_Filter_zuruecksetzen_nur_mit_Filter_und_die_Liste_springt_nicht()
    {
        try
        {
            await Render("hell", "verwaltung-team-liste-sehr-gross", async (window, main) =>
            {
                var team = await OpenTeam(window, main);
                var bar = Named<ListCountBar>(window, "TeamCountBar");
                var reset = Named<Button>(window, "ListResetButton");
                var list = Named<ListBox>(window, "TeamList");
                var top = TopOf(window, list);
                Assert.False(reset.IsEffectivelyVisible);
                Assert.Equal("6 Personen", bar.Text);

                team.Search = "lena";
                await Pump(Settling);
                Assert.True(reset.IsEffectivelyVisible);
                Assert.Equal("1 von 6 Personen", bar.Text);
                Assert.Equal(top, TopOf(window, list), 0.5);
                Assert.True(RightOf(window, reset) <= RightOf(window, bar) + 0.5, "Der Knopf ragt aus der Zählzeile");
                var label = Named<TextBlock>(window, "ListResetLabel");
                Assert.Equal("Zurücksetzen", label.Text);
                Assert.True(label.Bounds.Width > 0, "Bei „Normal“ steht das Wort nicht neben der Anzahl");
                SaveShot(window, "verwaltung-team-liste-filter", "hell");

                team.Search = "gibtesnicht";
                await Pump(Settling);
                Assert.True(Named<Button>(window, "TeamEmptyResetButton").IsEffectivelyVisible);
                SaveShot(window, "verwaltung-team-liste-leer", "hell");

                ClickCenter(window, reset);
                await Pump(Settling);
                Assert.Equal("", team.Search);
                Assert.False(reset.IsEffectivelyVisible);
                Assert.Equal("TeamSearch", (Focused(window) as Control)?.Name);
                Assert.Equal(top, TopOf(window, list), 0.5);

                // Mindestfenster mit offener Leiste „KI und Hilfe“ bei „Groß“, dann „Sehr groß“: Anzahl und Knopf bleiben ungekürzt in der Spalte.
                team.Search = "lena";
                await SetWindowSize(window, 1100, 680);
                SaveShot(window, "verwaltung-team-liste-klein", "hell");
                var count = Named<TextBlock>(window, "ListCountText");
                var shell = Assert.IsType<ShellViewModel>(main.Content);
                shell.Companion.IsOpen = true;
                foreach (var (size, shot) in new[] { (TextSize.Large, "verwaltung-team-liste-hilfe-gross"), (TextSize.ExtraLarge, "") })
                {
                    ChooseTextSize(main, size);
                    await Pump(Settling);
                    await Pump(Settling);
                    Assert.True(reset.IsEffectivelyVisible, $"{size}: Der Knopf fehlt");
                    Assert.True(RightOf(window, reset) <= RightOf(window, bar) + 0.5, $"{size}: Der Knopf ragt aus der Zählzeile");
                    Assert.True(count.TextLayout.TextLines.Count == 1 && !count.TextLayout.TextLines[0].HasCollapsed, $"{size}: Die Anzahl ist gekürzt");
                    Assert.True(size != TextSize.ExtraLarge || label.Bounds.Width == 0, "Mit „Sehr groß“ steht das Wort statt des Symbols da, obwohl es nicht passt");
                    if (shot.Length > 0)
                    {
                        SaveShot(window, shot, "hell");
                    }
                }
                return team;
            }, TeamApi());
        }
        finally
        {
            await Session.Dispatch(() =>
            {
                ResetTextSize();
                return Task.FromResult(true);
            }, CancellationToken.None);
        }
    }
}
