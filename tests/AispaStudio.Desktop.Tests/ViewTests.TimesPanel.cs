using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-212: Der geöffnete Tag der Zeiten steht als Seitenleiste rechts und bleibt beim Rollen stehen (design.md 5.12), in der Ansicht „Zeiten“ und auf der Personenkarte.</summary>
public sealed partial class ViewTests
{
    /// <summary>Lange Zeitenliste (25 weitere Personen) und acht Abschnitte für Lena am Dienstag, damit Liste und Leiste rollen müssen.</summary>
    private static StubApi LongTimesApi()
    {
        var api = TeamApi();
        var others = Enumerable.Range(1, 25).Select(i => RosterLena with { Id = Guid.NewGuid(), DisplayName = $"Person {i:00}" });
        var roster = new RosterSample(api, SpaSample.Vienna, SpaSample.Day, [RosterLena, .. others]);
        foreach (var hour in Enumerable.Range(7, 8))
        {
            roster.AddRecord(RosterLena, TimesTuesday, new TimeOnly(hour, 0), new TimeOnly(hour, 45), TimeRecordSource.Manual);
        }

        return api;
    }

    /// <summary>Bei 1100 × 680, die Seite darunter ganz nach unten gerollt: Die Leiste steht vollständig im Fenster, der Fuß bleibt fest, keine Zeile ist seitlich abgeschnitten.</summary>
    private static async Task AssertDayPanelStays(Window window, string panelName, string scrollName)
    {
        var panel = Named<SidePanel>(window, panelName);
        await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddTimeButton"));
        var scroll = Named<ScrollViewer>(window, scrollName);
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        await Pump(Settling);

        Assert.True(scroll.Offset.Y > 100, $"gerollt nur {scroll.Offset.Y}");
        Assert.True(panel.IsEffectivelyVisible);
        Assert.DoesNotContain(scroll, panel.GetVisualAncestors());
        Assert.Equal(360, panel.Bounds.Width);
        Assert.True(TopOf(window, panel) >= 0 && BottomOf(window, panel) <= window.Bounds.Height + 0.5, $"Leiste von {TopOf(window, panel)} bis {BottomOf(window, panel)}");
        Assert.True(RightOf(window, panel) <= window.Bounds.Width + 0.5);

        var body = panel.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Classes.Contains("panelbody"));
        Assert.True(body.Extent.Height > body.Viewport.Height, $"Die Leiste rollt nicht: {body.Extent.Height} in {body.Viewport.Height}");

