using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-212: Die Formulare der Personenkarte (Personalakte, Regelungen und Vollmachten, Zuständigkeiten) stehen als Seitenleiste rechts und bleiben beim Rollen stehen (design.md 5.12).</summary>
public sealed partial class ViewTests
{
    /// <summary>Lange Listen in allen drei Abschnitten, damit die Karte rollen muss.</summary>
    private static StubApi LongCardApi()
    {
        var api = DutiesApi();
        var lena = RosterLena.Id;
        var day = new DateOnly(2026, 1, 1);
        return api
            .On($"GET /api/employees/{lena}/hr-file",
                Enumerable.Range(1, 15).Select(i => new HrEntryDto(Guid.NewGuid(), HrEntryKind.Note, day.AddDays(i), $"Anmerkung {i}", null, null, [], null, false, null, false, null)).ToList())
            .On($"GET /api/employees/{lena}/regulations", new StaffRegulationsDto([], [],
                [.. Enumerable.Range(1, 15).Select(i => new StaffPowerDto(Guid.NewGuid(), lena, StaffPowerKind.Safe, $"Tresor {i}", day, null, "Katrin", false))]))
            .On($"GET /api/employees/{lena}/certificates",
                Enumerable.Range(1, 10).Select(i => new StaffCertificateDto(Guid.NewGuid(), lena, $"Kurs {i}", day, null, "Rotes Kreuz", 60, false, false, false)).ToList());
    }

