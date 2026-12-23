using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 98 (Ä191, Ä250, ADR 0084): Bereich „Team“ mit Personenkarte, mit echter Eingabe (Klick, Tippen, Strg+S) als Inhaberin.</summary>
public sealed partial class ViewTests
{
    private static readonly string[] CardAreas = ["Profil", "Arbeitszeit", "Lohn und Akte"];

    /// <summary>Lena arbeitet dienstags 9–17 Uhr in Wien; ihre Woche und die von Marco liefert der Dienstplan-Stub (Slice 99).</summary>
    private static readonly EmployeeDto RosterLena = SpaSample.Lena with { WorkingHours = [new WorkingHours(SpaSample.LocationId, DayOfWeek.Tuesday, new(9, 0), new(17, 0))] };

    /// <summary>
    /// Behandlungen wie <see cref="TreatmentApi"/> (Lena hat Hot Stone) plus Team: Lena mit Zugang als Therapeutin, Marco als Standortleitung, Elif eingeladen,
    /// Johanna ausgeschieden.
    /// </summary>
    private static StubApi TeamApi()
    {
        var employees = SpaSample.Resources.Employees.Select(e => e == SpaSample.Lena ? e with { QualificationIds = [HotStoneQualification.Id], WorkingHours = RosterLena.WorkingHours } : e).ToList();
        var lena = employees.Single(e => e.Id == SpaSample.Lena.Id);
        var api = TreatmentApi();
        _ = new RosterSample(api, SpaSample.Vienna, SpaSample.Day, RosterLena, SpaSample.Marco);
        return TeamSample.AddTeam(api, employees, [SpaSample.Johanna],
            [
                TeamSample.Access("u-lena", lena, "", StaffRole.Therapist, [SpaSample.LocationId]),
                TeamSample.Access("u-marco", SpaSample.Marco, "", StaffRole.Manager, [SpaSample.LocationId]),
            ],
            [TeamSample.Invitation(SpaSample.Elif.DisplayName, "elif@spa.test", StaffRole.Therapist, [SpaSample.LocationId], SpaSample.Elif.Id)]);
    }

    /// <summary>Verwaltung öffnen und „Team“ anklicken.</summary>
    private static async Task<TeamViewModel> OpenTeam(Window window, MainViewModel main)
    {
        var shell = await OpenAdminPage(window, main);
        await OpenMask(window, shell, "Team");
        var team = shell.AdminPage.Team!;
        Assert.Same(team, shell.AdminPage.Content);
        Assert.True(team.IsLoaded);
        return team;
    }

    /// <summary>„Person hinzufügen“ bzw. „Person einladen“: die festen Knöpfe über der Liste (ADR 0099 Regel 1).</summary>
    private static async Task ClickNew(Window window, string buttonName)
    {
        var button = Named<Button>(window, buttonName);
        Assert.True(button.IsEffectivelyVisible, buttonName);
        ClickCenter(window, button);
        await Pump(Settling);
    }

    private static async Task ClickRow(Window window, string title)
    {
        var row = RowIn(window, "TeamList", title);
        row.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, row);
        await Pump(Settling);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Team_Inhaberin_klickt_Lena_und_findet_alle_Bereiche_mit_den_Kacheln_auf_derselben_Karte(string theme) => Render(theme, "verwaltung-team", async (window, main) =>
    {
        var team = await OpenTeam(window, main);
        await ClickRow(window, "Lena Huber");
        var card = team.Card!;
        Assert.Equal("Lena Huber", card.Title);
        Assert.Equal(CardAreas, Named<Border>(window, "CardTabs").GetVisualDescendants().OfType<TabButton>().Where(t => t.IsEffectivelyVisible).Select(t => t.Content as string));

        // Je Bereich die Blöcke seiner Abschnitte, untereinander auf einer Fläche (ADR 0098).
        var areas = new Dictionary<string, string[]>
        {
            ["Profil"] = ["DetailsSection", "AccessSection", "QualificationsSection", "DutiesHost"],
            ["Arbeitszeit"] = ["RosterSection", "WorkingHoursSection", "TimesSection"],
            ["Lohn und Akte"] = ["PayrollSection", "HrFileHost", "RegulationsHost"],
        };
        foreach (var (label, blocks) in areas)
        {
            await ClickCardArea(window, label);
            Assert.Same(card, team.Card);
            Assert.All(blocks, block => Assert.True(Named<Control>(window, block).IsEffectivelyVisible, $"{label}: {block}"));
            Assert.All(areas.Where(a => a.Key != label).SelectMany(a => a.Value),
                other => Assert.False(window.GetVisualDescendants().OfType<Control>().Any(c => c.Name == other && c.IsEffectivelyVisible), other));
        }

        // Das Handbuchbild zeigt das Profil mit den Kacheln darüber (T-109).
        await ClickCardArea(window, "Profil");
        Assert.Equal(["Nächster Dienst", "Diese Woche", "Resturlaub 2026", "Offene Anträge", "Zertifikate"],
            Named<Control>(window, "OverviewTiles").GetVisualDescendants().OfType<StatTile>().Where(t => t.IsEffectivelyVisible).Select(t => t.Label));
        Assert.Equal("Lena Huber", Named<TextBox>(window, "PersonNameField").Text);
        Assert.True(Shows(window, "Zugang aktiv"));
        Assert.True(Shows(window, "Therapeut:in · Wien Innere Stadt") || Shows(window, "Therapeut:in"));
        return team;
    }, TeamApi());

