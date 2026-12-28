using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-101 (Aufgabe 4), T-346: Die Kopfzeile des Wochenplans mit „Exportieren“ steht in einer Zeile, nichts springt beim Blättern (auch nicht mit „Verwerfen“ und „Veröffentlichen“), und der Dialog „Dienstplan exportieren“ gehört der Tastatur (Brief 5.27a).</summary>
public sealed partial class ViewTests
{
    private static Point PositionIn(Window window, Control control) => control.TranslatePoint(default, window) ?? throw new InvalidOperationException(control.Name);

    [Fact]
    public Task Wochenplan_Kopfzeile_bleibt_beim_Blaettern_ueber_vier_Wochen_an_derselben_Stelle()
    {
        // Ohne Entwürfe; mit Entwürfen stehen „Verwerfen“ und „Veröffentlichen“ links in der rechten Gruppe (eigener Test unten).
        var (api, _) = RosterApi();
        _ = new RosterSample(api, SpaSample.Vienna, SpaSample.Day.AddDays(21), RosterLena, SpaSample.Marco);
        return Render("hell", "verwaltung-team-wochenplan-kopf-1100", async (window, main) =>
        {
            await SetSize(window, 1100, 680);
            var team = await OpenWeekPlan(window, main);
            var plan = team.Plan!;
            var output = VisibleNamed<Button>(window, "RosterExportButton");
            var requests = VisibleNamed<Button>(window, "RequestsButton");
            var table = VisibleNamed<StackPanel>(window, "RosterTable");
            var header = VisibleNamed<Grid>(window, "RosterHeader");
            var title = VisibleNamed<TextBlock>(window, "WeekTitleText");
            var start = (Output: PositionIn(window, output), Requests: PositionIn(window, requests), Table: PositionIn(window, table).Y);
            var titleBlock = VisibleNamed<StackPanel>(window, "WeekTitleBlock");
            Assert.True(header.Bounds.Height <= Math.Max(output.Bounds.Height, titleBlock.Bounds.Height) + 0.5,
                $"Kopfzeile {header.Bounds.Height:0} hoch: sie bricht um (Knopf {output.Bounds.Height:0}, Wochentitel mit Stand {titleBlock.Bounds.Height:0})");

            var titles = new List<string> { plan.WeekTitle };
            for (var week = 0; week < 4; week++)
            {
                // Einmal mit der Bestätigung „Gespeichert: …“ (Toast der Shell), einmal ohne: sie belegt keinen Platz in der Zeile.
                if (week % 2 == 0)
                {
                    team.Toast.Show("Gespeichert: Dienstplan_2026-10-19.xlsx");
                }

                var toastShown = team.Toast.IsShown;
                plan.NextWeekCommand.Execute(null);
                await Pump(Settling);
                titles.Add(plan.WeekTitle);
                Assert.Equal(start.Output, PositionIn(window, output));
                Assert.Equal(start.Requests, PositionIn(window, requests));
                Assert.Equal(start.Table, PositionIn(window, table).Y);
                Assert.True(title.DesiredSize.Width <= title.Bounds.Width + 0.5, $"Wochentitel {plan.WeekTitle} ({title.DesiredSize.Width:0}) breiter als sein Platz ({title.Bounds.Width:0})");
            }

            Assert.Equal(5, titles.Distinct().Count());
            plan.ThisWeekCommand.Execute(null);
            await Pump(Settling);
            return team;
        }, api);
    }

