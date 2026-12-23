using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>T-425: Zählzeile „x von y“ über den Listen, deren Gesamtzahl der Server nennt (Kunden, Verlauf, Belege), je Maske ein Test mit Bildern.</summary>
public sealed partial class ViewTests
{
    private const string BergSearch = "GET /api/customers/hits?search=berg&skip=0&take=25";

    [Fact]
    public async Task Kunden_Zaehlzeile_zeigt_x_von_y_mit_Suche_und_bleibt_ohne_Treffer_stehen()
    {
        try
        {
            await Render("hell", "zaehlzeile-kunden-hilfe-gross", async (window, main) =>
            {
                var calendar = await SignedInCalendar(main);
                var shell = (ShellViewModel)main.Content!;
                shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Customers);
                await shell.Customers.SearchAsync("berg");
                await Pump(Settling);
                var bar = Named<ListCountBar>(window, "HitCountBar");
                Assert.Equal("3 von 4.210 Kunden", bar.Text);
                Assert.False(ResetIn(bar).IsEffectivelyVisible);
                SaveShot(window, "zaehlzeile-kunden", "hell");

                await shell.Customers.SearchAsync("nichts");
                await Pump(Settling);
                Assert.True(bar.IsEffectivelyVisible);
                Assert.Equal("0 von 4.210 Kunden", bar.Text);
                SaveShot(window, "zaehlzeile-kunden-leer", "hell");

                await shell.Customers.SearchAsync("berg");
                await AssertCountBarFitsNarrow(window, main, bar);
                return calendar;
            }, Api().On(BergSearch, new CustomerSearchPage([.. ThreeBergCustomers()], 3, 4210))
                .On("GET /api/customers/hits?search=nichts&skip=0&take=25", new CustomerSearchPage([], 0, 4210)));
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
    public async Task Verlauf_Zaehlzeile_zeigt_alle_Eintraege_und_mit_Filter_x_von_y_ohne_dass_die_Liste_springt()
    {
        var sample = ActivitySample(leadership: true);
        try
        {
            await Render("hell", "zaehlzeile-verlauf-hilfe-gross", async (window, main) =>
            {
                var calendar = await SignedInCalendar(main);
                var shell = (ShellViewModel)main.Content!;
                await OpenActivity(shell);
                var page = window.GetVisualDescendants().OfType<ActivityView>().Single();
                var bar = Named<ListCountBar>(page, "ActivityCountBar");
                Assert.Equal("1.340 Einträge", bar.Text);
                var top = TopOf(window, Named<ListBox>(page, "List"));
                SaveShot(window, "zaehlzeile-verlauf", "hell");

                shell.Activity.Channel = shell.Activity.Channels.Single(c => c.Channel == ActivityChannel.Online);
                await OpenActivity(shell, () => shell.Activity.CountText != "1.340 Einträge");
                Assert.Equal("1 von 1.340 Einträgen", bar.Text);
                Assert.Equal(top, TopOf(window, Named<ListBox>(page, "List")), 0.5);
                // „Filter zurücksetzen“ steht in der Filterzeile, nicht doppelt in der Zählzeile.
                Assert.False(ResetIn(bar).IsEffectivelyVisible);
                Assert.True(Named<Button>(page, "ResetChip").IsEffectivelyVisible);
                SaveShot(window, "zaehlzeile-verlauf-filter", "hell");

                await AssertCountBarFitsNarrow(window, main, bar);
                return calendar;
            }, Api().On(ActivityToday, sample with { Matching = 1340, All = 1340 })
                .On($"{ActivityToday}&channel=Online", new ActivityPage([sample.Items.First(i => i.Channel == ActivityChannel.Online)], null, Matching: 1, All: 1340)));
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
    public async Task Belege_Zaehlzeile_zeigt_den_Tag_und_mit_Suche_x_von_y_ohne_dass_die_Liste_springt()
    {
        var receipts = $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts";
        var receipt = SpaSample.Receipt();
        try
        {
            await Render("hell", "zaehlzeile-belege-hilfe-gross", async (window, main) =>
            {
                var pos = await OpenReceipts(main);
                var bar = Named<ListCountBar>(window, "ReceiptCountBar");
                var list = window.GetVisualDescendants().OfType<ListBox>().Single(l => ReferenceEquals(l.ItemsSource, pos.Receipts));
                Assert.Equal("1 Beleg", bar.Text);
                var top = TopOf(window, list);
                SaveShot(window, "zaehlzeile-belege", "hell");

                pos.ReceiptSearch = "huber";
                await pos.LoadReceiptsAsync();
                await Pump(Settling);
                Assert.Equal("1 von 2.914 Belegen", bar.Text);
                Assert.Equal(top, TopOf(window, list), 0.5);
                Assert.False(ResetIn(bar).IsEffectivelyVisible);
                SaveShot(window, "zaehlzeile-belege-suche", "hell");

                await AssertCountBarFitsNarrow(window, main, bar);
                return pos;
            }, Api().On($"{receipts}?date=2026-10-19", new List<ReceiptDto> { receipt })
                .On($"{receipts}?q=huber", new List<ReceiptDto> { receipt })
                .On($"{receipts}/count?q=huber", new ReceiptCountDto(1, 2914)));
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
}