    [Fact]
    public Task Verwaltung_Team_Zugang_anlegen_Karte_und_Band_enden_bei_der_Formularbreite() => Render("hell", "verwaltung-team-einladen-breite", async (window, main) =>
    {
        await SetSize(window, 1920, 1009);
        var team = await OpenTeam(window, main);
        await ClickNew(window, "NewAccessButton");
        var card = Named<Control>(window, "AccessHost");
        Assert.InRange(card.Bounds.Width, 600, 760.5);
        Assert.Equal(0, LeftOf(window, card) - LeftOf(window, Named<Control>(window, "ProfileColumns")), 1);
        Assert.True(Named<Control>(window, "AccessSection").Bounds.Width <= 720.5);
        return team;
    }, TeamApi());

    [Fact]
    public Task Verwaltung_Team_Einladen_per_Tippen_und_Klick_zeigt_die_Person_als_eingeladen()
    {
        var api = TeamApi();
        return Render("hell", "verwaltung-team-einladen", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickNew(window, "NewAccessButton");
            Assert.True(team.Card?.Access?.IsInvite);
            Assert.False(Named<Control>(window, "CardTitle").IsEffectivelyVisible);
            Assert.False(Named<Control>(window, "CardTabs").IsEffectivelyVisible);

            await TypeInto(window, "InviteNameField", "Nina Koller");
            await TypeInto(window, "InviteEmailField", "nina@spa.test");
            var invite = Named<Button>(window, "InviteButton");
            invite.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, invite);
            await Pump(Settling);

            var post = Assert.Single(api.Calls, c => c.Route == "POST /api/staff/invitations");
            Assert.Equal("nina@spa.test", JsonSerializer.Deserialize<InvitationInput>(post.Body!, ApiClient.Json)!.Email);
            Assert.True(Shows(window, "Einladung an nina@spa.test geschickt."));
            Assert.Contains($"einladung={TeamSample.Token}", Named<TextBox>(window, "InviteLinkField").Text, StringComparison.Ordinal);
            Assert.True(Shows(window, "7 Tage gültig, einmal verwendbar"));
            Assert.Equal("Einladungslink kopieren", Named<Button>(window, "CopyLinkButton").Content);
            var row = RowIn(window, "TeamList", "Nina Koller");
            // Ohne Wahl gilt die Vorgabe des Web-Formulars: Rezeption.
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Rezeption");
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Eingeladen");

            // Die Maus vom Knopf nehmen: sein Hinweis läge im Handbuchbild über der Bestätigung.
            window.MouseMove(new Avalonia.Point(1, 1));
            await Pump(Settling);
            return team;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Team_Strg_S_speichert_die_Stammdaten()
    {
        var api = TeamApi();
        return Render("hell", "verwaltung-team-gespeichert", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");

            await TypeInto(window, "PersonNameField", "Lena Maria Huber");
            PressSave(window);
            await Pump(Settling);

            var put = Assert.Single(api.Calls, c => c.Route == $"PUT /api/employees/{SpaSample.Lena.Id}");
            Assert.Equal("Lena Maria Huber", JsonSerializer.Deserialize<EmployeeInput>(put.Body!, ApiClient.Json)!.DisplayName);
            Assert.False(team.HasUnsavedChanges);
            Assert.Equal("Gespeichert", team.Toast.Text);
            Assert.Equal("Lena Maria Huber", team.SelectedEntry?.Title);
            return team;
        }, api);
    }

