using AispaStudio.Contracts;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Paket 6, Kriterium K2: Hinweise und Anordnung der Bedienelemente; Teil der Ansichtstests, weil sie deren Hilfen nutzen. Die Hover-Tests zu gesperrten Knöpfen folgen in Teil B.</summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Kassa_KI_und_Hilfe_steht_nicht_neben_Bezahlen_auch_bei_Sehr_gross_im_Mindestfenster() => Render("hell", "kassa-ki-knopf-bezahlen", async (window, main) =>
    {
        await SignedInCalendar(main);
        var shell = (ShellViewModel)main.Content!;
        await shell.CheckoutAsync(SpaSample.Paying);
        ChooseTextSize(main, TextSize.ExtraLarge);
        await SetWindowSize(window, 1100, 680);
        var page = Named<ScrollViewer>(window, "PageScroll");
        page.Offset = new Avalonia.Vector(0, page.Extent.Height);
        await Pump(Settling);

        var fab = InWindow(window, Named<Button>(window, "CompanionFab"));
        var pay = InWindow(window, Named<Button>(window, "PayButton"));
        Assert.False(fab.Intersects(pay), $"Der KI-Knopf {fab} liegt auf „Bezahlen“ {pay}");
        Assert.False(fab.Top < pay.Bottom && fab.Bottom > pay.Top, $"Der KI-Knopf {fab} steht neben „Bezahlen“ {pay}");
        return shell.Pos;
    });
}

public sealed partial class ViewTests
{
    private sealed class DayBeforeSampleTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => SpaSample.At(11, 40).AddDays(-1);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    [Theory]
    [InlineData("CompleteButton")]
    [InlineData("NoShowButton")]
    public Task Terminfenster_gesperrtes_Erledigt_und_Nicht_erschienen_nennen_beim_Daraufzeigen_den_Grund(string buttonName) => Render("hell", "termin-gesperrt-hinweis-" + buttonName, async (window, main) =>
    {
        var calendar = await SignedInCalendar(main);
        calendar.OpenAppointment(SpaSample.Selected);
        await Pump();
        window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().Single(t => t.Name == "MoreToggle").IsChecked = true;
        await Pump();

        var button = Named<Button>(window, buttonName);
        Assert.False(button.IsEffectivelyEnabled);
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        await Pump(Settling + 10);
        Assert.Equal("Verfügbar ab dem Tag des Termins.", ToolTip.GetTip(button));
        Assert.True(ToolTip.GetIsOpen(button), "Der Grund erscheint beim Daraufzeigen");
        return calendar;
    }, Api().On($"GET /api/locations/{SpaSample.LocationId}/calendar?date={SpaSample.Day.AddDays(-1):yyyy-MM-dd}", SpaSample.CalendarDay()), time: new DayBeforeSampleTime());

    [Fact]
    public Task Berichte_gesperrtes_Mit_KI_auswerten_nennt_beim_Daraufzeigen_den_Grund() => Render("hell", "berichte-ki-gesperrt-hinweis", async (window, main) =>
    {
        var (shell, _) = await OpenReports(window, main, ReportsViewModel.ManagementTab);
        await Pump(Settling);

        var button = Named<Button>(window, "ManagementAnalyzeButton");
        Assert.False(button.IsEffectivelyEnabled);
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseMove(center);
        await Pump(Settling + 10);
        Assert.True(ToolTip.GetIsOpen(button), "Der Grund erscheint beim Daraufzeigen");
        return shell.AdminPage;
    }, ReportsApi());
}
