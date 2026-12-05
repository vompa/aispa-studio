using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Kopf und Reiter der Seitenleisten des Kalenders folgen dem Sprachwechsel (T-208, ADR 0112).</summary>
public sealed class SidePanelLanguageTests
{
    private static readonly TimeZoneInfo Vienna = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => TestData.At(10);

        public override TimeZoneInfo LocalTimeZone => Vienna;
    }

    [Fact]
    public async Task Titel_Reiter_und_Hinweis_am_Kreuz_aller_offenen_Seiten_folgen_dem_Sprachwechsel()
    {
        var appointment = TestData.Appointment(10, TestData.Anna);
        var api = new StubApi()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .On($"GET /api/locations/{TestData.LocationId}/resources", TestData.Resources)
            .On($"GET /api/locations/{TestData.LocationId}/calendar?date=2027-03-01", TestData.Day(appointment));
        var translator = new I18NextTranslator();
        var vm = new CalendarViewModel(api.Client(), TestData.Reception(), null, new FixedTime(), translator: translator);
        await vm.InitializeAsync();
        await vm.LoadAsync();
        vm.OpenAppointment(appointment);
        vm.OpenWaitlistCommand.Execute(null);
        vm.OpenRequestCommand.Execute(null);
        vm.OpenFreeTimeCommand.Execute(null);
        vm.OpenMessagesCommand.Execute(null);

        var pages = vm.OpenPanels.Select(tab => (Tab: tab, tab.Panel, Before: Texts(tab.Panel), Changed: new List<string?>(), TabChanged: new List<string?>())).ToList();
        Assert.Equal(5, pages.Count);
        foreach (var page in pages)
        {
            ((INotifyPropertyChanged)page.Panel).PropertyChanged += (_, e) => page.Changed.Add(e.PropertyName);
            page.Tab.PropertyChanged += (_, e) => page.TabChanged.Add(e.PropertyName);
        }

        var room = new AbsenceAssistantViewModel(api.Client(), TestData.LocationId, Guid.NewGuid(), "Raum Zeder",
            texts => DayLayout.ClosurePeriod(TestData.At(10), TestData.At(12), Vienna, texts), Vienna, _ => Task.CompletedTask, () => { }, translator);
        var roomBefore = (room.PanelTitle, room.PanelSubtitle);
        var roomChanged = new List<string?>();
        room.PropertyChanged += (_, e) => roomChanged.Add(e.PropertyName);
        var waitlist = pages.Select(p => p.Panel).OfType<WaitlistViewModel>().Single();
        var print = (Hint: waitlist.PrintHint, Button: waitlist.Document!.PrintLabel);
        var printChanged = new List<string?>();
        waitlist.PropertyChanged += (_, e) => printChanged.Add(e.PropertyName);
        waitlist.Document.PropertyChanged += (_, e) => printChanged.Add(e.PropertyName);

        translator.ChangeLanguage(I18NextTranslator.PseudoLanguage);

        Assert.Contains(nameof(room.PanelSubtitle), roomChanged);
        Assert.NotEqual(roomBefore.PanelSubtitle, room.PanelSubtitle);
        Assert.Contains(nameof(waitlist.PrintHint), printChanged);
        Assert.NotEqual(print.Hint, waitlist.PrintHint);
        Assert.Contains(nameof(DocumentActionsViewModel.PrintLabel), printChanged);
        Assert.NotEqual(print.Button, waitlist.Document.PrintLabel);

        foreach (var (tab, panel, before, changed, tabChanged) in pages)
        {
            var after = Texts(panel);
            Assert.Contains(nameof(ISidePanel.PanelTabText), changed);
            Assert.Contains(nameof(ISidePanel.PanelCloseTip), changed);
            Assert.NotEqual(before.Tab, after.Tab);
            Assert.NotEqual(before.CloseTip, after.CloseTip);
            Assert.Contains(nameof(SidePanelTab.Text), tabChanged);
            Assert.Contains(nameof(SidePanelTab.Tip), tabChanged);
            Assert.Equal(after.Tab, tab.Text);
            // Der Titel des Termins ist der Name des Gasts.
            if (panel.PanelKind != PanelKind.Appointment)
            {
                Assert.Contains(nameof(ISidePanel.PanelTitle), changed);
                Assert.NotEqual(before.Title, after.Title);
            }
        }

        GC.KeepAlive(vm);
        GC.KeepAlive(room);
    }

    private static (string Title, string Tab, string CloseTip) Texts(ISidePanel panel) => (panel.PanelTitle, panel.PanelTabText, panel.PanelCloseTip);
}
