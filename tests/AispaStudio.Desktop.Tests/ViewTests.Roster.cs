using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 99 (Ä191, Ä250, ADR 0084): Wochenplan, Tageseditor, Reiter der Personenkarte und Anträge im Bereich „Team“, mit echter Eingabe (Klick, Tippen, Strg+S) als Inhaberin.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] OwnerModes = ["Personen", "Wochenplan", "Zeiten", "Lohn", "Rechte und Zuständigkeiten"];

    private static readonly DateOnly RosterTuesday = SpaSample.Day.AddDays(1);

    /// <summary>Team wie <see cref="TeamApi"/> mit dem Stand des Dienstplans zum Prüfen (Lena arbeitet dienstags 9–17 Uhr).</summary>
    private static (StubApi Api, RosterSample Roster) RosterApi()
    {
        var api = TeamApi();
        return (api, new RosterSample(api, SpaSample.Vienna, SpaSample.Day, RosterLena, SpaSample.Marco));
    }

    /// <summary>Team öffnen und die Ansicht „Wochenplan“ anklicken.</summary>
    private static async Task<TeamViewModel> OpenWeekPlan(Window window, MainViewModel main)
    {
        var team = await OpenTeam(window, main);
        await ClickSection(window, "Wochenplan");
        Assert.True(team.ShowsRoster);
        await Pump(Settling);
        Assert.True(team.Plan!.IsLoaded);
        return team;
    }

    /// <summary>Team öffnen, „Wochenplan“ anklicken und in der Werkzeugzeile „Anträge“ (ADR 0098: die Anträge sind eine Seitenleiste des Wochenplans).</summary>
    private static async Task<TeamViewModel> OpenRequests(Window window, MainViewModel main)
    {
        var team = await OpenWeekPlan(window, main);
        await ClickButton(window, Named<Button>(window, "RequestsButton"));
        Assert.True(team.Plan!.IsRequestsOpen);
        Assert.True(Named<SidePanel>(window, "RequestsPanel").IsEffectivelyVisible);
        return team;
    }

    private static Button RosterCellButton(Window window, string person, string day) =>
        window.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rcell") && b.IsEffectivelyVisible
            && (AutomationProperties.GetName(b) ?? "").StartsWith($"{person}, {day}", StringComparison.Ordinal));

    private static async Task ClickCell(Window window, string person, string day)
    {
        var cell = RosterCellButton(window, person, day);
        cell.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, cell);
        await Pump(Settling);
    }

    private static async Task ClickButton(Window window, Control button)
    {
        button.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, button);
        await Pump(Settling);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Team_Wochenplan_zeigt_die_Woche_mit_Lena_und_den_Umschalter(string theme)
    {
        var (api, roster) = RosterWeekApi();
        // Für das Hilfebild: Marco an den Werktagen und die Öffnung 9 bis 18 Uhr, damit die Besetzung (T-102, T-346) Stunden mit einer und zwei Personen und je Tag eine Lücke zeigt.
        foreach (var (offset, from, until) in new[] { (-1, 9, 17), (0, 10, 18), (1, 10, 18), (2, 9, 17), (3, 10, 18), (4, 9, 17) })
        {
            roster.Plan(SpaSample.Marco, RosterTuesday.AddDays(offset), false, new RosterEntry(RosterKind.Work, SpaSample.Vienna.Id, new(from, 0), new(until, 0)));
        }

        roster.OpenHours = (9, 18);
        return Render(theme, "verwaltung-team-wochenplan", async (window, main) =>
        {
            await SetSize(window, 1920, 1080);
            var team = await OpenWeekPlan(window, main);

            Assert.Equal(OwnerModes, window.GetVisualDescendants().OfType<TabButton>().Where(t => t.IsEffectivelyVisible).Select(t => t.Content as string).Where(OwnerModes.Contains));
            Assert.True(Shows(window, "Woche ab Mo. 19.10."));
            Assert.True(Shows(window, "9–17"));
            Assert.Contains("Lena Huber, Di. 20.10.", AutomationProperties.GetName(RosterCellButton(window, "Lena Huber", "Di.")), StringComparison.Ordinal);
            Assert.False(Named<Control>(window, "TeamList").IsEffectivelyVisible);
            Assert.False(Named<Control>(window, "Footer").IsEffectivelyVisible);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Lena_Dienstag_9_bis_17_When_die_Managerin_12_bis_20_eintippt_und_Strg_S_drueckt_Then_geht_genau_dieser_Dienst_an_die_API()
    {
        var (api, roster) = RosterApi();
        return Render("hell", "verwaltung-team-wochenplan-tag", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            await ClickCell(window, "Lena Huber", "Di.");
            Assert.True(Named<Control>(window, "DayEditor").IsEffectivelyVisible);
            Assert.Equal("Lena Huber, Di. 20.10.", Named<TextBlock>(window, "DayHeading").Text);

            await TypeIntoTime(window, "Dienst 1 Beginn", "12:00");
            await TypeIntoTime(window, "Dienst 1 Ende", "20:00");
            await ClickButton(window, Named<CheckBox>(window, "ImmediateBox"));
            Assert.True(team.HasUnsavedChanges);
            PressSave(window);
            await Pump(Settling);

            var put = Assert.Single(api.Calls, c => c.Route == $"PUT /api/locations/{SpaSample.LocationId}/roster/{RosterLena.Id}/{RosterTuesday:yyyy-MM-dd}");
            var body = JsonSerializer.Deserialize<RosterDayInput>(put.Body!, ApiClient.Json)!;
            Assert.Equal(new RosterEntry(RosterKind.Work, SpaSample.LocationId, new TimeOnly(12, 0), new TimeOnly(20, 0)), Assert.Single(body.Entries));
            Assert.False(body.Draft);
            Assert.Equal(UiText.T("roster.dayEditor.saved"), team.Toast.Text);
            Assert.False(team.HasUnsavedChanges);
            Assert.NotNull(roster.PlannedCell(RosterLena, RosterTuesday));
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Urlaub_mit_drei_gebuchten_Terminen_When_die_Managerin_klickt_und_speichert_Then_warnt_die_Maske_mit_der_Zahl_3()
    {
        var (api, roster) = RosterApi();
        roster.Outside = 3;
        return Render("hell", "verwaltung-team-wochenplan-warnung", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            await ClickCell(window, "Lena Huber", "Di.");

            await ClickSection(window, "Urlaub");
            await ClickButton(window, Named<CheckBox>(window, "ImmediateBox"));
            PressSave(window);
            await Pump(Settling);

            Assert.True(Shows(window, "3 Termine liegen jetzt außerhalb des Dienstes."));
            Assert.True(Shows(window, "Gast 1"));
            Assert.True(Named<Button>(window, "SuggestButton").IsEffectivelyVisible);
            var put = Assert.Single(api.Calls, c => c.Route.StartsWith("PUT /api/locations/", StringComparison.Ordinal));
            Assert.Equal(RosterKind.Vacation, Assert.Single(JsonSerializer.Deserialize<RosterDayInput>(put.Body!, ApiClient.Json)!.Entries).Kind);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Lena_gewaehlt_When_der_Reiter_Dienstplan_und_Abwesenheit_geklickt_wird_Then_zeigt_die_Karte_nur_ihre_Woche()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-karte-dienstplan", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardTab(window, "Dienstplan und Abwesenheit");
            await Pump(Settling);
            var card = team.Card!;
            Assert.True(card.Roster!.IsLoaded);

            Assert.True(Named<Control>(window, "RosterSection").IsEffectivelyVisible);
            Assert.True(Shows(window, "9–17"));
            Assert.Contains(api.Calls, c => c.Route == $"GET /api/locations/{SpaSample.LocationId}/roster?from=2026-10-19&employeeId={RosterLena.Id}");
            Assert.False(card.HasSaveBar);
            await ClickCell(window, "Lena Huber", "Di.");
            Assert.True(Named<Control>(window, "DayEditor").IsEffectivelyVisible);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Lenas_Karte_im_Reiter_Dienstplan_When_Anspruch_eingetragen_und_gespeichert_wird_Then_zeigt_das_Urlaubskonto_den_Rest()
    {
        var (api, roster) = RosterApi();
        // Lena arbeitet dienstags: ein Urlaubstag vor „heute“ ist genommen, zwei danach sind geplant.
        roster.PlanVacation(RosterLena, RosterTuesday.AddDays(-7), RosterTuesday.AddDays(-7));
        roster.PlanVacation(RosterLena, RosterTuesday.AddDays(7), RosterTuesday.AddDays(14));
        return Render("hell", "verwaltung-team-karte-urlaubskonto", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardTab(window, "Dienstplan und Abwesenheit");
            await Pump(Settling);
            var leave = team.Card!.Leave!;
            Assert.True(leave.IsLoaded);
            Assert.True(Named<Control>(window, "LeaveAccountSection").IsEffectivelyVisible);
            Assert.Equal("Urlaubskonto 2026", Named<TextBlock>(window, "LeaveHeading").Text);
            Assert.Equal("–", Named<TextBlock>(window, "LeaveRemainingText").Text);

            await TypeInto(window, "LeaveEntitlementField", "25");
            await TypeInto(window, "LeaveCarriedOverField", "2,5");
            Assert.True(team.Card.HasUnsavedChanges);
            await ClickButton(window, Named<Button>(window, "LeaveSaveButton"));
            await Pump(Settling);

            Assert.Equal(new LeaveEntitlementInput(25, 2.5m), roster.Leave[(RosterLena.Id, 2026)]);
            Assert.Equal("1 Tag", Named<TextBlock>(window, "LeaveTakenText").Text);
            Assert.Equal("2 Tage", Named<TextBlock>(window, "LeavePlannedText").Text);
            Assert.Equal("24,5 Tage", Named<TextBlock>(window, "LeaveRemainingText").Text);
            Assert.False(team.Card.HasUnsavedChanges);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Wochenplan_When_auf_den_Namen_geklickt_wird_Then_oeffnet_die_Karte_im_Reiter_Dienstplan()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-wochenplan-name", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            var name = window.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("link") && b.IsEffectivelyVisible && b.Content as string == "Lena Huber");

            await ClickButton(window, name);

            Assert.True(team.ShowsPeople);
            Assert.Equal("Lena Huber", team.Card?.Title);
            Assert.Equal((PersonCardViewModel.WorkTimeArea, PersonCardViewModel.RosterTab), (team.Card?.SelectedTab, team.Card?.FocusedSection));
            Assert.True(Named<Control>(window, "RosterSection").IsEffectivelyVisible);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_ein_offener_Tag_mit_Aenderung_When_auf_Personen_geklickt_wird_Then_fragt_die_Maske()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-wochenplan-frage", async (window, main) =>
        {
            var team = await OpenWeekPlan(window, main);
            await ClickCell(window, "Lena Huber", "Di.");
            await TypeInto(window, "DayNote", "Dienst getauscht mit Marco");

            await ClickSection(window, "Personen");

            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Änderungen speichern?", dialog.Title);
            Assert.True(team.ShowsRoster);
            Assert.Contains("Dienstplan", dialog.Message, StringComparison.Ordinal);
            return team;
        }, api);
    }

    [Fact]
    public Task Given_Antraege_When_genehmigt_mit_Terminen_Then_fragt_die_Maske_mit_der_Zahl_und_POST_approve()
    {
        var (api, _) = RosterApi();
        var request = RosterSample.Request(RosterLena, RosterKind.Vacation, 8, 12, affected: 3, note: "Familienfeier");
        api.On("GET /api/absence-requests", new List<AbsenceRequestDto> { request }).On($"POST /api/absence-requests/{request.Id}/approve", null);
        return Render("hell", "verwaltung-team-antraege", async (window, main) =>
        {
            var team = await OpenRequests(window, main);
            Assert.True(Shows(window, "Urlaub, 8.3.2027 bis 12.3.2027"));
            Assert.True(Shows(window, "In dieser Zeit liegen 3 Termine."));

            var approve = window.GetVisualDescendants().OfType<Button>().First(b => b.IsEffectivelyVisible && b.Content as string == "Genehmigen");
            await ClickButton(window, approve);
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Abwesenheit genehmigen?", dialog.Title);
            Assert.Contains("3 Termine von Lena Huber", dialog.Message, StringComparison.Ordinal);
            dialog.ConfirmCommand.Execute(null);
            await Pump(Settling);

            Assert.Single(api.Calls, c => c.Route == $"POST /api/absence-requests/{request.Id}/approve");
            Assert.True(Shows(window, "Es gibt keine offenen Anträge."));
            return team;
        }, api);
    }

    [Fact]
    public Task Given_keine_Antrags_Route_When_die_Inhaberin_Antraege_klickt_Then_steht_der_Leerzustand_da()
    {
        var (api, _) = RosterApi();
        return Render("hell", "verwaltung-team-antraege-leer", async (window, main) =>
        {
            var team = await OpenRequests(window, main);

            Assert.True(Shows(window, "Es gibt keine offenen Anträge."));
            Assert.False(team.Requests!.HasLoadError);
            return team;
        }, api);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Given_Rezeption_When_sie_Team_oeffnet_Then_steht_nur_der_Wochenplan_da_und_die_Zellen_sind_nicht_klickbar(string theme)
    {
        var (api, _) = RosterApi();
        api.On("GET /api/auth/me", Reception());
        for (var day = 0; day < 7; day++)
        {
            var date = SpaSample.Day.AddDays(day - (((int)SpaSample.Day.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            api.OnFile($"GET /api/locations/{SpaSample.Vienna.Id}/roster/day/pdf?date={date}", ExportSamplePdf("dienste-am-tag.pdf"), $"Dienste-Wien-{date}.pdf");
        }

        var suffix = theme == "hell" ? "" : "-dunkel";
        return Render(theme, $"verwaltung-team-wochenplan-rezeption{suffix}", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await Pump(Settling);

            Assert.True(team.ShowsRoster);
            Assert.False(Named<Control>(window, "TeamModes").IsEffectivelyVisible);
            Assert.False(Named<Control>(window, "TeamList").IsEffectivelyVisible);
            Assert.True(Shows(window, "9–17"));
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("rcell") && b.IsEffectivelyVisible);
            var cell = window.GetVisualDescendants().OfType<ContentControl>().First(c => c.Classes.Contains("rcell") && c is not Button && c.IsEffectivelyVisible
                && (AutomationProperties.GetName(c) ?? "").StartsWith("Lena Huber, Di.", StringComparison.Ordinal));
            Assert.Equal(1, cell.Opacity);
            Assert.False(cell.Focusable);
            var peer = ControlAutomationPeer.CreatePeerForElement(cell);
            Assert.StartsWith("Lena Huber, Di. 20.10.: Dienst 9 bis 17 Uhr", peer.GetName(), StringComparison.Ordinal);
            Assert.Equal(AutomationControlType.Text, peer.GetAutomationControlType());
            ClickCenter(window, cell);
            await Pump(Settling);
            Assert.Null(team.Plan!.Day);
            window.MouseMove(new Point(4, 4));
            await Pump(Settling);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("link") && b.IsEffectivelyVisible && b.Content as string == "Lena Huber");
            // Die eigenen Erinnerungen lädt der Kalender für jede Person (Slice 117); Personaldaten anderer bleiben ungeladen.
            Assert.DoesNotContain(api.Calls, c => c.Route.StartsWith("GET /api/staff", StringComparison.Ordinal)
                && !c.Route.StartsWith("GET /api/staff-duties/reminders", StringComparison.Ordinal));
            await SetSize(window, 1920, 1080);
            await SaveEmptyFrame(window, $"verwaltung-team-wochenplan-rezeption-1920{suffix}");
            await SetSize(window, 1100, 680);
            await SaveEmptyFrame(window, $"verwaltung-team-wochenplan-rezeption-1100{suffix}");

            // Ohne eigenen Dienstplan bleibt der Rezeption im Dialog nur „Dienste am Tag“.
            ClickCenter(window, VisibleNamed<Button>(window, "RosterExportButton"));
            await Pump(Settling);
            var dialog = Assert.IsType<RosterExportDialogViewModel>(VisibleNamed<Border>(window, "DialogCard").DataContext);
            await SaveExportFrame(window, dialog, $"p6-export-rezeption-1100{suffix}");
            Assert.Equal([RosterExportKind.DutyDay], dialog.Kinds.Select(k => k.Kind));
            Assert.True(dialog.HasPreviewImage, dialog.PreviewError);
            await SetSize(window, 1920, 1080);
            await SaveEmptyFrame(window, $"p6-export-rezeption-1920{suffix}");
            return team;
        }, api);
    }
}
