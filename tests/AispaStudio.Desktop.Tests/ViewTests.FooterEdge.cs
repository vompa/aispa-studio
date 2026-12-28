using AispaStudio.Contracts;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// design.md 5.1 und masken.md R5: Die Knopfleiste steht fest im Fuß, aber beim Formular. Im großen Fenster mit kurzem Inhalt folgt sie direkt auf die Karte, statt am Fensterrand
/// zu hängen; im kleinen Fenster bleibt sie im Bild. Der Hauptknopf behält seinen Platz, wenn „Zurück“ dazukommt.
/// </summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kassa_einrichten_Knopfleiste_steht_direkt_unter_der_Karte_und_der_Hauptknopf_springt_nicht()
    {
        var stub = Api()
            .On("GET /api/locations", new[] { SpaSample.Vienna, SpaSample.Salzburg })
            .On("GET /api/pos/fiscal/providers?country=AT", new[] { HandbookProvider(FiscalCountry.AT) });
        return Render("hell", "kassa-einrichten-fuss-klein", async (window, main) =>
        {
            var shell = await OpenAdminPage(window, main);
            await shell.Pos.InitializeAsync(SpaSample.LocationId);
            shell.AdminPage.Show("masterData", "registers");
            await SetWindowSize(window, 1920, 1080);
            ClickCenter(window, Named<Button>(window, "CreateRegisterButton"));
            await Pump(Settling);
            var wizard = window.GetVisualDescendants().OfType<RegisterWizardView>().Single();
            Border Card() => wizard.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("card") && border.IsEffectivelyVisible);
            var next = Named<Button>(window, "RegisterNextButton");

            var gap = TopOf(window, next) - BottomOf(window, Card());
            Assert.True(gap is >= 0 and <= 48, $"Schritt 1: Zwischen Karte und Knopfleiste liegen {gap:0} px");
            Assert.True(RightOf(window, next) <= RightOf(window, Card()), "Der Hauptknopf steht nicht in der Spalte der Karte");
            var left = LeftOf(window, next);
            SaveShot(window, "kassa-einrichten-fuss-schritt-1", "hell");

            ClickCenter(window, next);
            await Pump(Settling);
            Assert.Equal(left, LeftOf(window, next), 0.5);
            gap = TopOf(window, next) - BottomOf(window, Card());
            Assert.True(gap is >= 0 and <= 48, $"Schritt 2: Zwischen Karte und Knopfleiste liegen {gap:0} px");
            SaveShot(window, "kassa-einrichten-fuss-schritt-2", "hell");

            await SetWindowSize(window, 1100, 300);
            Assert.True(BottomOf(window, next) <= window.Bounds.Height, "Im kleinen Fenster liegt die Knopfleiste außerhalb des Bildes");
            Assert.True(BottomOf(window, Card()) > TopOf(window, next), "Der Inhalt ist in diesem Fenster nicht länger als der Platz, der Test prüft das Rollen nicht");

            await SetWindowSize(window, 1920, 1080);
            ChooseTextSize(main, TextSize.ExtraLarge);
            try
            {
                await Pump(Settling);
                gap = TopOf(window, next) - BottomOf(window, Card());
                Assert.True(gap is >= 0 and <= 48, $"Sehr groß: Zwischen Karte und Knopfleiste liegen {gap:0} px");
                SaveShot(window, "kassa-einrichten-fuss-sehr-gross", "hell");
            }
            finally
            {
                ResetTextSize();
            }

            await SetWindowSize(window, 1100, 300);
            return shell;
        }, stub);
    }
}
