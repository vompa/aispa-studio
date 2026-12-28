using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>R05 Slice 95 (Ä205): native Maske „Standorte &amp; Räume“ im Fenster: Eingabe per Maus und Tastatur, Strg+S, Rückfrage beim Verlassen, Sprungziele.</summary>
public sealed partial class ViewTests
{
    private static readonly RoomInput NewRoomInput = new("Ruheraum Nord", 5, 4, false, null);

    /// <summary>Speichern gibt zurück, was ankam, wie die API.</summary>
    private static StubApi LocationsApi(StubApi? api = null) => (api ?? Api())
        .On($"GET /api/locations/{SpaSample.LocationId}/online-rules", new LocationOnlineRules(true, 120, 60, 24, 15, "Bitte kommen Sie 10 Minuten früher.", false, 20, 48, true, 0, "Absage bis 24 Stunden vorher ist kostenlos."))
        .On($"GET /api/rooms/{SpaSample.Lavender.Id}/start-checklist", new List<RoomStartItemDto> { new(Guid.NewGuid(), "Fenster öffnen"), new(Guid.NewGuid(), "Duftöl auffüllen") })
        .OnJson($"PUT /api/locations/{SpaSample.LocationId}", body =>
        {
            var input = JsonSerializer.Deserialize<LocationInput>(body!, ApiClient.Json)!;
            return new LocationDto(SpaSample.LocationId, input.Name, input.TimeZone, input.Currency, input.OpeningHours, input.Region, input.Contact, input.Company);
        })
        .OnJson($"POST /api/locations/{SpaSample.LocationId}/rooms", body =>
        {
            var input = JsonSerializer.Deserialize<RoomInput>(body!, ApiClient.Json)!;
            return new RoomDto(Guid.NewGuid(), SpaSample.LocationId, input.Name, input.CleaningMinutes, input.Places ?? 1, input.IsArea ?? false, input.AdmissionArticleId);
        });