    [Fact]
    public Task Wochenplan_Antraege_und_Exportieren_stehen_mit_und_ohne_Entwurf_an_derselben_Stelle_und_der_Plan_springt_nicht()
    {
        var (api, _) = RosterWeekApi();
        return Render("hell", "verwaltung-team-wochenplan-entwurf-kopf", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            var plan = team.Plan!;
            var table = VisibleNamed<StackPanel>(window, "RosterTable");
            var output = VisibleNamed<Button>(window, "RosterExportButton");
            var requests = VisibleNamed<Button>(window, "RequestsButton");
            Assert.True(plan.CanPublish);
            Assert.True(VisibleNamed<Button>(window, "PublishButton").IsEffectivelyEnabled);
            var withDraft = (Table: PositionIn(window, table).Y, Output: PositionIn(window, output), Requests: PositionIn(window, requests));

            plan.NextWeekCommand.Execute(null);
            await Pump(Settling);

            Assert.False(plan.CanPublish);
            Assert.Equal(withDraft.Table, PositionIn(window, table).Y);
            Assert.Equal(withDraft.Output, PositionIn(window, output));
            Assert.Equal(withDraft.Requests, PositionIn(window, requests));
            var publish = Named<Button>(window, "PublishButton");
            Assert.False(publish.IsEffectivelyVisible, "ohne Entwurf fehlen „Verwerfen“ und „Veröffentlichen“");
            return team;
        }, api);
    }

    /// <summary>Ein PDF für die Vorschau: beim Bildlauf die echten Beispiele des API-Tests (<c>.test-logs/p2b</c> neben dem Bildordner), sonst eine kleine Seite.</summary>
    private static byte[] ExportSamplePdf(string name)
    {
        var folder = Environment.GetEnvironmentVariable("AISPA_SCREENSHOTS");
        var sample = folder is { Length: > 0 } ? Path.Combine(folder, "..", "p2b", name) : null;
        return sample is not null && File.Exists(sample)
            ? File.ReadAllBytes(sample)
            : System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
                + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Contents 4 0 R>>endobj\n4 0 obj<</Length 33>>stream\n0 g 100 100 400 200 re f\nendstream endobj\n"
                + "trailer<</Root 1 0 R>>\n%%EOF\n");
    }

    /// <summary>Das Element der linken Spalte steht ohne Rollen ganz über den festen Hinweisen.</summary>
    private static void AssertAboveHints(Window window, string name)
    {
        var control = VisibleNamed<Control>(window, name);
        var bottom = PositionIn(window, control).Y + control.Bounds.Height;
        Assert.True(bottom <= PositionIn(window, VisibleNamed<Border>(window, "MissingRecipients")).Y, $"{name} reicht bis {bottom:0} und liegt unter den Hinweisen");
    }

    private static async Task SaveExportFrame(Window window, RosterExportDialogViewModel dialog, string name)
    {
        for (var i = 0; i < 100 && dialog.IsLoading; i++)
        {
            await Pump();
        }

        await SaveEmptyFrame(window, name);
    }

    /// <summary>
    /// Brief 5.27a: „Exportieren“ öffnet den Dialog mit dem Fokus auf der gewählten Art; jede Art zeigt ihre Vorschau, die Rückfrage vor dem Senden schließt mit Esc allein, ein Fehler der Vorschau
    /// bietet „Erneut versuchen“, bei 1100 × 680 bleiben alle Aktionen und das Kreuz im Bild, und Esc schließt den Dialog und gibt den Fokus an „Exportieren“ zurück.
    /// </summary>
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Wochenplan_Exportieren_oeffnet_den_Dialog_mit_Fokus_auf_der_Art_und_Esc_gibt_den_Fokus_zurueck(string theme)
    {
        var (api, _) = RosterWeekApi();
        var monday = SpaSample.Day.AddDays(-(((int)SpaSample.Day.DayOfWeek + 6) % 7));
        var week = monday.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var location = $"/api/locations/{SpaSample.Vienna.Id}";
        api.OnFile($"GET {location}/roster/pdf?week={week}", ExportSamplePdf("dienstplan-aushang.pdf"), $"Dienstplan-Wien-{week}.pdf")
            .OnFile($"GET {location}/roster/personal/pdf?from={week}&weeks=1", ExportSamplePdf("dienstplan-alle-personen.pdf"), $"Dienstplan-Wien-persönlich-{week}.pdf")
            .On($"GET {location}/roster/personal/send?from={week}&weeks=1", new PersonalRosterRecipients(
                [new(RosterLena.Id, RosterLena.DisplayName, "lena@aispa.test")], [new(SpaSample.Marco.Id, SpaSample.Marco.DisplayName)]));
        var until = monday.AddDays(6).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        api.On($"GET {location}/staff/export/preview?list=roster&from={week}&until={until}", new ExportPreview(
            ["Tag", RosterLena.DisplayName, SpaSample.Marco.DisplayName, "Besetzung"],
            [.. Enumerable.Range(0, 7).Select(d => (IReadOnlyList<string>)[monday.AddDays(d).ToString("d.M.yyyy", System.Globalization.CultureInfo.InvariantCulture), "9:00–17:00", d < 5 ? "10:00–18:00" : "", d < 5 ? "2" : "1"])]));
        // Für den Sonntag fehlt die Antwort: dort zeigt die Vorschau den Fehler.
        for (var day = 0; day < 6; day++)
        {
            var date = monday.AddDays(day).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            api.OnFile($"GET {location}/roster/day/pdf?date={date}", ExportSamplePdf("dienste-am-tag.pdf"), $"Dienste-Wien-{date}.pdf");
        }

        var suffix = theme == "hell" ? "" : "-dunkel";
        return Render(theme, $"p6-export-geschlossen{suffix}", async (window, main) =>
        {
            await SetSize(window, 1920, 1080);
            var team = await OpenWeekPlan(window, main);
            var export = VisibleNamed<Button>(window, "RosterExportButton");
            export.Focus();
            await Pump(Settling);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);

            var card = VisibleNamed<Border>(window, "DialogCard");
            var dialog = Assert.IsType<RosterExportDialogViewModel>(card.DataContext);
            Assert.True(Focused(window) is RadioButton { Name: "ExportKind", IsChecked: true }, $"Fokus auf {Focused(window)}");
            await SaveExportFrame(window, dialog, $"p6-export-aushang-1920{suffix}");
            Assert.True(dialog.HasPreviewImage, dialog.PreviewError);

            // Die Arten sind eine Optionsgruppe (Brief 5.2): ↓ wählt die nächste, und nur die gewählte ist ein Tab-Stopp.
            Press(window, PhysicalKey.ArrowDown);
            await Pump(Settling);
            Assert.True(dialog.Kinds[1].IsSelected, "↓ wählt die nächste Art");
            var kinds = card.GetVisualDescendants().OfType<RadioButton>().Where(r => r.Name == "ExportKind").ToList();
            Assert.Same(kinds[1], Focused(window));
            Assert.Equal([false, true, false, false], kinds.Select(k => k.IsTabStop));

            await SaveExportFrame(window, dialog, $"p6-export-persoenlich-1920{suffix}");
            Assert.True(dialog.ShowsMissing);
            // Ohne Mailadresse steht im festen Bereich unten, ohne Rollen sichtbar.
            var missing = VisibleNamed<Border>(window, "MissingRecipients");
            Assert.Contains(SpaSample.Marco.DisplayName, ToolTip.GetTip(missing) as string, StringComparison.Ordinal);
            Assert.True(PositionIn(window, missing).Y + missing.Bounds.Height <= PositionIn(window, VisibleNamed<StackPanel>(window, "ExportActions")).Y,
                "„Ohne Mailadresse“ steht über dem Fuß und ganz im Bild");
            AssertAboveHints(window, "EveryoneHint");
            dialog.SendCommand.Execute(null);
            await Pump(Settling);
            await SaveEmptyFrame(window, $"p6-export-rueckfrage{suffix}");
            Assert.Same(VisibleNamed<Button>(window, "ConfirmSendButton"), Focused(window));
            Assert.True(VisibleNamed<StackPanel>(window, "ConfirmMissing").IsEffectivelyVisible, "Wer keinen Plan bekommt, steht in der Rückfrage");
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(dialog.IsConfirmingSend);
            Assert.True(TopLevel.GetTopLevel(card) is not null && card.IsEffectivelyVisible, "Esc bei offener Rückfrage schließt nur die Rückfrage");

            dialog.Kinds[2].IsSelected = true;
            await SaveExportFrame(window, dialog, $"p6-export-tag-1920{suffix}");
            dialog.SelectedDay = dialog.Days[6];
            await SaveExportFrame(window, dialog, $"p6-export-fehler{suffix}");
            Assert.True(VisibleNamed<Button>(window, "RetryPreviewButton").IsEffectivelyVisible);

            dialog.Kinds[3].IsSelected = true;
            await SaveExportFrame(window, dialog, $"p6-export-tabelle-1920{suffix}");
            Assert.False(dialog.HasPreviewError, dialog.PreviewError);

            await SetSize(window, 1100, 680);
            dialog.Kinds[1].IsSelected = true;
            await SaveExportFrame(window, dialog, $"p6-export-1100{suffix}");
            AssertAboveHints(window, "OneWeekButton");
            var buttons = window.GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsEffectivelyVisible && (b.Name == "CancelButton" || b.GetVisualAncestors().OfType<StackPanel>().Any(p => p.Name == "ExportActions"))).ToList();
            Assert.True(buttons.Count >= 4, $"{buttons.Count} Aktionen");
            foreach (var button in buttons)
            {
                var at = PositionIn(window, button);
                Assert.True(at.Y >= 0 && at.Y + button.Bounds.Height <= 680 && at.X + button.Bounds.Width <= 1100, $"{button.Name} bei {at} außerhalb von 1100 × 680");
            }

            // Eine Option mit der Tastatur wechseln: der Fokus bleibt auf ihr, und die Vorschau heißt nach der Art.
            dialog.Kinds[0].IsSelected = true;
            await Pump(Settling);
            Assert.Equal($"Vorschau: {dialog.Kinds[0].Title}", Avalonia.Automation.AutomationProperties.GetName(VisibleNamed<Border>(window, "PreviewArea")));
            var wide = VisibleNamed<Button>(window, "PaperA3Button");
            wide.Focus();
            Press(window, PhysicalKey.Space);
            await Pump(Settling);
            Assert.True(dialog.IsA3);
            Assert.Same(wide, Focused(window));

            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.True(TopLevel.GetTopLevel(card) is null, "Esc schließt den Dialog");
            Assert.Same(export, Focused(window));
            Assert.Contains(":focus-visible", export.Classes);

            // Das Kreuz schließt ebenso und gibt den Fokus zurück.
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            var again = VisibleNamed<Border>(window, "DialogCard");
            ClickCenter(window, VisibleNamed<Button>(window, "CancelButton"));
            await Pump(Settling);
            Assert.True(TopLevel.GetTopLevel(again) is null, "Das Kreuz schließt den Dialog");
            Assert.Same(export, Focused(window));
            Assert.DoesNotContain(":focus-visible", export.Classes);
            return team;
        }, api);
    }
}