    /// <summary>Bei 1100 × 680, die Karte ganz nach unten gerollt: Die Leiste steht vollständig im Fenster, „Speichern“ fest im Fuß, nichts ist seitlich abgeschnitten.</summary>
    private static async Task AssertFormPanelStays(Window window, SidePanel panel)
    {
        var scroll = Named<ScrollViewer>(window, "CardScroll");
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        await Pump(Settling);

        Assert.True(scroll.Offset.Y > 100, $"gerollt nur {scroll.Offset.Y}");
        Assert.True(panel.IsEffectivelyVisible);
        Assert.DoesNotContain(scroll, panel.GetVisualAncestors());
        Assert.Equal(360, panel.Bounds.Width);
        Assert.True(TopOf(window, panel) >= 0 && BottomOf(window, panel) <= window.Bounds.Height + 0.5, $"Leiste von {TopOf(window, panel)} bis {BottomOf(window, panel)}");
        Assert.True(RightOf(window, panel) <= window.Bounds.Width + 0.5);

        var body = panel.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Classes.Contains("panelbody"));
        TestContext.Current.TestOutputHelper?.WriteLine($"{panel.Name}: Leiste {panel.Bounds.Height:0}, Felder {body.Extent.Height:0} in {body.Viewport.Height:0}");
        Assert.True(body.Viewport.Height >= 120, $"Rollfläche nur {body.Viewport.Height}");
        var save = panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Name == "SaveButton");
        Assert.DoesNotContain(body, save.GetVisualAncestors());
        Assert.True(BottomOf(window, save) <= window.Bounds.Height - 60 + 0.5, $"Speichern bis {BottomOf(window, save)}");

        var parts = body.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c is Button or TextBlock or TextBox or ComboBox or CheckBox).ToList();
        Assert.NotEmpty(parts);
        Assert.All(parts, c => Assert.True(InsideHorizontally(window, c, panel), $"{c.GetType().Name} {c.Name} {(c as TextBlock)?.Text} von {LeftOf(window, c)} bis {RightOf(window, c)}"));
        Assert.All(parts.OfType<TextBlock>(), t => Assert.True(t.Bounds.Width + 0.5 >= t.DesiredSize.Width - t.Margin.Left - t.Margin.Right, $"„{t.Text}“ ist abgeschnitten"));
    }

    /// <summary>Fuß wie in den Lager-Leisten (Brief 5.1): primär und „Verwerfen“ nebeneinander, bei großer Schrift darf er umbrechen, nie über den Rand der Leiste.</summary>
    private static void AssertFormFooter(Window window, SidePanel panel, string saveText, bool oneRow)
    {
        var buttons = panel.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        var save = buttons.Single(b => b.Name == "SaveButton");
        var discard = buttons.Single(b => b.Name == "DiscardButton");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"{panel.Name} „{save.Content}“: primär {LeftOf(window, save):0}–{RightOf(window, save):0}, Verwerfen {LeftOf(window, discard):0}–{RightOf(window, discard):0} (y {TopOf(window, save):0}/{TopOf(window, discard):0}), Leiste bis {RightOf(window, panel):0}");
        Assert.Equal(saveText, save.Content);
        Assert.All(new[] { save, discard }, b => Assert.True(InsideHorizontally(window, b, panel), $"{saveText}: {b.Name} von {LeftOf(window, b)} bis {RightOf(window, b)}"));
        Assert.True(BottomOf(window, discard) <= window.Bounds.Height - 60 + 0.5, $"Verwerfen bis {BottomOf(window, discard)}");
        if (oneRow)
        {
            Assert.Equal(TopOf(window, save), TopOf(window, discard), 0.5);
        }
    }

    [Fact]
    public async Task Personenkarte_die_Formulare_stehen_als_Seitenleiste_mit_festem_Fuss_und_bleiben_beim_Scrollen_sichtbar()
    {
        try
        {
            await Render("hell", "verwaltung-team-karte-formulare", async (window, main) =>
    {
        await SetSize(window, 1600, 900);
        var team = await OpenTeam(window, main);
        var shell = (ShellViewModel)main.Content!;
        await ClickRow(window, "Lena Huber");
        (string Area, string Add, string Panel, string Shot, string? More, string Save)[] forms =
        [
            ("Personalakte", "HrAddConversationButton", "CardHrFilePanel", "personalakte", "HrAddAgreementButton", "Gespräch speichern"),
            ("Personalakte", "HrAddNoteButton", "CardHrFilePanel", "anmerkung", null, "Anmerkung speichern"),
            ("Personalakte", "HrAddWarningButton", "CardHrFilePanel", "verwarnung", null, "Verwarnung speichern"),
            ("Regelungen und Vollmachten", "AddRuleButton", "CardRegulationPanel", "regelungen", null, "Sonderregelung speichern"),
            ("Regelungen und Vollmachten", "AddNoteButton", "CardRegulationPanel", "hinweis", null, "Hinweis speichern"),
            ("Regelungen und Vollmachten", "AddPowerButton", "CardRegulationPanel", "vollmacht", null, "Vollmacht speichern"),
            ("Zuständigkeiten", "AddDutyButton", "CardDutyPanel", "zustaendigkeit", null, "Zuständigkeit speichern"),
            ("Zuständigkeiten", "AddCertificateButton", "CardDutyPanel", "zustaendigkeiten", null, "Zertifikat speichern"),
        ];
        foreach (var form in forms)
        {
            await SetSize(window, 1600, 900);
            await ClickCardTab(window, form.Area);
            await Pump(Settling);
            await ClickButton(window, VisibleNamed<Button>(window, form.Add));
            await Pump(Settling);
            var panel = Named<SidePanel>(window, form.Panel);
            Assert.True(panel.IsEffectivelyVisible);
            if (form.More is { } more)
            {
                await ClickButton(window, VisibleNamed<Button>(window, more));
                await Pump(Settling);
            }

            SaveShot(window, $"verwaltung-team-karte-{form.Shot}-leiste-breit", "hell");
            await SetMinimumWindow(window, shell);
            SaveShot(window, $"verwaltung-team-karte-{form.Shot}-leiste-1100", "hell");
            await AssertFormPanelStays(window, panel);
            // Neben „Speichern“ der Karte nennt der primäre Knopf der Leiste seinen Gegenstand
            AssertFormFooter(window, panel, form.Save, oneRow: true);
            await SetSize(window, 1440, 900);
            SaveShot(window, $"verwaltung-team-karte-{form.Shot}-leiste-1440", "hell");
            await SetMinimumWindow(window, shell);
            ChooseTextSize(main, TextSize.ExtraLarge);
            await Pump(Settling);
            await Pump(Settling);
            SaveShot(window, $"verwaltung-team-karte-{form.Shot}-leiste-sehr-gross-1100", "hell");
            AssertFormFooter(window, panel, form.Save, oneRow: false);
            ChooseTextSize(main, TextSize.Normal);
            await Pump(Settling);

            await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Name == "DiscardButton"));
            await Pump(Settling);
            Assert.False(panel.IsEffectivelyVisible);
            Assert.Null(main.DialogHost.Current);
        }

        return team;
    }, LongCardApi());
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

    [Fact]
    public Task Team_Leisten_geben_nach_Esc_und_Abbrechen_den_Fokus_an_dieselbe_Stelle_zurueck() => Render("hell", "verwaltung-team-leisten-fokus", async (window, main) =>
    {
        await SetSize(window, 1600, 900);
        var team = await OpenTimes(window, main);
        var results = new List<(bool Kept, string Text)>();

        await ClickTimesCell(window, "Lena Huber", "Fr.");
        await TypeIntoReason(window, "Nachtrag");
        results.Add(await FocusAfterEscAndCancel(window, main, Named<SidePanel>(window, "TimesDayPanel")));
        team.Times!.Day!.Discard();
        team.Times.IsDayOpen = false;
        await Pump(Settling);

        await ClickSection(window, "Personen");
        await ClickRow(window, "Lena Huber");
        await ClickCardTab(window, "Zeiten");
        await ClickTimesCell(window, "Lena Huber", "Fr.");
        await TypeIntoReason(window, "Nachtrag");
        results.Add(await FocusAfterEscAndCancel(window, main, Named<SidePanel>(window, "CardDayPanel")));
        team.Card!.Times!.Day!.Discard();
        team.Card.Times.IsDayOpen = false;
        await Pump(Settling);

        (string Area, string Add, string Panel, string Field)[] forms =
        [
            ("Zuständigkeiten", "AddCertificateButton", "CardDutyPanel", "IssuedByField"),
            ("Personalakte", "HrAddNoteButton", "CardHrFilePanel", "HrTextField"),
            ("Regelungen und Vollmachten", "AddNoteButton", "CardRegulationPanel", "NoteTextField"),
        ];
        foreach (var form in forms)
        {
            await ClickCardTab(window, form.Area);
            await ClickButton(window, VisibleNamed<Button>(window, form.Add));
            await Pump(Settling);
            var panel = Named<SidePanel>(window, form.Panel);
            await TypeInto(window, panel.GetVisualDescendants().OfType<TextBox>().First(b => b.IsEffectivelyVisible && b.Name == form.Field), "Probe");
            results.Add(await FocusAfterEscAndCancel(window, main, panel));
            await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Name == "DiscardButton"));
            await Pump(Settling);
            Assert.False(panel.IsEffectivelyVisible);
        }

        Assert.True(results.All(r => r.Kept), string.Join(Environment.NewLine, results.Select(r => r.Text)));
        return team;
    }, LongCardApi());

    /// <summary>Nach der Eingabe mit Tab ins nächste Feld (das erste Esc im geänderten Feld nähme nur den Text zurück), dort Esc und in der Rückfrage „Abbrechen“: Wo steht der Fokus?</summary>
    private static async Task<(bool Kept, string Text)> FocusAfterEscAndCancel(Window window, MainViewModel main, SidePanel panel)
    {
        Press(window, PhysicalKey.Tab);
        await Pump(Settling);
        var before = Assert.IsAssignableFrom<Control>(Focused(window));
        Assert.True(panel.IsVisualAncestorOf(before), $"{panel.Name}: Fokus vor Esc außerhalb der Leiste, {DescribeFocus(before)}");
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.True(main.DialogHost.HasDialog, $"{panel.Name}: keine Rückfrage nach Esc auf {DescribeFocus(before)}");
        return await FocusAfterCancel(window, main, panel, before, panel.Name!);
    }

    /// <summary>„Abbrechen“ in der offenen Rückfrage (Esc); der Fokus soll wieder auf <paramref name="before"/> stehen.</summary>
    private static async Task<(bool Kept, string Text)> FocusAfterCancel(Window window, MainViewModel main, SidePanel panel, Control before, string step)
    {
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(main.DialogHost.HasDialog);
        Assert.True(panel.IsEffectivelyVisible);
        var after = Focused(window) as Control;
        var text = $"{step}: vorher {DescribeFocus(before)}, nachher {DescribeFocus(after)}, in der Leiste: {(after is not null && panel.IsVisualAncestorOf(after) ? "ja" : "nein")}";
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        return (ReferenceEquals(before, after), text);
    }

    private static string DescribeFocus(Control? control) =>
        control is null ? "nichts" : $"{control.GetType().Name} {control.Name} „{AutomationProperties.GetName(control) ?? (control as ContentControl)?.Content?.ToString()}“";
}
