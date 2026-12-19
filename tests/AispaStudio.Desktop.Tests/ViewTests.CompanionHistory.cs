using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// Slice 138 (Ä347): „KI und Hilfe“ beginnt nach dem Schließen leer, „Neu beginnen“ und „Zuletzt gefragt“ – als Inhaberin, mit echter Maus und echten Tasten,
/// im Kalender (Reiter der Seitenleiste) und in der Leiste der Shell.
/// </summary>
public sealed partial class ViewTests
{
    private const string AssistantRoute = "POST /api/assistant";

    private static CompanionContent CompanionPanelOf(Window window) => window.GetVisualDescendants().OfType<CompanionContent>().Single();

    private static void OpenWithCtrlSpace(Window window)
    {
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.Control);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.Control);
    }

    private static Control? FocusedOf(Window window) => TopLevel.GetTopLevel(window)!.FocusManager!.GetFocusedElement() as Control;

    /// <summary>„Neu beginnen“ im Kalender: die Aktion im gemeinsamen Kopf der Seitenleiste (T-018, Ä359).</summary>
    private static Button ResetButton(Window window) => Named<Button>(Named<Border>(window, "SidePanel"), "PanelHeaderAction");

    /// <summary>Der Knopf liegt im Kopf der Leiste, in der Zeile des Kreuzes und links davon.</summary>
    private static void AssertLeftOfCrossInHeader(Window window, Button button)
    {
        var header = button.FindAncestorOfType<SidePanelHeader>();
        Assert.NotNull(header);
        var cross = header.GetVisualDescendants().OfType<Button>().First(b => AutomationPropertiesName(b) == "Schließen");
        var at = button.TranslatePoint(default, window)!.Value;
        var crossAt = cross.TranslatePoint(default, window)!.Value;
        Assert.InRange(at.Y, crossAt.Y - 4, crossAt.Y + 4);
        Assert.True(at.X + button.Bounds.Width <= crossAt.X, $"Knopf endet bei {at.X + button.Bounds.Width}, Kreuz beginnt bei {crossAt.X}");
    }

    private static bool AnswerShown(Control panel) => Named<Border>(panel, "AnswerCard").IsEffectivelyVisible;

    private static Button? RecentEntry(Control panel, string question) =>
        panel.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.IsEffectivelyVisible && AutomationPropertiesName(b) == question
            && b.GetVisualAncestors().OfType<StackPanel>().Any(p => p.Name == "RecentQuestionsList"));

    [Fact]
    public Task Esc_schliesst_im_Kalender_und_Strg_Leertaste_zeigt_KI_und_Hilfe_leer_mit_Fokus_und_Zuletzt_gefragt() => Render("hell", "ki-zuletzt-gefragt", async (window, main) =>
    {
        var (shell, panel) = await CompanionOpen(window, main);
        await AskByKeyboard(window, "Termine morgen?");
        await AskByKeyboard(window, "Wer arbeitet morgen?");
        Assert.True(AnswerShown(panel));

        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.False(shell.Companion.IsOpen);
        OpenWithCtrlSpace(window);
        await Pump(Settling);

        panel = CompanionPanelOf(window);
        Assert.True(shell.Companion.IsOpen);
        Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);
        Assert.Equal("", Named<TextBox>(panel, "CompanionQuestion").Text ?? "");
        Assert.False(AnswerShown(panel));
        Assert.NotNull(RecentEntry(panel, "Wer arbeitet morgen?"));
        Assert.NotNull(RecentEntry(panel, "Termine morgen?"));
        Assert.False(ResetButton(window).IsEffectivelyVisible);

        // Für das Bild im Handbuch: keine Hervorhebung oder Tooltip darüber.
        window.MouseMove(new Avalonia.Point(4, 4));
        await Pump(Settling);
        return shell.Companion;
    }, ListApi());

    [Fact]
    public Task Kreuz_und_Neu_beginnen_in_der_Leiste_der_Shell_schliessen_und_oeffnen_leer() => Render("hell", "ki-leer-shell", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        shell.SelectedPage = shell.Pages.First(p => p.Title == "Kunden");
        await Pump(Settling);
        shell.Companion.ToggleCommand.Execute(null);
        await Pump(Settling);
        Assert.True(shell.Companion.ShellOpen);

        // Neu beginnen steht in der Leiste der Shell im Kopf links vom Kreuz, aber nur mit Inhalt.
        var reset = Named<Button>(Named<Border>(window, "CompanionPanel"), "CompanionReset");
        Assert.False(reset.IsEffectivelyVisible);

        await TypeInto(window, "CompanionQuestion", "halb getippt");
        Assert.True(reset.IsEffectivelyVisible);
        Assert.Equal("Neuer Chat", AutomationPropertiesName(reset));
        AssertLeftOfCrossInHeader(window, reset);

        await ClickIntoView(window, reset);
        Assert.Equal("", Named<TextBox>(CompanionPanelOf(window), "CompanionQuestion").Text ?? "");
        Assert.False(reset.IsEffectivelyVisible);
        Assert.True(shell.Companion.IsOpen);
        Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);

        // Das Kreuz schließt, und Strg+Leertaste öffnet die Leiste leer mit dem Fokus im Feld und „Zuletzt gefragt“.
        await AskByKeyboard(window, "Termine morgen?");
        var panel = CompanionPanelOf(window);
        Assert.True(AnswerShown(panel));

        var panelBorder = Named<Border>(window, "CompanionPanel");
        var cross = panelBorder.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationPropertiesName(b) == "Schließen");
        await ClickIntoView(window, cross);
        await Pump(Settling);
        Assert.False(shell.Companion.IsOpen);

        OpenWithCtrlSpace(window);
        await Pump(Settling);

        panel = CompanionPanelOf(window);
        Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);
        Assert.False(AnswerShown(panel));
        Assert.NotNull(RecentEntry(panel, "Termine morgen?"));
        return shell.Companion;
    }, ListApi());

    [Fact]
    public Task Im_Kalender_Reiter_zeigt_Neu_beginnen_nur_mit_Inhalt_das_Kreuz_oeffnet_leer_Zuletzt_gefragt_stellt_neu_und_andere_Leisten_zeigen_keine_Aktion()
    {
        var api = ListApi();
        return Render("hell", "ki-neu-beginnen", async (window, main) =>
        {
            var (shell, panel) = await CompanionOpen(window, main);

            // Neu beginnen ist nur da, wenn es etwas zurückzusetzen gibt
            var reset = ResetButton(window);
            Assert.False(reset.IsEffectivelyVisible);
            // Nicht mehr in der Zeile „Assistent“ (Ä359): nur im Kopf neben dem Kreuz.
            Assert.DoesNotContain(panel.GetVisualDescendants().OfType<Button>(), b => AutomationPropertiesName(b) == "Neuer Chat");

            await TypeInto(window, "CompanionQuestion", "halb getippt");
            Assert.True(reset.IsEffectivelyVisible);
            Assert.Equal("Neuer Chat", AutomationPropertiesName(reset));
            AssertLeftOfCrossInHeader(window, reset);

            await ClickIntoView(window, reset);
            Assert.Equal("", Named<TextBox>(panel, "CompanionQuestion").Text ?? "");
            Assert.False(reset.IsEffectivelyVisible);
            Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);

            // Das Kreuz im Reiter schließt den Reiter und öffnet ihn leer
            await AskByKeyboard(window, "Termine morgen?");
            Assert.True(AnswerShown(panel));

            var side = Named<Border>(window, "SidePanel");
            var cross = side.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && AutomationPropertiesName(b) == "Schließen");
            await ClickIntoView(window, cross);
            await Pump(Settling);
            Assert.False(shell.Companion.IsOpen);

            shell.Companion.ToggleCommand.Execute(null);
            await Pump(Settling);

            panel = CompanionPanelOf(window);
            Assert.False(AnswerShown(panel));
            Assert.Equal("", Named<TextBox>(panel, "CompanionQuestion").Text ?? "");
            Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);

            // Ein Klick auf „Zuletzt gefragt“ stellt die Frage neu, und Pfeil nach oben holt sie ins leere Feld
            var asked = api.Calls.Count(c => c.Route == AssistantRoute);
            await ClickIntoView(window, RecentEntry(panel, "Termine morgen?")!);
            await Pump(Settling);
            Assert.Equal(asked + 1, api.Calls.Count(c => c.Route == AssistantRoute));
            Assert.True(AnswerShown(panel));

            // Neu beginnen mit der Maus: leer, Fokus im Feld, dann holt Pfeil nach oben die letzte Frage.
            await ClickIntoView(window, ResetButton(window));
            await Pump(Settling);
            Assert.False(AnswerShown(panel));
            Assert.True(shell.Companion.IsOpen);
            Assert.Equal("CompanionQuestion", FocusedOf(window)?.Name);
            Press(window, PhysicalKey.ArrowUp);
            await Pump(Settling);
            Assert.Equal("Termine morgen?", Named<TextBox>(panel, "CompanionQuestion").Text);

            // Auf der Seite Hilfe zeigt die Leiste nur den Assistenten: das Thema ist anfangs eingeklappt (T-245); aufgeklappt beweist die Prüfung unten, dass die Seite „Hilfe“ den Teil ausblendet
            shell.Companion.TopicOpen = true;
            await Pump(Settling);
            Assert.Contains(UiText.T("companion.content.openWholeTopic.content"), TextsAndButtons(panel));

            shell.Companion.ShowPage("hilfe");
            await Pump(Settling);

            Assert.True(shell.Companion.TopicOpen);
            var texts = TextsAndButtons(panel);
            Assert.DoesNotContain(UiText.T("companion.content.button.content"), texts);
            Assert.DoesNotContain(UiText.T("companion.content.openWholeTopic.content"), texts);
            Assert.DoesNotContain(texts, t => t.StartsWith("Zu jeder Einstellung", StringComparison.Ordinal));
            Assert.Contains("Assistent", texts);

            // Andere Leisten zeigen keine Aktion im Kopf, und der Titel behält seine Breite
            shell.Calendar.OpenWaitlistCommand.Execute(null);
            await Pump(Settling);

            var header = Named<SidePanelHeader>(Named<Border>(window, "SidePanel"), "PanelHeader");
            Assert.False(ResetButton(window).IsEffectivelyVisible);
            var waitlistCross = header.GetVisualDescendants().OfType<Button>().First(b => AutomationPropertiesName(b) == "Schließen");
            var wide = Assert.Single(header.GetVisualDescendants().OfType<SidePanelWideButton>());
            var title = header.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Text == "Warteliste");
            var titleEnd = title.TranslatePoint(new Point(title.Bounds.Width, 0), window)!.Value.X;
            // Zwischen Titelspalte und den Knöpfen (Breit anzeigen, Kreuz) liegt genau der Spaltenabstand von 12 px, keine zusätzliche leere Spalte.
            Assert.True(wide.TranslatePoint(default, window)!.Value.X < waitlistCross.TranslatePoint(default, window)!.Value.X);
            Assert.Equal(wide.TranslatePoint(default, window)!.Value.X - 12, titleEnd, 1);
            return shell.Companion;
        }, api);
    }

    private static List<string> TextsAndButtons(Control panel) =>
        [.. TextsIn(panel), .. panel.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).Select(b => b.Content as string ?? "")];
}
