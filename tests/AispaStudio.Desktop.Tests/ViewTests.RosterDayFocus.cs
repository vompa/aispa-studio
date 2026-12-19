using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 99, Prüfbefunde: dieselbe Zelle noch einmal anklicken, Fokus beim Öffnen und nach abgelehntem Speichern (masken.md, R8 und R13), Abstände und Breite der Tabellenzellen.</summary>
public sealed partial class ViewTests
{
    private static string? FocusedName(Window window) => Focused(window) is Control focused ? AutomationProperties.GetName(focused) : null;

    /// <summary>Das erste Eingabefeld des Tages in der Reihenfolge am Bildschirm; die Art-Leiste ist ein Umschalter und zählt nicht.</summary>
    private static Control FirstField(Window window, string editor) =>
        VisibleNamed<Control>(window, editor).GetVisualDescendants().OfType<Control>().First(c => c.IsEffectivelyVisible && c is ComboBox or TextBox);

    [Fact]
    public Task Wochenplan_Zelle_Fokus_zweiter_Klick_ohne_Rueckfrage_und_Fokus_nach_abgelehntem_Speichern()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-wochenplan-fokus", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            var table = window.GetVisualDescendants().OfType<Control>().First(c => c.Name == "RosterTable" && c.IsEffectivelyVisible);
            var scroll = table.GetVisualAncestors().OfType<ScrollViewer>().First();
            Assert.True(scroll.Extent.Width <= scroll.Viewport.Width, $"Tabelle {scroll.Extent.Width}, Platz {scroll.Viewport.Width}");

            await ClickCell(window, "Lena Huber", "Di.");
            Assert.Same(FirstField(window, "DayEditor"), Focused(window));
            Assert.IsType<ComboBox>(Focused(window));

            await ClickCell(window, "Lena Huber", "Mi.");
            Assert.Equal("Lena Huber, Mi. 21.10.", Named<TextBlock>(window, "DayHeading").Text);
            Assert.Same(FirstField(window, "DayEditor"), Focused(window));

            await ClickCell(window, "Lena Huber", "Di.");
            await TypeInto(window, "DayNote", "Dienst getauscht");
            await ClickCell(window, "Lena Huber", "Di.");
            Assert.Equal("Dienst getauscht", Named<TextBox>(window, "DayNote").Text);
            Assert.True(team.HasUnsavedChanges);
            Assert.Null(main.DialogHost.Current);

            foreach (var (start, end, field) in new (int? Start, int? End, string Field)[] { (null, 17, "Dienst 1 Beginn"), (9, null, "Dienst 1 Ende"), (18, 17, "Dienst 1 Beginn") })
            {
                var shift = team.Plan!.Day!.Shifts[0];
                shift.Start = start is { } s ? new TimeOnly(s, 0) : null;
                shift.End = end is { } e ? new TimeOnly(e, 0) : null;
                // Wie beim ersten Durchlauf steht der Fokus vorher in der Notiz, nicht noch im Feld des letzten Fehlers.
                Named<TextBox>(window, "DayNote").Focus(Avalonia.Input.NavigationMethod.Tab);
                await Pump();
                PressSave(window);
                await Pump(Settling);
                Assert.True(team.HasUnsavedChanges);
                Assert.Equal(field, FocusedName(window));
            }

