using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

/// <summary>Rangbalken und Liste der Auffälligkeiten (Design-Brief 5.33, 5.34): Verhalten und Namen; Farben und Abstände prüfen die Token- und Scan-Tests.</summary>
public sealed class DashboardControlTests
{
    private static Task<bool> Run(Func<Task> body) => ViewTests.Session.Dispatch(async () =>
    {
        await body();
        return true;
    }, CancellationToken.None);

    private static Window Host(Control content)
    {
        var window = new Window { Width = 600, Height = 500, Content = content };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Task Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        return Task.CompletedTask;
    }

    private static double FillShare(Control bars, int row)
    {
        var track = bars.GetVisualDescendants().OfType<Grid>().Where(g => g.Name == "RankTrack").ElementAt(row);
        var fill = track.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "RankFill");
        return fill.Bounds.Width / track.Bounds.Width;
    }

    [Fact]
    public Task Rangbalken_teilen_eine_Skala_und_MaxValue_ersetzt_den_groessten_Wert() => Run(async () =>
    {
        // Given drei Zeilen mit 80, 40 und 0
        var bars = new RankBars { Rows = [new("A", 80, "80"), new("B", 40, "40"), new("C", 0, "0")] };
        var window = Host(bars);
        await Settle();

        // Then füllt der größte Wert die Breite, der halbe die Hälfte, null nichts
        Assert.Equal(1, FillShare(bars, 0), 0.01);
        Assert.Equal(0.5, FillShare(bars, 1), 0.01);
        Assert.Equal(0, FillShare(bars, 2), 0.01);

        // When die Skala auf 100 gesetzt ist
        bars.MaxValue = 100;
        window.UpdateLayout();

        // Then füllen 80 und 40 vier Fünftel und zwei Fünftel
        Assert.Equal(0.8, FillShare(bars, 0), 0.01);
        Assert.Equal(0.4, FillShare(bars, 1), 0.01);
        window.Close();
    });

    [Fact]
    public Task Rangbalken_zeigen_hoechstens_acht_Zeilen_den_Mehr_Link_nur_mit_Text_und_das_Warnzeichen_nur_bei_Markierung() => Run(async () =>
    {
        // Given zehn Zeilen, die dritte markiert, ohne Text für den Mehr-Link
        var rows = Enumerable.Range(1, 10).Select(i => new RankBar($"P{i}", 11 - i, $"{11 - i}", Flagged: i == 3)).ToList();
        var bars = new RankBars { Rows = rows };
        var window = Host(bars);
        await Settle();
        var more = bars.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RankMore");

        // Then stehen acht Zeilen da, nur eine mit Warnzeichen, und der Link fehlt
        Assert.Equal(RankBars.MaxRows, bars.GetVisualDescendants().OfType<Grid>().Count(g => g.Name == "RankTrack"));
        Assert.Single(bars.GetVisualDescendants().OfType<Icon>(), i => i.Name == "RankWarning");
        Assert.False(more.IsVisible);

        // When der Text für den Link gesetzt ist
        bars.MoreLabel = "Alle Personen im Reiter Personal";

        // Then erscheint der Link
        Assert.True(more.IsVisible);
        window.Close();
    });

    [Fact]
    public Task Auffaelligkeiten_Klick_auf_den_Link_gibt_die_Zeile_an_den_Befehl() => Run(async () =>
    {
        // Given zwei Auffälligkeiten
        InsightRow? opened = null;
        var first = new InsightRow("noshow", "No-Show-Quote 8,0 %, Grenzwert 5 %", "noshows", "No-Shows und Stornos");
        var second = new InsightRow("idle", "Auslastung 41 %, Grenzwert 50 %", "staff", "Personal");
        var list = new InsightList { Items = [first, second], OpenCommand = new RelayCommand<InsightRow>(row => opened = row) };
        var window = Host(list);
        await Settle();

        // When die Anwenderin auf den Link der zweiten Zeile klickt
        var link = list.GetVisualDescendants().OfType<Button>().Last(b => b.Name == "InsightLink");
        var at = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        await Settle();

        // Then bekommt der Befehl genau diese Zeile
        Assert.Same(second, opened);
        window.Close();
    });

    [Fact]
    public Task Auffaelligkeiten_ohne_Eintraege_zeigen_den_Leerzustand_statt_der_Liste() => Run(async () =>
    {
        // Given eine leere Liste
        var list = new InsightList { Items = [] };
        var window = Host(list);
        await Settle();

        // Then stehen Haken und Satz da, aber kein Link
        Assert.NotNull(list.GetVisualDescendants().OfType<Grid>().SingleOrDefault(g => g.Name == "InsightEmpty"));
        Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == InsightList.DefaultEmptyText);
        Assert.Empty(list.GetVisualDescendants().OfType<Button>());

        // When ein Fund kommt
        list.Items = [new InsightRow("noshow", "No-Show-Quote 8,0 %, Grenzwert 5 %", "noshows", "No-Shows und Stornos")];

        // Then ersetzt die Zeile den Leerzustand
        Assert.Null(list.GetVisualDescendants().OfType<Grid>().SingleOrDefault(g => g.Name == "InsightEmpty"));
        Assert.Single(list.GetVisualDescendants().OfType<Button>());
        window.Close();
    });

    [Fact]
    public Task Zugaengliche_Namen_von_Listen_Links_und_Balkenzeilen() => Run(async () =>
    {
        // Given eine Liste mit zwei Funden und Rangbalken mit einer gesprochenen und einer gewöhnlichen Zeile
        var insights = new InsightList
        {
            Items =
            [
                new("noshow", "No-Show-Quote 8,0 %, Grenzwert 5 %.", "noshows", "No-Shows und Stornos"),
                new("idle", "Auslastung 41 %", "staff", "Personal"),
            ],
        };
        var bars = new RankBars
        {
            Title = "Auslastung je Person",
            Rows = [new("Lena Huber", 61.5, "61,5 %", Spoken: "Lena Huber: 61,5 % Auslastung"), new("Tom Gruber", 40, "40 %")],
        };
        var window = Host(new StackPanel { Children = { insights, bars } });
        await Settle();

        // Then nennt die Liste die Zahl der Einträge, jeder Link den Fund, und jede Zeile ihren Namen
        Assert.Equal("Das fällt auf, 2 Einträge", ControlAutomationPeer.CreatePeerForElement(insights).GetName());
        Assert.Equal(
            ["No-Show-Quote 8,0 %, Grenzwert 5 %, Einzelheiten unter No-Shows und Stornos", "Auslastung 41 %, Einzelheiten unter Personal"],
            insights.GetVisualDescendants().OfType<Button>().Select(AutomationProperties.GetName));
        Assert.Equal(AutomationControlType.List, ControlAutomationPeer.CreatePeerForElement(bars.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "RankList")).GetAutomationControlType());
        var rowNames = bars.GetVisualDescendants().OfType<Grid>().Where(g => AutomationProperties.GetName(g) is { Length: > 0 }).Select(AutomationProperties.GetName);
        Assert.Equal(["Lena Huber: 61,5 % Auslastung", "Tom Gruber: 40 %"], rowNames);
        window.Close();
    });
}
