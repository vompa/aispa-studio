using AispaStudio.Contracts;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R07 Slice 142 (Ä350), T-346: die lesbare Woche im Dienstplan, gemessen im gezeichneten Bild beider Farbschemata: Kontrast von Dienst- und Abwesenheitsbalken, gestrichelter Entwurfsrand, Stand mit Entwurf, Stunden beim Namen, Klick durch den Balken.</summary>
public sealed partial class ViewTests
{
    private static (StubApi Api, RosterSample Roster) RosterWeekApi()
    {
        var (api, roster) = RosterApi();
        roster.Plan(RosterLena, RosterTuesday, true, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(17, 0)));
        roster.PlanVacation(RosterLena, RosterTuesday.AddDays(1), RosterTuesday.AddDays(3));
        return (api, roster);
    }

    private static Color SolidColor(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    [Theory]
    [InlineData("hell")]
    [InlineData("dunkel")]
    public Task Verwaltung_Team_Wochenplan_Dienst_und_Abwesenheit_haben_mindestens_4_5_zu_1_Kontrast(string theme)
    {
        var (api, roster) = RosterWeekApi();
        // Heute (Mo.) ein Entwurf für Marco: Dienst auf accent mit gestricheltem Rand.
        roster.Plan(SpaSample.Marco, RosterTuesday.AddDays(-1), true, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(17, 0)));
        return Render(theme, "verwaltung-team-wochenplan-woche", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);

            var time = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == "9–17");
            var chip = time.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("shift"));
            var chipContrast = Contrast(SolidColor(time.Foreground), SolidColor(chip.Background));
            Assert.True(chipContrast >= 4.5, $"Zeit im Chip: {chipContrast:0.00}:1");

            var label = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == "Urlaub Mi–Fr");
            var bar = label.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("abspill"));
            var barContrast = Contrast(SolidColor(label.Foreground), SolidColor(bar.Background));
            Assert.True(barContrast >= 4.5, $"Text im Balken: {barContrast:0.00}:1");

            // Heute: Pille im Kopf und Dienstbalken auf accent mit der Schrift on-accent; ein fehlender Schlüssel fiele still auf Schwarz zurück.
            var pill = window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("todaypill") && b.IsEffectivelyVisible);
            var pillText = pill.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible);
            var pillContrast = Contrast(SolidColor(pillText.Foreground), SolidColor(pill.Background));
            Assert.True(pillContrast >= 4.5, $"Pille „Heute“: {pillContrast:0.00}:1");
            var todayShift = window.GetVisualDescendants().OfType<Panel>().Where(p => p.Classes.Contains("cellbody") && p.Classes.Contains("today") && p.IsEffectivelyVisible)
                .SelectMany(p => p.GetVisualDescendants().OfType<Border>()).First(b => b.Classes.Contains("shift"));
            var todayTime = todayShift.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible);
            var todayContrast = Contrast(SolidColor(todayTime.Foreground), SolidColor(todayShift.Background));
            Assert.True(todayContrast >= 4.5, $"Dienst heute: {todayContrast:0.00}:1");

            // Der Tooltip gehört zum Balken: dessen Textfarbe darf nicht in ihn wirken, sonst steht dunkle Schrift auf dunklem Grund.
            foreach (var shift in new[] { chip, todayShift })
            {
                ToolTip.SetIsOpen(shift, true);
                await Pump();
                var popup = window.GetVisualDescendants().OfType<ToolTip>().Single(t => Equals(t.Content, ToolTip.GetTip(shift)));
                var tipText = popup.GetVisualDescendants().OfType<TextBlock>().Single();
                var tipContrast = Contrast(SolidColor(tipText.Foreground), SolidColor(popup.Background));
                Assert.True(tipContrast >= 4.5, $"Tooltip „{tipText.Text}“: {tipContrast:0.00}:1");
                ToolTip.SetIsOpen(shift, false);
                await Pump();
            }
            return team;
        }, api);
    }

    // Rot, wenn die Balken eines geteilten Dienstes übereinander liegen oder aus der Zelle ragen (ShiftLane) – im Mindestfenster mit fünf Personen und Öffnungszeiten.
    [Fact]
    public Task Wochenplan_im_Mindestfenster_mit_fuenf_Personen_zeigt_den_geteilten_Dienst_als_zwei_getrennte_Balken_in_der_Zelle()
    {
        var api = TeamApi();
        var roster = new RosterSample(api, SpaSample.Vienna, SpaSample.Day, RosterLena, SpaSample.Marco, SpaSample.Sophie, SpaSample.Malee, SpaSample.Siriporn) { OpenHours = (9, 19) };
        for (var day = 0; day < 6; day++)
        {
            roster.Plan(SpaSample.Marco, RosterTuesday.AddDays(day - 1), false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(10, 0), new(19, 0)));
        }

        roster.Plan(RosterLena, RosterTuesday, false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(17, 0)));
        roster.Plan(SpaSample.Sophie, RosterTuesday, false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(12, 0)),
            new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(15, 0), new(19, 0)));
        roster.Plan(SpaSample.Malee, RosterTuesday, false, new RosterEntry(RosterKind.Work, SpaSample.Salzburg.Id, new(10, 0), new(16, 0)));
        roster.Plan(SpaSample.Siriporn, RosterTuesday.AddDays(-1), false, new RosterEntry(RosterKind.Sick, null, null, null));
        roster.Plan(SpaSample.Siriporn, RosterTuesday, false, new RosterEntry(RosterKind.Sick, null, null, null));
        roster.Plan(SpaSample.Siriporn, RosterTuesday.AddDays(2), true, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(15, 0)));
        return Render("hell", "verwaltung-team-wochenplan-1100-fuenf", async (window, main) =>
        {
            await SetSize(window, 1100, 680);
            var team = await OpenWeekPlan(window, main);

            var title = VisibleNamed<TextBlock>(window, "WeekTitleText");
            Assert.False(title.TextLayout.TextLines.Any(l => l.HasCollapsed), $"Wochentitel gekürzt: {title.Bounds.Width}");
            var cell = RosterCellButton(window, "Sophie Gruber", "Di.");
            var bars = cell.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("shift") && b.IsEffectivelyVisible)
                .Select(b => (Left: PositionIn(window, b).X, Right: PositionIn(window, b).X + b.Bounds.Width)).OrderBy(b => b.Left).ToList();
            Assert.Equal(2, bars.Count);
            Assert.True(bars[0].Right <= bars[1].Left + 1, $"Balken überlappen: {bars[0]} und {bars[1]}");
            var left = PositionIn(window, cell).X;
            Assert.All(bars, b => Assert.InRange(b.Left, left, left + cell.Bounds.Width - b.Right + b.Left));
            return team;
        }, api);
    }

    // T-039 (Ä372), seit T-100 mit Ressourcen statt Personenfarbe, seit T-346 als Balken auf accent-soft (heute accent); beim Umschalten des Farbschemas zur Laufzeit (auch „System“) müssen Fläche und Schrift mitgehen.
    [Fact]
    public Task Verwaltung_Team_Wochenplan_Dienstbalken_folgt_dem_Farbschema_beim_Umschalten()
    {
        var (api, _) = RosterWeekApi();
        return Render("hell", "verwaltung-team-wochenplan-umschalten", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            var time = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == "9–17");
            var chip = time.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("shift"));
            var light = SolidColor(chip.Background);

            Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
            await Pump(Settling);
            var dark = SolidColor(chip.Background);
            var ink = SolidColor(time.Foreground);
            Assert.NotEqual(light, dark);
            Assert.True(Contrast(ink, dark) >= 4.5, $"Zeit im dunklen Chip: {Contrast(ink, dark):0.00}:1");
            Assert.True(Contrast(dark, Colors.White) > Contrast(light, Colors.White), $"Chipfläche im Dunkel {dark} nicht dunkler als im Hellen {light}");

            Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
            await Pump(Settling);
            Assert.Equal(light, SolidColor(chip.Background));
            return team;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Team_Wochenplan_zeigt_Entwurf_im_Stand_gestrichelten_Rand_und_Stunden_beim_Namen()
    {
        var (api, _) = RosterWeekApi();
        return Render("hell", "verwaltung-team-wochenplan-entwurf", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);

            Assert.EndsWith(" · 1 Entwurf, noch nicht veröffentlicht", VisibleNamed<TextBlock>(window, "RosterStatus").Text, StringComparison.Ordinal);
            var publish = window.GetVisualDescendants().OfType<Button>().First(b => b.Name == "PublishButton");
            Assert.True(publish.IsEffectivelyVisible);
            Assert.Equal("Veröffentlichen", publish.Content);
            var edge = Assert.Single(window.GetVisualDescendants().OfType<Rectangle>(), r => r.Classes.Contains("draft") && r.IsEffectivelyVisible);
            Assert.NotEmpty(edge.StrokeDashArray!);
            var hours = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Name == "RosterHours").Text!;
            Assert.Matches(@"^8 .*h$", hours);
            Assert.False(Shows(window, "Grau: Wochenarbeitszeit"));
            return team;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Team_Wochenplan_Klick_auf_einen_Urlaubstag_oeffnet_trotz_Balken_genau_diesen_Tag()
    {
        var (api, _) = RosterWeekApi();
        return Render("hell", "verwaltung-team-wochenplan-balken-klick", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);

            await ClickCell(window, "Lena Huber", "Do.");

            var day = Assert.IsType<ViewModels.RosterDayEditorViewModel>(team.Plan!.Day);
            Assert.Equal(RosterTuesday.AddDays(2), day.Date);
            return team;
        }, api);
    }
}