    private static async Task<ShellViewModel> OpenLocations(Window window, MainViewModel main)
    {
        var shell = await OpenAdminPage(window, main);
        shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "locations");
        await Pump(Settling);
        await Pump(Settling);
        Assert.Same(shell.AdminPage.Locations, shell.AdminPage.Content);
        Assert.True(shell.AdminPage.Locations!.IsLoaded);
        return shell;
    }

    private static TimeField TimeFieldNamed(Window window, string name) =>
        window.GetVisualDescendants().OfType<TimeField>().First(f => AutomationProperties.GetName(f) == name);

    private static async Task TypeIntoTime(Window window, string name, string text)
    {
        var box = TimeFieldNamed(window, name);
        box.BringIntoView();
        await Pump(Settling);
        ClickCenter(window, box);
        await Pump();
        box.SelectAll();
        window.KeyTextInput(text);
        await Pump();
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Verwaltung_Standorte(string theme) => Render(theme, "verwaltung-standorte", async (window, main) =>
    {
        var shell = await OpenLocations(window, main);
        Assert.Equal("Wien Innere Stadt", Named<TextBox>(window, "NameField").Text);
        Assert.Equal(["Wien Innere Stadt", "Salzburg"], shell.AdminPage.Locations!.Choices.Select(c => c.Title));
        Assert.Contains(window.GetVisualDescendants().OfType<TextBox>(), t => t.Name == "RoomNameField" && t.Text == "Raum Lavendel");
        return shell.AdminPage;
    }, LocationsApi());

    [Fact]
    public Task Online_Regeln_zeigen_die_Warnung_ohne_Mailversand() => Render("hell", "verwaltung-standorte-ohne-mailversand", async (window, main) =>
    {
        var shell = await OpenLocations(window, main);
        var rules = window.GetVisualDescendants().OfType<OnlineRulesSection>().Single();
        rules.BringIntoView();
        await Pump(Settling);
        var warning = Assert.Single(rules.GetVisualDescendants().OfType<InfoBar>(), b => b.IsEffectivelyVisible);
        Assert.Equal((InfoBarSeverity.Warning, UiText.T("online.rules.mailWarning.title")), (warning.Severity, warning.Title));
        return shell.AdminPage;
    }, LocationsApi().On("GET /api/online/mail-status", new OnlineMailStatus(false))
        .On("GET /api/tenant", new TenantDto(Guid.NewGuid(), "Test-Spa", "AT", CompanyProfile.Empty with { PrivacyUrl = "https://spa.example/datenschutz" })));

    [Fact]
    public Task Samstag_umstellen_und_Strg_S_speichert_den_Standort()
    {
        var api = LocationsApi();
        return Render("hell", "verwaltung-standorte-samstag", async (window, main) =>
        {
            var shell = await OpenLocations(window, main);
            var locations = shell.AdminPage.Locations!;
            var saturday = locations.Days.Single(d => d.Day == DayOfWeek.Saturday);
            Assert.False(saturday.IsOpen);

            var open = window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Name == "DayOpen" && c.DataContext == saturday);
            open.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, open);
            await Pump();
            Assert.True(saturday.IsOpen);
            await TypeIntoTime(window, "Samstag öffnet", "9");
            await TypeIntoTime(window, "Samstag schließt", "14");
            PressSave(window);
            await Pump(Settling);

            var put = Assert.Single(api.Calls, c => c.Route == $"PUT /api/locations/{SpaSample.LocationId}");
            Assert.Equal(
                [new OpeningHours(DayOfWeek.Monday, new(9, 0), new(20, 0)), new OpeningHours(DayOfWeek.Saturday, new(9, 0), new(14, 0))],
                JsonSerializer.Deserialize<LocationInput>(put.Body!, ApiClient.Json)!.OpeningHours);
            Assert.False(locations.HasUnsavedChanges);
            AssertSavedAtBar(window, locations.Toast, "Gespeichert");
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Ungespeicherter_Standort_fragt_beim_Wechsel_zum_anderen_Standort_Abbrechen_haelt_die_Eingabe_und_beim_Wechsel_zum_Kalender_Verwerfen_stellt_den_Stand_her()
    {
        var api = LocationsApi();
        return Render("hell", "verwaltung-standorte-rueckfrage", async (window, main) =>
        {
            var shell = await OpenLocations(window, main);
            var locations = shell.AdminPage.Locations!;
            await TypeInto(window, "NameField", "Wien Mitte");

            // Wechsel zum anderen Standort fragt, Abbrechen (Esc) hält die Eingabe.
            var list = Named<ListBox>(window, "LocationList");
            var salzburg = list.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.DataContext is LocationChoice { Title: "Salzburg" });
            ClickCenter(window, salzburg);
            await Pump(Settling);
            var dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Änderungen speichern?", dialog.Title);

            Press(window, PhysicalKey.Escape, RawInputModifiers.None);
            await Pump(Settling);
            Assert.Equal("Wien Innere Stadt", locations.SelectedChoice?.Title);
            Assert.Equal("Wien Mitte", locations.Name);
            Assert.Equal("Wien Mitte", Named<TextBox>(window, "NameField").Text);

            // Wechsel zum Kalender fragt ebenfalls.
            ClickCenter(window, NavRow(window, "Kalender"));
            await Pump(Settling);
            dialog = Assert.IsType<ConfirmDialogViewModel>(main.DialogHost.Current);
            Assert.Equal("Änderungen speichern?", dialog.Title);
            Assert.Contains("Standorte & Räume", dialog.Message, StringComparison.Ordinal);
            Assert.Same(shell.AdminPage, shell.SelectedPage?.Page);

            // Verwerfen: wechselt zum Kalender, der Standort steht wieder auf dem gespeicherten Stand.
            ClickCenter(window, DialogButton(window, "AlternativeButton"));
            await Pump(Settling);
            Assert.Same(shell.Calendar, shell.SelectedPage?.Page);
            Assert.Equal("Wien Innere Stadt", locations.Name);
            Assert.Equal(0, CallsTo(api, $"PUT /api/locations/{SpaSample.LocationId}"));
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Standort_anlegen_klicken_Namen_eintippen_und_speichern_sendet_den_neuen_Standort()
    {
        var api = LocationsApi().OnJson("POST /api/locations", body =>
        {
            var input = JsonSerializer.Deserialize<LocationInput>(body!, ApiClient.Json)!;
            return new LocationDto(Guid.NewGuid(), input.Name, input.TimeZone, input.Currency, input.OpeningHours, input.Region, input.Contact, input.Company);
        });
        return Render("hell", "verwaltung-standorte-neu", async (window, main) =>
        {
            var shell = await OpenLocations(window, main);
            var locations = shell.AdminPage.Locations!;

            ClickCenter(window, Named<Button>(window, "NewLocationButton"));
            await Pump(Settling);
            await TypeInto(window, "NameField", "Linz");
            PressSave(window);
            await Pump(Settling);

            var post = Assert.Single(api.Calls, c => c.Route == "POST /api/locations");
            Assert.Equal("Linz", JsonSerializer.Deserialize<LocationInput>(post.Body!, ApiClient.Json)!.Name);
            Assert.Equal("Linz", locations.SelectedChoice?.Title);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Neuen_Raum_eintippen_und_Hinzufuegen_klicken_sendet_den_Raum_und_zeigt_ihn_in_der_Liste()
    {
        var api = LocationsApi();
        return Render("hell", "verwaltung-standorte-raum", async (window, main) =>
        {
            var shell = await OpenLocations(window, main);
            var locations = shell.AdminPage.Locations!;
            var newRow = Named<ContentControl>(window, "NewRoomRow");
            var name = newRow.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "RoomNameField");
            name.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, name);
            await Pump();
            window.KeyTextInput("Ruheraum Nord");
            await Pump();
            var add = newRow.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Hinzufügen");
            Assert.True(add.IsEffectivelyVisible);
            ClickCenter(window, add);
            await Pump(Settling);

            var post = Assert.Single(api.Calls, c => c.Route == $"POST /api/locations/{SpaSample.LocationId}/rooms");
            Assert.Equal(NewRoomInput with { Places = 1, CleaningMinutes = 10 }, JsonSerializer.Deserialize<RoomInput>(post.Body!, ApiClient.Json));
            Assert.Contains(locations.Rooms, r => r.Name == "Ruheraum Nord");
            Assert.Equal("", locations.NewRoom!.Name);
            return shell.AdminPage;
        }, api);
    }

    [Fact]
    public Task Kalender_Raum_bearbeiten_oeffnet_Standorte_mit_dem_Fokus_in_der_Zeile_des_Raums() =>
        Render("hell", "verwaltung-standorte-raum-fokus", async (window, main) =>
        {
            await SignedInCalendar(main);
            var shell = (ShellViewModel)main.Content!;

            shell.ShowAdmin("masterData", "locations", SpaSample.Cedar.Id);
            await Pump(Settling);
            await Pump(Settling);

            Assert.Equal("Standorte & Räume", shell.AdminPage.SelectedArea?.Title);
            var focused = Assert.IsType<TextBox>(Focused(window));
            Assert.Equal("RoomNameField", focused.Name);
            Assert.Equal("Raum Zeder", focused.Text);
            return shell.AdminPage;
        }, LocationsApi());

    [Fact]
    public Task Rezeptionistin_sieht_keine_Standorte_und_Raeume() => Render("hell", "verwaltung-rezeption-standorte", async (window, main) =>
    {
        var shell = await OpenAdminPage(window, main);
        Assert.Null(shell.AdminPage.Locations);
        Assert.DoesNotContain(shell.AdminPage.Areas, a => a.Title == "Standorte & Räume");
        Assert.False(window.GetVisualDescendants().OfType<LocationsView>().Any());
        return shell.AdminPage;
    }, ReceptionApi());

    [Fact]
    public Task Standorte_und_Raeume_melden_keine_Bindungsfehler_und_jedes_bedienbare_Element_hat_einen_lesbaren_Namen() => Render("hell", "bindungen-standorte", async (window, main) =>
    {
        var problems = new SortedSet<string>(StringComparer.Ordinal);
        await WithBindingLog(async log =>
        {
            var shell = await OpenAdminPage(window, main);
            await AssertNoBindingErrors(log, "Standorte", () =>
            {
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "locations");
                return Task.CompletedTask;
            });
            var locations = shell.AdminPage.Locations!;
            await Pump(Settling);
            ScanNames(window, "Standort", problems, onlyEnabled: true);
            await AssertNoBindingErrors(log, "Anderer Standort", () => { locations.SelectedChoice = locations.Choices.Single(c => c.Title == "Salzburg"); return Task.CompletedTask; });
            await AssertNoBindingErrors(log, UiText.T("locations.view.newLocationButton.content"), () => { locations.SelectedChoice = locations.CreateChoice; return Task.CompletedTask; });
            await Pump(Settling);
            ScanNames(window, UiText.T("locations.view.newLocationButton.content"), problems, onlyEnabled: true);
            await AssertNoBindingErrors(log, "Zurück zum ersten Standort", () => { locations.SelectedChoice = locations.Choices[0]; return Task.CompletedTask; });
            await AssertNoBindingErrors(log, "Neuer Raum eingegeben", () => { locations.NewRoom!.Name = "Ruheraum Nord"; return Task.CompletedTask; });
            locations.Rooms[0].Name = "Raum Lavendel 2";
            await Pump(Settling);
            ScanNames(window, "Zeilen geändert", problems, onlyEnabled: true);
            await AssertNoBindingErrors(log, "Anderer Bereich", () =>
            {
                locations.NewRoom!.Name = "";
                shell.AdminPage.SelectedArea = shell.AdminPage.Areas.Single(a => a.Key == "treatments");
                return Task.CompletedTask;
            });
            log.AssertClean();
            Assert.True(problems.Count == 0, $"{problems.Count} Elemente:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
            return shell.AdminPage;
        });
        return true;
    }, LocationsApi());
}
