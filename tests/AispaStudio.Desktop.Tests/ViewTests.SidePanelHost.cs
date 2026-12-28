using AispaStudio.Desktop.Controls;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Platz für die Seitenleisten einer Verwaltungsmaske (Design-Brief 5.12, T-212): neben dem Inhalt oder darüber, und der Fokus beim Öffnen.</summary>
public sealed partial class ViewTests
{
    private static SidePanelHost HostWithPanel(bool open) => new()
    {
        MinContentWidth = 600,
        Children = { new Border(), new SidePanel { Title = "Leiste", Body = new TextBox(), IsOpen = open } },
    };

    private static (Control Content, SidePanel Panel) HostParts(Window window)
    {
        var host = (SidePanelHost)window.Content!;
        return (host.Children[0], (SidePanel)host.Children[1]);
    }

    [Fact]
    public Task Seitenleiste_laesst_den_Fokus_den_ein_Formular_beim_Oeffnen_in_ihr_gesetzt_hat()
    {
        TextBox? second = null;
        return InWindow("hell", () =>
        {
            second = new TextBox();
            return new SidePanel { Title = "Leiste", Body = new StackPanel { Children = { new TextBox(), second } } };
        }, 600, 500, async window =>
        {
            ((SidePanel)window.Content!).IsOpen = true;
            // Wie der Fokuswunsch eines Formulars: nach dem Layout, aber vor dem nachgelagerten Fokussieren der Leiste.
            Dispatcher.UIThread.Post(() => second!.Focus(), DispatcherPriority.Loaded);
            await Pump(Settling);
            Assert.Same(second, Focused(window));
        });
    }

    [Fact]
    public Task Leistenplatz_stellt_die_offene_Leiste_neben_den_Inhalt_wenn_dieser_breit_genug_bleibt() => InWindow("hell", () => HostWithPanel(true), 1000, 500, window =>
    {
        var (content, panel) = HostParts(window);
        Assert.Equal(new Rect(0, 0, 640, 500), content.Bounds);
        Assert.Equal(new Rect(640, 0, 360, 500), panel.Bounds);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Leistenplatz_legt_die_Leiste_im_schmalen_Fenster_rechts_ueber_den_Inhalt_und_stellt_sie_beim_Verbreitern_daneben() =>
        InWindow("hell", () => HostWithPanel(true), 900, 500, async window =>
        {
            var (content, panel) = HostParts(window);
            Assert.Equal(new Rect(0, 0, 900, 500), content.Bounds);
            Assert.Equal(new Rect(540, 0, 360, 500), panel.Bounds);

            window.Width = 960;
            await Pump();
            Assert.Equal(600, content.Bounds.Width);
            Assert.Equal(600, panel.Bounds.X);
        });

    [Fact]
    public Task Leistenplatz_legt_die_Leiste_nicht_ueber_den_Inhalt_wenn_das_Runden_einen_Bruchteil_kostet() =>
        InWindow("hell", () =>
        {
            var host = HostWithPanel(true);
            host.ReplacesContent = true;
            // Handtest T-304 bei 175 %: Die Leiste lässt dem Inhalt genau die Mindestbreite, das Runden auf Bildpunkte macht sie einen Bruchteil breiter.
            // Der Rand von 0,6 stellt das nach: Die Leiste braucht etwas mehr als ihre eigene Breite.
            host.Children[1].Margin = new Thickness(0.6, 0, 0, 0);
            return host;
        }, 960, 500, window =>
        {
            var (content, panel) = HostParts(window);
            Assert.True(!content.IsVisible || content.Bounds.Right <= panel.Bounds.X, $"Inhalt bis {content.Bounds.Right}, Leiste ab {panel.Bounds.X}");
            return Task.CompletedTask;
        });

    [Fact]
    public Task Leistenplatz_ersetzt_auf_Wunsch_den_Inhalt_im_schmalen_Fenster_und_stellt_die_Leiste_im_breiten_daneben() =>
        InWindow("hell", () =>
        {
            var host = HostWithPanel(true);
            host.ReplacesContent = true;
            return host;
        }, 900, 500, async window =>
        {
            var (content, panel) = HostParts(window);
            var back = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PanelBackButton");
            Assert.False(content.IsVisible);
            Assert.Equal(new Rect(0, 0, 900, 500), panel.Bounds);
            Assert.True(back.IsEffectivelyVisible);

            window.Width = 960;
            await Pump();
            Assert.True(content.IsVisible);
            Assert.Equal(new Rect(0, 0, 600, 500), content.Bounds);
            Assert.Equal(new Rect(600, 0, 360, 500), panel.Bounds);
            Assert.False(back.IsEffectivelyVisible);

            window.Width = 900;
            await Pump();
            ClickCenter(window, back);
            await Pump();
            Assert.False(panel.IsOpen);
            Assert.True(content.IsVisible);
            Assert.Equal(900, content.Bounds.Width);
        });

    [Fact]
    public Task Leistenplatz_gibt_dem_Inhalt_ohne_offene_Leiste_die_volle_Breite() => InWindow("hell", () => HostWithPanel(false), 1000, 500, async window =>
    {
        var (content, panel) = HostParts(window);
        Assert.Equal(1000, content.Bounds.Width);

        panel.IsOpen = true;
        await Pump();
        Assert.Equal(640, content.Bounds.Width);

        panel.IsOpen = false;
        await Pump();
        Assert.Equal(1000, content.Bounds.Width);
    });

    [Fact]
    public Task Leistenkopf_stellt_jede_Aktion_auf_die_Mitte_des_Kreuzes() => InWindow("hell", () => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            new SidePanel { Title = "Hilfe", HeaderAction = new HelpButton { Margin = new Thickness(0, 0, 4, 0) }, IsOpen = true },
            new SidePanel { Title = "Mehr", HeaderAction = new MoreMenuButton(), IsOpen = true },
            new SidePanel { Title = "Beide", HeaderAction = new StackPanel { Orientation = Orientation.Horizontal, Children = { new MoreMenuButton(), new HelpButton() } }, IsOpen = true },
            new SidePanel { Title = "Knopf", HeaderAction = new Button { Content = "Neu beginnen" }, IsOpen = true },
        },
    }, 1440, 300, window =>
    {
        var off = new List<string>();
        foreach (var panel in window.GetVisualDescendants().OfType<SidePanel>())
        {
            var header = panel.GetVisualDescendants().OfType<SidePanelHeader>().Single();
            var close = header.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Schließen");
            var actions = header.GetVisualDescendants().OfType<Button>().Where(b => b != close && b.IsEffectivelyVisible).ToList();
            Assert.NotEmpty(actions);
            off.AddRange(actions.Where(a => Math.Abs(CenterY(window, a) - CenterY(window, close)) > 1)
                .Select(a => $"{panel.Title}: Aktion {CenterY(window, a):F1}, Kreuz {CenterY(window, close):F1}"));
        }

        Assert.True(off.Count == 0, string.Join(Environment.NewLine, off));
        return Task.CompletedTask;
    }, "leistenkopf-aktionen");

    private static double CenterY(Window window, Control control) => TopOf(window, control) + control.Bounds.Height / 2;
}