            return team;
        }, api);
    }

    [Fact]
    public Task Zeiten_Zelle_Fokus_im_Beginn_zweiter_Klick_ohne_Rueckfrage_und_Fokus_nach_abgelehntem_Speichern()
    {
        var (api, _, _) = TimesApi();
        return Render("hell", "verwaltung-team-zeiten-fokus", async (window, main) =>
        {
            var team = await OpenTimes(window, main);
            await ClickTimesCell(window, "Lena Huber", "Mi.");
            Assert.Equal("Beginn", FocusedName(window));

            await TypeIntoVisibleTime(window, "Ende", "13:00");
            team.Times!.Day!.Start = null;
            await Pump(Settling);
            Assert.NotEqual("Beginn", FocusedName(window));
            PressSave(window);
            await Pump(Settling);
            Assert.Equal("Beginn", FocusedName(window));

            await TypeIntoReason(window, "Stempeln vergessen");
            await ClickTimesCell(window, "Lena Huber", "Mi.");
            Assert.Equal("Stempeln vergessen", VisibleNamed<TextBox>(window, "TimeReason").Text);
            Assert.True(team.HasUnsavedChanges);
            Assert.Null(main.DialogHost.Current);
            return team;
        }, api);
    }

    [Fact]
    public Task Zeiten_Abschnitt_aendern_setzt_den_Fokus_in_den_Beginn_und_Speichern_ohne_Grund_in_den_Grund()
    {
        var (api, _, _) = TimesApi();
        return Render("hell", "verwaltung-team-zeiten-fokus-aendern", async (window, main) =>
        {
            var team = await OpenTimes(window, main);
            await ClickTimesCell(window, "Lena Huber", "Di.");
            Assert.NotEqual("Beginn", FocusedName(window));

            var change = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Abschnitt 09:00–12:30 ändern");
            await ClickButton(window, change);
            Assert.Equal("Beginn", FocusedName(window));

            await TypeIntoVisibleTime(window, "Ende", "13:00");
            PressSave(window);
            await Pump(Settling);
            Assert.Same(VisibleNamed<TextBox>(window, "TimeReason"), Focused(window));
            return team;
        }, api);
    }

    private static void AssertRoomyCell(ContentControl cell)
    {
        Assert.Equal(new Thickness(12, 8), cell.Padding);
        Assert.Equal(new Thickness(4), cell.Margin);
    }

    /// <summary>Eine Textzeile ist nicht umgebrochen, wenn sie nicht höher ist als zwei halbe Zeilen, und nicht abgeschnitten, wenn sie in ihre Zelle passt.</summary>
    private static void AssertOneLine(TextBlock text, Control cell)
    {
        Assert.True(text.Bounds.Height < 2 * text.FontSize, $"„{text.Text}“ ist {text.Bounds.Height} hoch");
        Assert.True(text.Bounds.Width <= cell.Bounds.Width, $"„{text.Text}“ ist breiter als die Zelle");
    }

    [Fact]
    public Task Given_der_Wochenplan_When_er_auf_der_Karte_steht_Then_haben_die_Zellen_die_Abstaende_und_die_Flaeche_von_heute_liegt_unter_der_Zelle_von_heute()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-karte-dienstplan-abstaende", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardTab(window, "Dienstplan und Abwesenheit");
            await Pump(Settling);

            var cell = RosterCellButton(window, "Lena Huber", "Di.");
            // Seit T-346 liegt der Dienst als Balken auf der Achse des Tages: Innenabstand je Tag 0/6 (Brief 5.32), kein Rand, damit die Achse in Kopf und Zeile gleich liegt; die Zeit bricht nicht um.
            Assert.Equal(new Thickness(6, 0), cell.Padding);
            Assert.Equal(new Thickness(0), cell.Margin);
            AssertOneLine(cell.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "9–17"), cell);
            var table = window.GetVisualDescendants().OfType<Control>().First(c => c.Name == "RosterTable" && c.IsEffectivelyVisible);
            var scroll = table.GetVisualAncestors().OfType<ScrollViewer>().First();
            Assert.True(scroll.Extent.Width >= table.Bounds.Width);

            var stripe = window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("dayback") && b.Classes.Contains("today") && b.IsEffectivelyVisible);
            var today = RosterCellButton(window, "Lena Huber", "Mo.");
            var stripeLeft = stripe.TranslatePoint(new Point(0, 0), window)!.Value.X;
            var cellLeft = today.TranslatePoint(new Point(0, 0), window)!.Value.X;
            Assert.InRange(Math.Abs(cellLeft - stripeLeft), 0, 0.5);
            Assert.InRange(Math.Abs(stripe.Bounds.Width - today.Bounds.Width), 0, 0.5);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_die_Zeiten_When_sie_auf_der_Karte_stehen_Then_haben_die_Zellen_die_Abstaende_und_die_Zeile_bricht_nicht_um()
    {
        var (api, _, _) = TimesApi();
        return Render("hell", "verwaltung-team-karte-zeiten-abstaende", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardTab(window, "Zeiten");
            await Pump(Settling);

            var cell = TimesCellButton(window, "Lena Huber", "Di.");
            AssertRoomyCell(cell);
            AssertOneLine(cell.GetVisualDescendants().OfType<TextBlock>().First(t => (t.Text ?? "").StartsWith("8 / ", StringComparison.Ordinal)), cell);
            return team;
        }, api);
    }
}
