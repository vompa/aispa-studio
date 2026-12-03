using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>PDF-Ausgaben D (ADR 0092): In der Abschlussmaske der Kassa steht nach dem Tagesabschluss der Knopfblock „Drucken · PDF speichern“, ohne „Per Mail senden“.</summary>
public sealed partial class ViewTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Kassa_Given_Tagesabschluss_gespeichert_Then_Knopfblock_in_der_Abschlussmaske(bool practice) =>
        Render("hell", practice ? "kassa-uebungsabschluss" : "kassa-abschluss-als-pdf", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
            pos.ShowClosingCommand.Execute(null);
            await pos.LoadReportAsync();
            pos.CountedCash = "356,30";
            await pos.CloseDayCommand.ExecuteAsync(null);
            await Pump(Settling);

            Assert.True(pos.IsClosed);
            Assert.Equal(practice, pos.IsPracticeReport);
            Assert.Equal(practice, Named<InfoBar>(window, "PracticeRegisterBand").IsEffectivelyVisible);
            Assert.Equal(practice, Named<InfoBar>(window, "PracticeClosingBand").IsEffectivelyVisible);
            var visible = window.GetVisualDescendants().OfType<PosView>().First().GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).ToList();
            var print = Assert.Single(visible.OfType<Button>(), b => b.Name == "PrintButton");
            Assert.Contains(print.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Drucken");
            Assert.Single(visible.OfType<Button>(), b => b.Name == "SaveButton");
            Assert.DoesNotContain(visible.OfType<Button>(), b => b.Name == "SendButton");
            return pos;
        }, Api().On("GET /api/pos/registers", new[] { practice ? PracticeRegister : SpaSample.Register }).On($"POST /api/pos/registers/{SpaSample.Register.Id}/day-closings",
            DayReport() with { Id = Guid.NewGuid(), CountedCash = 356.30m, Difference = -1.50m, IsPractice = practice }));

    /// <summary>Handtest 30.11.2026: Die Zeile „Differenz“ erscheint erst mit dem gezählten Bestand; der Knopf darunter darf dabei nicht wandern, sonst trifft der Klick das Feld „Notiz“.</summary>
    [Fact]
    public Task Kassa_Given_Abschlussmaske_When_gezaehlter_Bestand_eingetragen_Then_Knopf_bleibt_an_seiner_Stelle() =>
        Render("hell", "kassa-abschluss-differenz", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            pos.ShowClosingCommand.Execute(null);
            await pos.LoadReportAsync();
            await Pump(Settling);
            var before = ButtonRect(window, UiText.T("pos.view.button11.content"));

            pos.CountedCash = "800,00";
            await Pump(Settling);

            Assert.NotEqual("", pos.DifferenceText);
            Assert.Equal(before.Y, ButtonRect(window, UiText.T("pos.view.button11.content")).Y);
            return pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register }));
}