    [Fact]
    public Task Verwaltung_Team_Wer_kann_das_Klick_auf_Lena_oeffnet_den_Reiter_Qualifikationen() =>
        Render("hell", "verwaltung-team-wer", async (window, main) =>
        {
            var treatments = await OpenTreatments(window, main);
            await ClickSection(window, "Qualifikationen und Räume");
            var chip = window.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("chip") && b.Content as string == "Lena Huber");
            chip.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, chip);
            await Pump(Settling);

            var shell = (ShellViewModel)main.Content!;
            Assert.Equal("Team", shell.AdminPage.SelectedArea?.Title);
            Assert.Equal("Lena Huber", shell.AdminPage.Team?.Card?.Title);
            Assert.True(Named<Control>(window, "QualificationsSection").IsEffectivelyVisible);
            var manage = window.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Qualifikationen verwalten");
            Named<Button>(window, "AddQualificationButton").BringIntoView();
            await Pump(Settling);
            Assert.True(manage.IsEffectivelyVisible);
            SaveShot(window, "stammdaten-qualifikation-anlegen", "hell");
            return treatments;
        }, TeamApi());

    /// <summary>Jede Zeile der Liste (Person mit Zugang, Leitung, Einladung, Ausgeschiedene, Neu) und jeder Reiter der Karte.</summary>
    private static async Task VisitTeam(Window window, TeamViewModel team, Func<string, Task> visit)
    {
        await ClickRow(window, "Lena Huber");
        foreach (var area in CardAreas)
        {
            await ClickCardArea(window, area);
            await visit($"Lena, {area}");
        }

        await ClickCardTab(window, "Verlauf");
        await visit("Lena, Verlauf offen");
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await Pump(Settling);

        // Slice 99: der Tag im Reiter der Karte, dann Wochenplan (mit Leiste „Anträge“ und offenem Tag), Zeiten und Rechte und Zuständigkeiten (ADR 0098).
        await ClickCardTab(window, "Dienstplan und Abwesenheit");
        await ClickCell(window, "Lena Huber", "Di.");
        await visit("Lena, Dienstplan mit offenem Tag");
        await ClickCardTab(window, "Zeiten");
        await ClickTimesCell(window, "Lena Huber", "Di.");
        await visit("Lena, Zeiten mit offenem Tag");
        foreach (var mode in new[] { "Wochenplan", "Zeiten", "Rechte und Zuständigkeiten" })
        {
            await ClickSection(window, mode);
            await visit(mode);
            if (mode == "Wochenplan")
            {
                // Die Woche auf der Karte hat denselben Knopf, ausgeblendet (dort keine Anträge).
                await ClickButton(window, window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "RequestsButton" && b.IsEffectivelyVisible));
                await visit("Wochenplan, Anträge offen");
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                await Pump(Settling);
                await ClickCell(window, "Lena Huber", "Di.");
                await visit("Wochenplan, Tag offen");
            }

            if (mode == "Zeiten")
            {
                await ClickTimesCell(window, "Lena Huber", "Di.");
                await visit("Zeiten, Tag offen");
            }
        }

        await ClickSection(window, "Personen");
        foreach (var title in new[] { "Marco Berger", "Elif Demir" })
        {
            await ClickRow(window, title);
            await visit(title);
        }

        await ClickNew(window, "AddPersonButton");
        await visit("Person hinzufügen");
        await ClickNew(window, "NewAccessButton");
        await visit("Person einladen");

        team.ShowFormer = true;
        await Pump(Settling);
        await ClickRow(window, "Johanna Lechner");
        await visit("Ausgeschieden");
    }

    [Fact]
    public Task Jede_Seite_Team_hat_fuer_jedes_bedienbare_Element_einen_lesbaren_Namen_erreicht_jedes_mit_Tab_und_meldet_keine_Bindungsfehler() =>
        Render("hell", "namen-team", async (window, main) =>
        {
            var problems = new List<string>();
            return await WithBindingLog(async log =>
            {
                TeamViewModel? team = null;
                await AssertNoBindingErrors(log, "Team öffnen", async () => team = await OpenTeam(window, main));
                await VisitTeam(window, team!, async state =>
                {
                    await AssertNoBindingErrors(log, state, () => Task.CompletedTask);
                    var view = window.GetVisualDescendants().OfType<TeamView>().Single();
                    ScanNames(view, state, problems, onlyEnabled: true);

                    problems.AddRange(await TabProblems(window, $"Team, {state}"));
                });
                await AssertNoBindingErrors(log, "Anderer Bereich", async () =>
                {
                    var shell = (ShellViewModel)main.Content!;
                    shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "treatments");
                    await Pump(Settling);
                });
                await AssertNoBindingErrors(log, "Zum Kalender", async () =>
                {
                    var shell = (ShellViewModel)main.Content!;
                    shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Calendar);
                    await Pump(Settling);
                });
                log.AssertClean();
                Assert.True(problems.Count == 0, $"{problems.Count} Abweichungen:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
                return team!;
            });
        }, TeamApi());

    [Fact]
    public Task Verwaltung_Team_Abgelehnte_Rolle_steht_am_Feld_und_verschwindet_mit_der_naechsten_Wahl() =>
        Render("hell", "verwaltung-team-rolle", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Marco Berger");
            await ClickCardTab(window, "Zugang und Rolle");
            var role = Named<ComboBox>(window, "RoleField");
            var field = role.GetVisualAncestors().OfType<FormField>().First();
            role.BringIntoView();
            await Pump(Settling);

            await OpenAsync(window, role);
            window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
            window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);
            Assert.Equal("Inhaber", (role.SelectedItem as RoleChoice)?.Label);

            PressSave(window);
            await Pump(Settling);

            Assert.Equal(TeamSample.RejectRole, field.Error);
            Assert.True(Shows(window, TeamSample.RejectRole));
            Assert.Equal(TeamSample.RejectRole, team.Error);

            await OpenAsync(window, role);
            window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await Pump(Settling);
            Assert.Null(field.Error);
            return team;
        }, TeamApi().On("PUT /api/staff/u-marco", new { title = "Eingabe ungültig", errors = new Dictionary<string, string[]> { ["Role"] = [TeamSample.RejectRole] } },
            System.Net.HttpStatusCode.BadRequest));

    [Fact]
    public Task Verwaltung_Team_Angefangene_Einladung_fragt_beim_Klick_auf_eine_andere_Zeile() =>
        Render("hell", "verwaltung-team-formular", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickNew(window, "NewAccessButton");
            await TypeInto(window, "InviteEmailField", "nina@spa.test");

            await ClickRow(window, "Lena Huber");

            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Änderungen speichern?", dialog.Title);
            Assert.Equal("Person einladen", team.Card?.Title);
            return team;
        }, TeamApi());

    [Fact]
    public Task Verwaltung_Team_Standortfeld_zeigt_nach_dem_Neuladen_weiter_Alle() =>
        Render("hell", "verwaltung-team-standort-neu-geladen", async (window, main) =>
        {
            // Given das Team mit zwei Standorten, im Feld „Standort“ steht „Alle“
            var team = await OpenTeam(window, main);
            var filter = Named<ComboBox>(window, "LocationFilter");
            Assert.Equal("Alle Standorte", (filter.SelectedItem as CardTab)?.Label);
            // When die Liste neu geladen wird (wie nach dem Speichern einer neuen Person, Handtest T-208)
            await team.EnsureLoadedAsync();
            await Pump(Settling);
            // Then steht weiter „Alle“ im Feld.
            Assert.Equal("Alle Standorte", (filter.SelectedItem as CardTab)?.Label);
            return team;
        }, TeamApi().On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna, SpaSample.Salzburg }));

    [Fact]
    public Task Verwaltung_Team_Aenderung_und_Suche_fragt_beim_Klick_auf_eine_andere_Zeile() =>
        Render("hell", "verwaltung-team-suche", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");
            await TypeInto(window, "PersonNameField", "Lena Maria Huber");
            await TypeInto(window, "TeamSearch", "marco");
            await Pump(Settling);
            Assert.Null(team.SelectedEntry);

            await ClickRow(window, "Marco Berger");

            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Änderungen speichern?", dialog.Title);
            Assert.Equal("Lena Maria Huber", team.Card?.Details?.Name);
            return team;
        }, TeamApi());
}
