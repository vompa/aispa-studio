using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Auftraggeber, 27.12.2026: Auf Seiten mit Speichern-Leiste steht „Gespeichert“ in der Leiste und verdeckt nichts; es entsteht kein Toast.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [InlineData("hell", TextSize.Normal)]
    [InlineData("dunkel", TextSize.Normal)]
    [InlineData("hell", TextSize.ExtraLarge)]
    public async Task Speichern_bestaetigt_in_der_Leiste_statt_im_Toast(string theme, TextSize size)
    {
        var api = HandbookApi()
            .OnJson($"PUT /api/handbook/{HandbookDogId}", _ => HandbookDog with { Title = "Gäste mit Hunden" })
            .On("GET /api/pos/settings", new PosSettingsDto(10m, true, 2m));
        try
        {
            await Render(theme, $"speichern-bestaetigung-{size}", async (window, main) =>
            {
                // Mit „Löschen“ neben der Leiste.
                var shell = await OpenHandbook(window, main);
                ChooseTextSize(main, size);
                var handbook = shell.AdminPage.Handbook!;
                handbook.SelectedRow = handbook.Entries[0];
                await Pump(Settling);
                Named<TextBox>(window, "EntryTitleField").Text = "Gäste mit Hunden";
                await Pump(Settling);
                var bar = window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible);
                var delete = Named<Button>(window, "DeleteButton");

                await handbook.SaveCommand.ExecuteAsync(null);
                await Pump(Settling);
                await Pump(Settling);
                var note = AssertConfirmed(window, shell, bar);
                Assert.False(InWindow(window, note).Intersects(InWindow(window, delete)), $"Bestätigung {InWindow(window, note)} unter „Löschen“ {InWindow(window, delete)}");
                SaveShot(window, $"speichern-bestaetigung-loeschen-{size}", theme);

                // Ohne Platz daneben (schmale Seitenleiste) steht sie in einer eigenen Zeile über den Knöpfen.
                bar.MaxWidth = 300;
                await Pump(Settling);
                var narrow = InWindow(window, AssertConfirmed(window, shell, bar));
                var save = InWindow(window, bar.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "SaveButton"));
                Assert.True(narrow.Bottom <= save.Top, $"Bestätigung {narrow} nicht über „Speichern“ {save}");
                bar.ClearValue(Avalonia.Layout.Layoutable.MaxWidthProperty);
                await Pump(Settling);

                // Eine neue Änderung nimmt die Bestätigung weg.
                Named<TextBox>(window, "EntryTitleField").Text = "Gäste mit Katzen";
                await Pump(Settling);
                Assert.False(note.IsEffectivelyVisible);

                // Breite Seite, gespeichert ohne Löschen daneben.
                handbook.DiscardCommand.Execute(null);
                await Pump(Settling);
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "kassa");
                await Pump(Settling);
                await Pump(Settling);
                var wide = window.GetVisualDescendants().OfType<SaveBar>().Single(b => b.IsEffectivelyVisible);
                await shell.AdminPage.PosSettings!.SaveCommand.ExecuteAsync(null);
                await Pump(Settling);
                await Pump(Settling);
                var beside = AssertConfirmed(window, shell, wide);
                var discard = InWindow(window, wide.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DiscardButton"));
                Assert.True(InWindow(window, beside).Left >= discard.Right, $"Bestätigung {InWindow(window, beside)} nicht rechts neben „Verwerfen“ {discard}");
                SaveShot(window, $"speichern-bestaetigung-breit-{size}", theme);
                return shell.AdminPage;
            }, api);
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

    /// <summary>Die Leiste zeigt „Gespeichert“ ganz, neben oder über ihren Knöpfen, als Live-Region; der Toast bleibt aus.</summary>
    private static Control AssertConfirmed(Window window, ShellViewModel shell, SaveBar bar)
    {
        Assert.False(shell.Confirmation.IsShown, $"Toast: {shell.Confirmation.Text}");
        var note = bar.GetVisualDescendants().OfType<Control>().Single(c => c.Name == "SaveConfirmation");
        Assert.True(note.IsEffectivelyVisible, "Keine Bestätigung in der Leiste");
        Assert.Equal(Avalonia.Automation.AutomationLiveSetting.Polite, Avalonia.Automation.AutomationProperties.GetLiveSetting(note));
        var text = note.GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Equal("Gespeichert", text.Text);
        var box = InWindow(window, note);
        Assert.True(text.TextLayout.Width <= text.Bounds.Width + 0.5 && box.Right <= window.Bounds.Width && box.Bottom <= window.Bounds.Height, $"Bestätigung {box} abgeschnitten");
        Assert.All(bar.GetVisualDescendants().OfType<Button>(), b => Assert.False(box.Intersects(InWindow(window, b)), $"Bestätigung {box} über {b.Name} {InWindow(window, b)}"));
        return note;
    }

    // Seit 27.12.2026 (Auftraggeber) steht „Gespeichert“ auf Masken mit Speichern-Leiste in der Leiste, nicht im Toast.
    private static void AssertSavedAtBar(Window window, ToastState toast, string expected)
    {
        var note = Assert.Single(window.GetVisualDescendants().OfType<Control>(), c => c.Name == "SaveConfirmation" && c.IsEffectivelyVisible);
        Assert.Equal(expected, note.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Assert.False(toast.IsShown, $"Toast: {toast.Text}");
    }
}
