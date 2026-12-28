using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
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

    /// <summary>Ein leer verlassenes Pflichtfeld meldet den Fehler selbst; mit der Kassa wechselt auch die Lade, und der Fehler geht mit (T-355).</summary>
    [Fact]
    public Task Kassa_Given_Betragsfelder_leer_verlassen_When_Kassa_gewechselt_Then_ohne_Fehler() =>
        Render("hell", "kassa-wechsel-ohne-feldfehler", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            await pos.ShowClosingCommand.ExecuteAsync(null);
            await Pump(Settling);
            var counted = Named<MoneyField>(window, "CountedCashBox");
            var amount = Named<MoneyField>(window, "MovementAmountBox");
            counted.Focus();
            amount.Focus();
            Named<TextBox>(window, "MovementReasonBox").Focus();
            await Pump();
            Assert.NotNull(counted.Error);
            Assert.NotNull(amount.Error);

            pos.Register = pos.Registers[1];
            await Pump();

            Assert.Null(counted.Error);
            Assert.Null(amount.Error);
            return pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register, SpaSample.Register with { Id = Guid.NewGuid(), Code = "K2" } }));

    /// <summary>
    /// Frühere Abschlüsse (T-351): direkt nach dem Abschluss geöffnet, steht der gewählte links und es gibt genau einen „Drucken“, den der Leiste.
    /// Der Bericht bleibt auch bei Mindestbreite neben der Leiste lesbar.
    /// </summary>
    [Theory]
    [InlineData(1920, 1009)]
    [InlineData(1100, 700)]
    public Task Kassa_Given_frueherer_Abschluss_gewaehlt_Then_links_der_Bericht_und_genau_ein_Druckknopf(int width, int height)
    {
        var now = DayReport() with { Id = Guid.NewGuid(), CountedCash = 356.30m, Difference = -1.50m };
        var past = Enumerable.Range(1, 12).Select(day => now with
        {
            Id = Guid.NewGuid(),
            From = SpaSample.At(19, 5).AddDays(-day - 1),
            Until = SpaSample.At(19, 5).AddDays(-day),
            Revenue = 1100m + (day * 37.50m),
            Difference = day % 4 == 0 ? -2m : 0,
        });
        var closings = $"/api/pos/registers/{SpaSample.Register.Id}/day-closings";
        return Render("hell", $"kassa-fruehere-abschluesse-{width}", async (window, main) =>
        {
            window.Width = width;
            window.Height = height;
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            pos.Dialogs = new FakeDialogs().Answer(ConfirmChoice.Confirmed);
            await pos.ShowClosingCommand.ExecuteAsync(null);
            pos.CountedCash = "356,30";
            await pos.CloseDayCommand.ExecuteAsync(null);
            await pos.OpenPastClosingsCommand.ExecuteAsync(null);
            await Pump(Settling);
            // Ohne Auswahl fehlt der Fuß: auch dann bleibt unten Platz für die runde KI-Schaltfläche, sie verdeckte sonst Beträge.
            var list = window.GetVisualDescendants().OfType<ListBox>().First(l => l.Name == "PastClosingsList");
            Assert.True(list.TranslatePoint(new Point(0, list.Bounds.Height), window)!.Value.Y <= height - 76);
            pos.PastClosings!.Selected = pos.PastClosings.Rows[4];
            await Pump(Settling);
            list.ContainerFromIndex(4)!.Focus();
            await Pump();

            var visible = window.GetVisualDescendants().OfType<PosView>().First().GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).ToList();
            Assert.Single(visible.OfType<Button>(), b => b.Name == "PrintButton");
            var title = Assert.Single(visible.OfType<TextBlock>(), t => t.Text == "Tagesabschluss vom 15.10.2026");
            Assert.True(title.DesiredSize.Width <= title.Bounds.Width + 1);
            var report = title.FindAncestorOfType<Border>()!;
            Assert.True(report.Bounds.Width >= 480, $"Bericht nur {report.Bounds.Width} breit");
            return pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register }).On($"POST {closings}", now).On($"GET {closings}", new DayClosingPage([now, .. past], Guid.NewGuid())));
    }

    /// <summary>Bericht und Eingaben stehen links nebeneinander (T-356): Wer den Bestand einträgt, liest den Soll-Bestand direkt daneben ab.</summary>
    [Theory]
    [InlineData(1920, 1009)]
    [InlineData(1100, 680)]
    public Task Kassa_Given_Kassenlade_Then_stehen_die_Eingaben_direkt_neben_dem_Bericht(int width, int height) =>
        Render("hell", $"kassa-kassenlade-{width}", async (window, main) =>
        {
            window.Width = width;
            window.Height = height;
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            await pos.ShowClosingCommand.ExecuteAsync(null);
            await Pump(Settling);

            var report = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == pos.ReportTitle).FindAncestorOfType<Border>()!;
            var inputs = Named<StackPanel>(window, "ClosingSideColumn");
            var reportRight = report.TranslatePoint(new Point(report.Bounds.Width, 0), window)!.Value.X;
            var inputsLeft = inputs.TranslatePoint(default, window)!.Value.X;
            Assert.Equal(16, inputsLeft - reportRight, 1.0);
            Assert.Equal(380, inputs.Bounds.Width, 1.0);
            Assert.True(inputsLeft + inputs.Bounds.Width <= width - 16 + 1, $"Eingaben enden bei {inputsLeft + inputs.Bounds.Width}");
            if (width == 1920)
            {
                Assert.Equal(720, report.Bounds.Width, 1.0);
            }

            return pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register }));

    /// <summary>Im kleinsten Fenster bleibt die Überschrift des Berichts samt Hilfe neben „Frühere Abschlüsse“ lesbar, und „Buchen“ ist durch Rollen erreichbar (T-357).</summary>
    [Theory]
    [InlineData(TextSize.Normal)]
    [InlineData(TextSize.Large)]
    [InlineData(TextSize.ExtraLarge)]
    public Task Kassa_Given_kleinstes_Fenster_Then_Ueberschrift_lesbar_und_Buchen_erreichbar(TextSize size) =>
        Render("hell", $"kassa-kassenlade-klein-{size}".ToLowerInvariant(), async (window, main) =>
        {
            window.Width = 1100;
            window.Height = 680;
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            var pos = shell.Pos;
            await shell.CheckoutAsync(SpaSample.Paying);
            ChooseTextSize(main, size);
            await pos.ShowClosingCommand.ExecuteAsync(null);
            await Pump(Settling);

            var title = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.IsEffectivelyVisible && t.Text == pos.ReportTitle);
            var help = title.GetVisualParent()!.GetVisualDescendants().OfType<HelpButton>().Single();
            var helpRight = help.TranslatePoint(new Point(help.Bounds.Width, 0), window)!.Value.X;
            var pastLeft = Named<Button>(window, "PastClosingsButton").TranslatePoint(default, window)!.Value.X;
            var inputs = Named<StackPanel>(window, "ClosingSideColumn");
            var book = inputs.GetVisualDescendants().OfType<Button>().Single(b => b.Command == pos.AddMovementCommand);
            book.BringIntoView();
            await Pump();
            var scroller = inputs.FindAncestorOfType<ScrollViewer>()!;
            var bookBottom = book.TranslatePoint(new Point(0, book.Bounds.Height), scroller)!.Value.Y;
            scroller.ScrollToEnd();
            await Pump();
            var inputsBottom = inputs.TranslatePoint(new Point(0, inputs.Bounds.Height), window)!.Value.Y;

            Assert.Multiple(
                () => Assert.True(helpRight <= pastLeft, $"Hilfe endet bei {helpRight}, der Knopf beginnt bei {pastLeft}"),
                () => Assert.True(bookBottom <= scroller.Bounds.Height, $"„Buchen“ endet bei {bookBottom}, der Rollbereich bei {scroller.Bounds.Height}"),
                () => Assert.True(inputsBottom <= window.Height - 76, $"Die Eingaben enden bei {inputsBottom} unter der KI-Schaltfläche"));
            return pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register }));

    /// <summary>Neben der runden KI-Schaltfläche ist Platz: Dann rollt die Eingabespalte nur, wenn ihr Inhalt wirklich nicht passt (T-357).</summary>
    [Fact]
    public Task Kassa_Given_breites_niedriges_Fenster_Then_rollen_die_Eingaben_nicht_ohne_Grund() =>
        Render("hell", "kassa-kassenlade-niedrig", async (window, main) =>
        {
            window.Width = 1536;
            window.Height = 785;
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;
            await shell.CheckoutAsync(SpaSample.Paying);
            await shell.Pos.ShowClosingCommand.ExecuteAsync(null);
            await Pump(Settling);

            var scroller = Named<StackPanel>(window, "ClosingSideColumn").FindAncestorOfType<ScrollViewer>()!;
            Assert.True(scroller.Extent.Height <= scroller.Viewport.Height, $"Inhalt {scroller.Extent.Height}, Platz {scroller.Viewport.Height}");
            return shell.Pos;
        }, Api().On("GET /api/pos/registers", new[] { SpaSample.Register }));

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