        // 60 unten bleiben für die runde KI-Schaltfläche frei
        var footer = panel.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Name is "SaveButton" or "DiscardButton" or "RemoveTimeButton").ToList();
        Assert.Contains(footer, b => b.Name == "SaveButton");
        Assert.All(footer, b =>
        {
            Assert.DoesNotContain(body, b.GetVisualAncestors());
            Assert.True(BottomOf(window, b) <= window.Bounds.Height - 60 + 0.5, $"{b.Name} bis {BottomOf(window, b)}");
            Assert.True(InsideHorizontally(window, b, panel), $"{b.Name} von {LeftOf(window, b)} bis {RightOf(window, b)}");
        });

        var rows = panel.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "TimeRecords");
        var parts = rows.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c is Button or TextBlock).ToList();
        Assert.True(parts.OfType<Button>().Count() >= 16);
        Assert.All(parts, c => Assert.True(InsideHorizontally(window, c, panel), $"{(c as TextBlock)?.Text ?? AutomationProperties.GetName(c)} von {LeftOf(window, c)} bis {RightOf(window, c)}"));
        Assert.All(parts.OfType<TextBlock>(), t => Assert.True(t.Bounds.Width + 0.5 >= t.DesiredSize.Width - t.Margin.Left - t.Margin.Right, $"„{t.Text}“ ist abgeschnitten"));
    }

    [Fact]
    public Task Zeiten_der_Tag_bleibt_beim_Scrollen_als_Seitenleiste_mit_festem_Fuss_sichtbar() => Render("hell", "verwaltung-team-zeiten-leiste-mindestfenster", async (window, main) =>
    {
        await SetSize(window, 1800, 900);
        var team = await OpenTimes(window, main);
        var shell = (ShellViewModel)main.Content!;
        await ClickTimesCell(window, "Lena Huber", "Di.");
        var table = Named<StackPanel>(window, "TimesTable");
        var scroll = Named<ScrollViewer>(window, "TimesScroll");
        var panel = Named<SidePanel>(window, "TimesDayPanel");
        TestContext.Current.TestOutputHelper?.WriteLine($"1800: Tabelle {table.Bounds.Width:0}, Rollfläche {scroll.Bounds.Width:0}, Leiste ab {LeftOf(window, panel):0}");
        // Im breiten Fenster steht die Leiste neben der Tabelle
        Assert.Equal("Lena Huber, Di. 20.10.", panel.Title);
        Assert.True(RightOf(window, scroll) <= LeftOf(window, panel) + 0.5, "Die Leiste liegt über der Tabelle");
        SaveShot(window, "verwaltung-team-zeiten-leiste-breit", "hell");

        await SetMinimumWindow(window, shell);
        await AssertDayPanelStays(window, "TimesDayPanel", "TimesScroll");
        SaveShot(window, "verwaltung-team-zeiten-leiste-1100", "hell");

        // Esc mit eigenen Eingaben fragt einmal; „Abbrechen“ lässt die Leiste samt Eingabe stehen. Tab bestätigt das Feld, sonst nimmt das erste Esc nur den Text zurück (5.16).
        await TypeIntoReason(window, "Nachtrag");
        Press(window, PhysicalKey.Tab);
        await Pump(Settling);
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
        Assert.Equal("Änderungen speichern?", dialog.Title);
        dialog.CancelCommand.Execute(null);
        await Pump(Settling);
        Assert.Null(main.DialogHost.Current);
        Assert.True(panel.IsEffectivelyVisible);
        Assert.Equal("Nachtrag", VisibleNamed<TextBox>(window, "TimeReason").Text);

        // Ein Ansichtswechsel nach „Verwerfen“ blendet die Leiste mit ihrer Ansicht aus; zurück steht derselbe Tag wieder da
        team.Times!.Day!.Discard();
        await ClickSection(window, "Personen");
        Assert.False(panel.IsEffectivelyVisible);
        await ClickSection(window, "Zeiten");
        Assert.True(panel.IsEffectivelyVisible);

        // Das Kreuz schließt ohne Eingaben ohne Rückfrage
        ClickCenter(window, panel.GetVisualDescendants().OfType<SidePanelHeader>().Single().GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible));
        await Pump(Settling);
        Assert.Null(main.DialogHost.Current);
        Assert.False(team.Times.HasDay);
        Assert.False(panel.IsEffectivelyVisible);
        return team;
    }, LongTimesApi());

    [Fact]
    public Task Personenkarte_der_Tag_der_Zeiten_steht_als_Seitenleiste_im_Platz_des_Verlaufs() => Render("hell", "verwaltung-team-karte-tag-mindestfenster", async (window, main) =>
    {
        await SetSize(window, 1600, 900);
        var team = await OpenTeam(window, main);
        var shell = (ShellViewModel)main.Content!;
        await ClickRow(window, "Lena Huber");
        await ClickCardTab(window, "Zeiten");
        await ClickTimesCell(window, "Lena Huber", "Di.");
        var panel = Named<SidePanel>(window, "CardDayPanel");
        Assert.True(panel.IsEffectivelyVisible);
        SaveShot(window, "verwaltung-team-karte-tag-breit", "hell");

        await SetMinimumWindow(window, shell);
        await AssertDayPanelStays(window, "CardDayPanel", "CardScroll");
        SaveShot(window, "verwaltung-team-karte-tag-1100", "hell");

        // Ein anderer Bereich der Karte blendet die Leiste aus, die Eingabe bleibt
        await TypeIntoReason(window, "Nachtrag");
        await ClickCardArea(window, "Profil");
        Assert.False(panel.IsEffectivelyVisible);
        Assert.Null(main.DialogHost.Current);
        await ClickCardArea(window, "Arbeitszeit");
        Assert.True(panel.IsEffectivelyVisible);
        Assert.Equal("Nachtrag", VisibleNamed<TextBox>(window, "TimeReason").Text);

        // „Verlauf“ ersetzt die Leiste: mit Eingaben erst nach der Rückfrage
        Named<Button>(window, "HistoryButton").Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current).AlternativeCommand.Execute(null);
        await Pump(Settling);
        var history = Named<HistoryPanel>(window, "CardHistory");
        Assert.True(history.IsEffectivelyVisible);
        Assert.False(panel.IsEffectivelyVisible);
        Assert.False(team.Card!.Times!.HasDay);

        // Ein geöffneter Tag ersetzt den Verlauf
        await ClickTimesCell(window, "Lena Huber", "Mo.");
        Assert.True(panel.IsEffectivelyVisible);
        Assert.False(history.IsEffectivelyVisible);
        Assert.False(team.Card.IsHistoryOpen);
        return team;
    }, LongTimesApi());

    /// <summary>Das Pflichtfeld „Grund“ steht ganz in der sichtbaren Rollfläche der Leiste.</summary>
    private static void AssertReasonInSight(Window window, SidePanel panel, string step)
    {
        var body = panel.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.Classes.Contains("panelbody"));
        var reason = VisibleNamed<TextBox>(window, "TimeReason");
        var text = $"{step}: Grund {TopOf(window, reason):0}–{BottomOf(window, reason):0}, Rollfläche {TopOf(window, body):0}–{BottomOf(window, body):0}, Versatz {body.Offset.Y:0} von {body.Extent.Height - body.Viewport.Height:0}";
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        Assert.True(TopOf(window, reason) >= TopOf(window, body) - 0.5 && BottomOf(window, reason) <= BottomOf(window, body) + 0.5, text);
    }

    /// <summary>Die gewählte Zelle steht ganz in der Seite und links neben der Leiste, nicht darunter.</summary>
    private static void AssertOpenCellInSight(Window window, SidePanel panel, string scrollName, string step)
    {
        var scroll = Named<ScrollViewer>(window, scrollName);
        var cell = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Classes.Contains("tcell") && b.Classes.Contains("open"));
        var text = $"{step}: Zelle x {LeftOf(window, cell):0}–{RightOf(window, cell):0}, y {TopOf(window, cell):0}–{BottomOf(window, cell):0}; Seite x ab {LeftOf(window, scroll):0}, y {TopOf(window, scroll):0}–{BottomOf(window, scroll):0}; Leiste ab {LeftOf(window, panel):0}";
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        Assert.True(LeftOf(window, cell) >= LeftOf(window, scroll) - 0.5 && RightOf(window, cell) <= LeftOf(window, panel) + 0.5, text);
        Assert.True(TopOf(window, cell) >= TopOf(window, scroll) - 0.5 && BottomOf(window, cell) <= BottomOf(window, scroll) + 0.5, text);
    }

    private static async Task CloseDay(Window window, TimesheetViewModel times)
    {
        times.Day!.Discard();
        times.IsDayOpen = false;
        await Pump(Settling);
        Assert.False(times.HasDay);
    }

    /// <summary>Bild in beiden Größen der Durchsicht; das Fenster steht danach wieder auf dem Mindestmaß.</summary>
    private static async Task SaveDayShots(Window window, ShellViewModel shell, string name)
    {
        SaveShot(window, $"{name}-1100", "hell");
        await SetSize(window, 1440, 900);
        SaveShot(window, $"{name}-1440", "hell");
        await SetMinimumWindow(window, shell);
    }

    [Fact]
    public Task Zeiten_beim_Mindestfenster_stehen_Grund_und_gewaehlte_Zelle_nach_dem_Oeffnen_im_Bild() => Render("hell", "zeiten-tag-ende", async (window, main) =>
    {
        var team = await OpenTimes(window, main);
        var shell = (ShellViewModel)main.Content!;
        await SetMinimumWindow(window, shell);
        var panel = Named<SidePanel>(window, "TimesDayPanel");

        // Ein Tag ohne Zeiten öffnet gleich die Eingabe; rechts in der Tabelle läge die Zelle unter der Leiste
        TimesCellButton(window, "Person 20", "So.").BringIntoView();
        await Pump(Settling);
        var table = TimesCellButton(window, "Person 20", "So.").GetVisualAncestors().OfType<ScrollViewer>().First(s => s.Name == "TimesTableScroll");
        var before = table.Offset.X;
        await ClickTimesCell(window, "Person 20", "So.");
        AssertReasonInSight(window, panel, "Tag ohne Zeiten");
        AssertOpenCellInSight(window, panel, "TimesScroll", "Person 20, So.");
        await SaveDayShots(window, shell, "zeiten-tag-leer");
        await CloseDay(window, team.Times!);
        // Nach dem Schließen steht die Tabelle waagrecht wieder wie vor dem Öffnen
        Assert.Equal(before, table.Offset.X, 0.5);

        // Ein Tag mit acht Abschnitten: die Eingabe öffnet unter der Liste, über „Zeit nachtragen“ und über „Ändern“
        await ClickTimesCell(window, "Lena Huber", "Di.");
        AssertOpenCellInSight(window, panel, "TimesScroll", "Lena Huber, Di.");
        await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddTimeButton"));
        AssertReasonInSight(window, panel, "Zeit nachtragen");
        // „Verwerfen“ schließt nur die Eingabe; der Fokus bleibt in der Leiste, damit Esc sie danach schließt (Handtest T-212)
        await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DiscardButton" && b.IsEffectivelyVisible));
        await Pump(Settling);
        Assert.False(team.Times!.Day!.IsEditing);
        var afterDiscard = Focused(window) as Control;
        Assert.True(afterDiscard is not null && panel.IsVisualAncestorOf(afterDiscard), $"Fokus nach „Verwerfen“: {afterDiscard?.GetType().Name} {afterDiscard?.Name}");
        await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Abschnitt 07:00–07:45 ändern"));
        AssertReasonInSight(window, panel, "Ändern");
        await SaveDayShots(window, shell, "zeiten-tag-aendern");
        return team;
    }, LongTimesApi());

    [Fact]
    public Task Personenkarte_beim_Mindestfenster_bleibt_die_gewaehlte_Zelle_neben_der_Tagesleiste_im_Bild() => Render("hell", "karte-tag-ende", async (window, main) =>
    {
        var team = await OpenTeam(window, main);
        var shell = (ShellViewModel)main.Content!;
        await SetMinimumWindow(window, shell);
        await ClickRow(window, "Lena Huber");
        await ClickCardTab(window, "Zeiten");
        var panel = Named<SidePanel>(window, "CardDayPanel");

        await ClickTimesCell(window, "Lena Huber", "Fr.");
        AssertReasonInSight(window, panel, "Karte, Tag ohne Zeiten");
        AssertOpenCellInSight(window, panel, "CardScroll", "Karte, Fr.");
        await SaveDayShots(window, shell, "karte-tag-leer");
        await CloseDay(window, team.Card!.Times!);

        await ClickTimesCell(window, "Lena Huber", "Di.");
        await ClickButton(window, panel.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "AddTimeButton"));
        AssertReasonInSight(window, panel, "Karte, Zeit nachtragen");
        AssertOpenCellInSight(window, panel, "CardScroll", "Karte, Di.");
        await SaveDayShots(window, shell, "karte-tag-nachtragen");
        return team;
    }, LongTimesApi());
}
