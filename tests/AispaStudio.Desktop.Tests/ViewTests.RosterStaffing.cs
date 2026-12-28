using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-102, T-346 (Brief 5.32): Die Besetzung je Tag steht im Wochenplan des Teams bündig unter Kopf und Zeilen, kennzeichnet eine Lücke nie nur mit Farbe, dimmt beim Wählen einer Stunde und fehlt auf der Personenkarte.</summary>
public sealed partial class ViewTests
{
    /// <summary>Lena dienstags 9–17, Marco dienstags 10–18; der Standort ist Montag bis Samstag von 8 bis 19 Uhr offen, „heute“ ist Montag.</summary>
    private static (StubApi Api, RosterSample Roster) StaffingApi()
    {
        var (api, roster) = RosterApi();
        roster.Plan(RosterLena, RosterTuesday, false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(9, 0), new(17, 0)));
        roster.Plan(SpaSample.Marco, RosterTuesday, false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(10, 0), new(18, 0)));
        roster.OpenHours = (8, 19);
        return (api, roster);
    }

    private static StaffingProfile StaffingDay(Window window, string day) =>
        window.GetVisualDescendants().OfType<StaffingProfile>().First(p => p.IsEffectivelyVisible && (AutomationProperties.GetName(p) ?? "").StartsWith($"Besetzung {day}", StringComparison.Ordinal));

    private static bool HasStaffingSection(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Any(c => c.Name == "RosterStaffing" && c.IsEffectivelyVisible);

    private static (double Left, double Right) EdgesIn(Window window, Control control)
    {
        var left = PositionIn(window, control).X;
        return (left, left + control.Bounds.Width);
    }

    // Rot, wenn die Lücke nur noch Farbe trägt (Warndreieck oder Text fehlt), der Name nicht gesprochen klingt, ein geschlossener Tag ein Profil bekommt
    // oder Kopf, Zeile und Besetzung eines Tages nicht dieselben Kanten haben.
    [Theory]
    [InlineData("hell")]
    [InlineData("dunkel")]
    public Task Wochenplan_zeigt_die_Besetzung_je_Tag_buendig_unter_Kopf_und_Zeilen_und_kennzeichnet_die_Luecke_mit_Zeichen(string theme)
    {
        var (api, _) = StaffingApi();
        return Render(theme, "verwaltung-team-wochenplan-besetzung", async (window, main) =>
        {
            await SetSize(window, 1440, 900);
            var team = await OpenWeekPlan(window, main);

            var tuesday = StaffingDay(window, "Di. 20.10.");
            Assert.Equal("Besetzung Di. 20.10.: 2 Personen, 8 bis 9, 18 bis 19 Uhr niemand im Dienst", AutomationProperties.GetName(tuesday));
            var note = tuesday.GetVisualAncestors().OfType<StackPanel>().First().GetVisualDescendants().OfType<Grid>().First(p => p.Classes.Contains("staffnote"));
            Assert.Contains(note.GetVisualDescendants().OfType<Icon>(), i => i.IsEffectivelyVisible);
            Assert.Contains(note.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == UiText.T("roster.timeline.gap", new { hours = "8–9, 18–19" }));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<StaffingProfile>(), p => p.IsEffectivelyVisible && (AutomationProperties.GetName(p) ?? "").Contains("So. 25.10.", StringComparison.Ordinal));
            Assert.True(Shows(window, "geschlossen"));

            var gapText = note.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible);
            Assert.True(gapText.FontSize >= 13, $"Text der Lücke: {gapText.FontSize}");
            Assert.True(tuesday.GetValue(Avalonia.Controls.Documents.TextElement.FontSizeProperty) >= 13, "Zahl im Profil unter 13 px");
            var gapContrast = Contrast(SolidColor(tuesday.TextBrush), SolidColor(tuesday.GapBrush));
            Assert.True(gapContrast >= 4.5, $"Zahl in der Lücke: {gapContrast:0.00}:1");

            // Für Screenreader: eine Tabelle mit Tagen als Spaltenköpfen, je Person eine Zeile mit Zeilenkopf.
            static AutomationControlType RoleOf(Control control)
            {
                var peer = ControlAutomationPeer.CreatePeerForElement(control);
                Assert.True(peer.IsContentElement(), $"{peer.GetName()} fehlt für Screenreader");
                return peer.GetAutomationControlType();
            }

            var table = VisibleNamed<StackPanel>(window, "RosterTable");
            Assert.Equal(AutomationControlType.Table, RoleOf(table));
            var headers = table.GetVisualDescendants().OfType<StackPanel>().Where(c => c.IsEffectivelyVisible && AutomationProperties.GetControlTypeOverride(c) == AutomationControlType.HeaderItem).ToList();
            Assert.All(headers, h => Assert.Equal(AutomationControlType.HeaderItem, RoleOf(h)));
            Assert.Equal(7 + 2, headers.Count);
            Assert.Contains(headers, h => AutomationProperties.GetName(h) == "Lena Huber");
            Assert.All(table.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rrow")), r => Assert.Equal(AutomationControlType.DataItem, RoleOf(r)));

            // Bündig: je Tag liegen Kopf, Zelle und Besetzung auf denselben Kanten (die Besetzung mit dem Innenabstand 6 je Seite).
            var heads = VisibleNamed<ItemsControl>(window, "HeadDays").GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>()
                .Where(c => c.DataContext is ViewModels.RosterHeadViewModel).ToList();
            Assert.Equal(7, heads.Count);
            for (var day = 0; day < 6; day++)
            {
                var head = EdgesIn(window, heads[day]);
                Assert.True(head.Right - head.Left > 100, $"Tag {day} ist nur {head.Right - head.Left:0} breit");
                Assert.True(EdgesIn(window, heads[day + 1]).Left >= head.Right - 0.5, $"Tag {day + 1} liegt nicht rechts von Tag {day}");
                var dayName = ((ViewModels.RosterHeadViewModel)heads[day].DataContext!).Text;
                var cell = EdgesIn(window, RosterCellButton(window, "Lena Huber", dayName));
                var profile = EdgesIn(window, StaffingDay(window, dayName));
                Assert.InRange(Math.Abs(cell.Left - head.Left), 0, 0.5);
                Assert.InRange(Math.Abs(cell.Right - head.Right), 0, 0.5);
                Assert.InRange(Math.Abs(profile.Left - 6 - head.Left), 0, 0.5);
                Assert.InRange(Math.Abs(profile.Right + 6 - head.Right), 0, 0.5);
            }

            return team;
        }, api);
    }

    // Rot, wenn die Pfeiltaste in der Besetzung keine Stunde wählt, Personen ohne Dienst in dieser Stunde nicht gedimmt sind oder Esc die Wahl nicht aufhebt.
    [Fact]
    public Task Wochenplan_Pfeiltaste_in_der_Besetzung_dimmt_wer_nicht_im_Dienst_ist_und_Esc_hebt_es_auf()
    {
        var (api, _) = StaffingApi();
        return Render("hell", "verwaltung-team-wochenplan-besetzung-stunde", async (window, main) =>
        {
            await SetSize(window, 1440, 900);
            var team = await OpenWeekPlan(window, main);
            var rows = window.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rrow") && b.IsEffectivelyVisible).ToList();
            Border Row(string name) => rows.Single(r => r.DataContext is ViewModels.RosterRowViewModel row && row.Name == name);

            var profile = StaffingDay(window, "Di. 20.10.");
            var peer = ControlAutomationPeer.CreatePeerForElement(profile);
            Assert.Equal(AutomationControlType.Slider, peer.GetAutomationControlType());
            profile.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
            Press(window, PhysicalKey.ArrowRight, RawInputModifiers.None);
            await Pump(Settling);

            // 9 bis 10 Uhr: Lena (9–17) im Dienst, Marco (10–18) nicht.
            Assert.Equal("Di. 20.10., 9–10 Uhr: 1 Person", VisibleNamed<TextBlock>(window, "RosterHourReading").Text);
            Assert.Equal((8, 18, 9), (((IRangeValueProvider)peer).Minimum, ((IRangeValueProvider)peer).Maximum, ((IRangeValueProvider)peer).Value));
            Assert.Equal("Di. 20.10., 9–10 Uhr: 1 Person", ((IValueProvider)peer).Value);
            Assert.DoesNotContain("dimmed", Row("Lena Huber").Classes);
            Assert.Contains("dimmed", Row("Marco Berger").Classes);
            await SaveEmptyFrame(window, "verwaltung-team-wochenplan-besetzung-stunde-gewaehlt");

            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);

            Assert.DoesNotContain(rows, r => r.Classes.Contains("dimmed"));
            Assert.False(team.Plan!.HasHourSelection);
            return team;
        }, api);
    }

    // Rot, wenn die Karte einer Person die Besetzung zeigt (auch wenn der Server Zahlen schickt).
    [Fact]
    public Task Personenkarte_zeigt_die_Besetzung_ueber_den_Tag_nie()
    {
        var (api, _) = StaffingApi();
        return Render("hell", "verwaltung-team-karte-dienstplan-ohne-besetzung", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardTab(window, UiText.T("person.card.textBlock4.text"));
            await Pump(Settling);

            Assert.True(team.Card!.Roster!.IsLoaded);
            Assert.True(Named<Control>(window, "RosterSection").IsEffectivelyVisible);
            Assert.False(HasStaffingSection(window));
            return team;
        }, api);
    }

    // Rot, wenn bei Diensten und fehlenden Öffnungszeiten weder Satz noch Weg zur Einstellung unter der Besetzung erscheint.
    [Fact]
    public Task Wochenplan_nennt_bei_der_Besetzung_ohne_Oeffnungszeiten_den_Weg_zur_Einstellung()
    {
        var (api, _) = RosterWeekApi();
        return Render("hell", "verwaltung-team-wochenplan-besetzung-leer", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);

            var hint = VisibleNamed<TextBlock>(window, "RosterStaffingHint");
            Assert.Contains("Öffnungszeiten", hint.Text, StringComparison.Ordinal);
            Assert.Contains(UiText.T("locations.view.title"), hint.Text, StringComparison.Ordinal);
            Assert.True(HasStaffingSection(window));
            Assert.True(PositionIn(window, hint).Y > PositionIn(window, Named<Control>(window, "RosterStaffing")).Y);
            return team;
        }, api);
    }
}
