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
    /// <param name="change">Ändert einzelne Personen des Teams, zum Beispiel ihre Farbe im Kalender.</param>
    private static StubApi TeamApi(Func<EmployeeDto, EmployeeDto>? change = null)
    {
        var employees = SpaSample.Resources.Employees.Select(e => e == SpaSample.Lena ? e with { QualificationIds = [HotStoneQualification.Id], WorkingHours = RosterLena.WorkingHours } : e)
            .Select(e => change?.Invoke(e) ?? e).ToList();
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
    public Task Verwaltung_Team_Anmeldelink_fuer_ein_bestehendes_Konto_steht_zum_Kopieren_bereit()
    {
        var api = TeamApi();
        return Render("hell", "verwaltung-team-anmeldelink", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");

            var button = Named<Button>(window, "SignInLinkButton");
            button.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, button);
            await Pump(Settling);

            Assert.Single(api.Calls, c => c.Route == "POST /api/staff/u-lena/sign-in-link");
            Assert.Contains($"einladung={TeamSample.Token}", Named<TextBox>(window, "InviteLinkField").Text, StringComparison.Ordinal);
            Assert.True(Shows(window, "24 Stunden gültig, einmal verwendbar"));
            Assert.Equal("Anmeldelink kopieren", Named<Button>(window, "CopyLinkButton").Content);
            Named<Button>(window, "CopyLinkButton").BringIntoView();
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
            AssertSavedAtBar(window, team.Toast, "Gespeichert");
            Assert.Equal("Lena Maria Huber", team.SelectedEntry?.Title);
            return team;
        }, api);
    }

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Personenkarte_Sprachen_stehen_als_Tags_im_Feld_und_eine_getippte_Sprache_wird_gespeichert(string theme)
    {
        var api = TeamApi();
        return Render(theme, "verwaltung-team-sprachen", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");

            var field = Named<TagPicker>(window, "LanguagesField");
            List<string> Tags() => [.. field.GetVisualDescendants().OfType<Button>().Select(b => AutomationProperties.GetName(b) ?? "")];
            Assert.Equal(["Englisch entfernen", "Italienisch entfernen"], Tags());
            // Das Feld ist so breit wie der Inhalt der Karte (Brief 5.26), nicht so breit wie die Felder darüber.
            Assert.Equal(Named<Control>(window, "DetailsSection").Bounds.Width, field.Bounds.Width, 1);

            field.BringIntoView();
            await Pump(Settling);
            ClickCenter(window, field);
            await Pump(Settling);
            Assert.True(field.IsDropDownOpen);
            SaveShot(window, "verwaltung-team-sprachen-liste", theme);

            window.KeyTextInput("fra");
            await Pump();
            SaveShot(window, "verwaltung-team-sprachen-filter", theme);
            Press(window, PhysicalKey.Enter);
            await Pump();
            Assert.Equal(["Englisch entfernen", "Italienisch entfernen", "Französisch entfernen"], Tags());
            Assert.True(team.HasUnsavedChanges);

            // Esc schließt nur die Liste; die Karte bleibt ungespeichert und fragt nicht nach dem Verwerfen.
            Press(window, PhysicalKey.Escape);
            await Pump();
            Assert.False(field.IsDropDownOpen);
            Assert.True(team.HasUnsavedChanges);

            PressSave(window);
            await Pump(Settling);
            var put = Assert.Single(api.Calls, c => c.Route == $"PUT /api/employees/{SpaSample.Lena.Id}");
            Assert.Equal(["en", "it", "fr"], JsonSerializer.Deserialize<EmployeeInput>(put.Body!, ApiClient.Json)!.Languages);
            Assert.False(team.HasUnsavedChanges);
            return team;
        }, api);
    }

    /// <summary>
    /// „Farbe im Kalender“ (T-488, Brief 5.38) in der echten Maske: Marco hat Pflaume wie im Testmuster; Malee bekommt hier eine eigene, zu helle Farbe.
    /// </summary>
    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Personenkarte_Farbe_im_Kalender_waehlt_erst_mit_Enter_und_speichert_den_Farbcode(string theme)
    {
        var api = TeamApi(e => e == SpaSample.Malee ? e with { Color = "#c28a2c" } : e);
        return Render(theme, "verwaltung-team-farbe", async (window, main) =>
        {
            var team = await OpenTeam(window, main);
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");

            var field = Named<Button>(window, "ColorButton");
            Control? Focused() => window.FocusManager?.GetFocusedElement() as Control;
            string? FocusedColor() => (Focused()?.DataContext as PersonColorOption)?.Name;
            Assert.Equal("Farbe im Kalender, Tanne", AutomationProperties.GetName(field));
            // So breit wie die Auswahlliste daneben (Brief 5.3).
            Assert.Equal(Named<ComboBox>(window, "GenderField").Bounds.Width, field.Bounds.Width, 1);
            // Farbfeld und Tag-Picker zeigen den Pfeil der Auswahlliste daneben: gleiche Form, Größe und Farbe, gleicher Abstand zum rechten Rand.
            static (Avalonia.Size Size, Avalonia.Rect Shape, Avalonia.Media.Color? Color, double Right) Arrow(Control owner)
            {
                var glyph = owner.GetVisualDescendants().OfType<PathIcon>().Single();
                var right = Avalonia.VisualExtensions.TranslatePoint(glyph, new Avalonia.Point(glyph.Bounds.Width, 0), owner)!.Value.X;
                return (glyph.Bounds.Size, glyph.Data!.Bounds, (glyph.Foreground as Avalonia.Media.ISolidColorBrush)?.Color, Math.Round(owner.Bounds.Width - right, 1));
            }

            Assert.Equal(Arrow(Named<ComboBox>(window, "GenderField")), Arrow(field));
            Assert.Equal(Arrow(Named<ComboBox>(window, "GenderField")), Arrow(Named<TagPicker>(window, "LanguagesField")));
            SaveShot(window, "verwaltung-team-farbe-feld", theme);

            // Malee hat eine Farbe außerhalb der Palette: im Feld steht „Eigene Farbe“, in der Aufklappfläche die Warnung am Farbcode.
            await ClickRow(window, "Malee Chaiyasit");
            await ClickCardArea(window, "Profil");
            field = Named<Button>(window, "ColorButton");
            Assert.Equal("Farbe im Kalender, Eigene Farbe", AutomationProperties.GetName(field));
            ClickCenter(window, field);
            await Pump(Settling);
            Assert.True(field.Flyout!.IsOpen);
            var custom = Named<TextBox>(window, "CustomColorField");
            Assert.Equal("#c28a2c", custom.Text);
            // Der Fokus steht im Feld der eigenen Farbe, nach dem Mausklick ohne Fokusring; im Raster ist nichts vorgemerkt, die Vorschau zeigt die eigene Farbe.
            Assert.Same(custom, Focused());
            Assert.DoesNotContain(":focus-visible", custom.Classes);
            Assert.Equal("Vorschau mit der eigenen Farbe", Named<TextBlock>(window, "ColorPreviewLabel").Text);
            var warning = window.GetVisualDescendants().OfType<TextBlock>().Single(
                t => t.IsEffectivelyVisible && t.Text == "Weiße Initialen sind auf dieser Farbe schwer lesbar (3,0\u00a0:\u00a01). Eine dunklere Farbe wählen.");
            // Die Warnung beginnt am linken Rand der Aufklappfläche unter dem Farbquadrat, nicht eingerückt neben ihm.
            var customPanel = Named<Control>(window, "ColorPanel");
            double LeftIn(Control control) => Avalonia.VisualExtensions.TranslatePoint(control, default, customPanel)!.Value.X;
            Assert.Equal(0, LeftIn(warning.FindAncestorOfType<FormField>()!));
            var chip = customPanel.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("colorfield-chip"));
            Assert.Equal(0, LeftIn(chip));
            Assert.True(LeftIn(custom) > chip.Bounds.Width, $"Feld beginnt bei {LeftIn(custom)}, Farbquadrat endet bei {chip.Bounds.Width}");
            SaveShot(window, "verwaltung-team-farbe-eigene", theme);
            field.Flyout.Hide();
            await Pump(Settling);

            // Per Maus geöffnet steht der Fokus auf der gewählten Farbe, ohne Fokusring.
            await ClickRow(window, "Lena Huber");
            await ClickCardArea(window, "Profil");
            field = Named<Button>(window, "ColorButton");
            ClickCenter(window, field);
            await Pump(Settling);
            Assert.True(field.Flyout!.IsOpen);
            Assert.Equal("Tanne", FocusedColor());
            Assert.DoesNotContain(":focus-visible", Focused()!.Classes);
            // Mit der Maus gewählt (hier die schon gewählte Farbe): der Fokus kehrt ohne Fokusring auf das Feld zurück.
            ClickCenter(window, Focused()!);
            await Pump(Settling);
            Assert.False(field.Flyout.IsOpen);
            Assert.Same(field, Focused());
            Assert.DoesNotContain(":focus-visible", field.Classes);
            Assert.False(team.HasUnsavedChanges);

            // Enter öffnet, der Fokus steht mit Fokusring auf der gewählten Farbe; Esc schließt ohne Änderung und gibt den Fokus mit Fokusring dem Feld zurück.
            field.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.True(field.Flyout!.IsOpen);
            Assert.Equal("Tanne", FocusedColor());
            Assert.Contains(":focus-visible", Focused()!.Classes);
            Press(window, PhysicalKey.ArrowRight);
            await Pump();
            Assert.Equal("Moos", FocusedColor());
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(field.Flyout.IsOpen);
            Assert.Same(field, Focused());
            Assert.Contains(":focus-visible", field.Classes);
            Assert.Equal("Farbe im Kalender, Tanne", AutomationProperties.GetName(field));
            Assert.False(team.HasUnsavedChanges);

            // Alt+↓ öffnet auch; die Pfeile bewegen nur den Fokus, am Rand ohne Umlauf: ↓ auf Schiefer, viermal → auf Pflaume, ↓ bleibt stehen.
            Press(window, PhysicalKey.ArrowDown, RawInputModifiers.Alt);
            await Pump(Settling);
            Assert.True(field.Flyout.IsOpen);
            Press(window, PhysicalKey.ArrowDown);
            for (var i = 0; i < 4; i++)
            {
                Press(window, PhysicalKey.ArrowRight);
            }

            Press(window, PhysicalKey.ArrowDown);
            await Pump(Settling);
            Assert.Equal("Pflaume", FocusedColor());
            Assert.Equal("Pflaume · vergeben an Marco Berger", string.Concat(Named<TextBlock>(window, "ColorInfo").Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)));
            Assert.Equal("Vorschau mit Pflaume", Named<TextBlock>(window, "ColorPreviewLabel").Text);
            Assert.False(team.HasUnsavedChanges);
            // Die Aufklappfläche liegt ganz im Fenster.
            var panel = Named<Control>(window, "ColorPanel");
            var corner = Avalonia.VisualExtensions.TranslatePoint(panel, new Avalonia.Point(panel.Bounds.Width, panel.Bounds.Height), window)!.Value;
            Assert.True(corner.X <= window.ClientSize.Width && corner.Y <= window.ClientSize.Height, $"Aufklappfläche endet bei {corner}");
            // Bei 1440 × 900 klappt sie nach oben; zwischen ihrem Rand und dem Feld stehen 4 wie nach unten.
            (double Top, double Bottom) EdgesOf(Control control) => (Avalonia.VisualExtensions.TranslatePoint(control, default, window)!.Value.Y,
                Avalonia.VisualExtensions.TranslatePoint(control, new Avalonia.Point(0, control.Bounds.Height), window)!.Value.Y);
            Assert.Equal(4, EdgesOf(field).Top - EdgesOf(panel.FindAncestorOfType<FlyoutPresenter>()!).Bottom, 0.5);
            // Die gewählte Farbe trägt den Auswahlring ganz: er liegt am Rand der Zelle um das kleinere Farbfeld, nicht beschnitten.
            var ring = Named<ItemsControl>(window, "ColorGrid").GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("swatch-ring") && b.IsEffectivelyVisible);
            var cell = ring.FindAncestorOfType<Button>()!;
            var face = cell.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("swatch-face"));
            Assert.Equal(cell.Bounds.Size, ring.Bounds.Size);
            Assert.True(face.Bounds.Width < ring.Bounds.Width && face.Bounds.Height < ring.Bounds.Height, $"Farbfeld {face.Bounds.Size}, Ring {ring.Bounds.Size}");
            Assert.Equal("Tanne", (ring.DataContext as PersonColorOption)?.Name);
            // Das Feld „Eigene Farbe“ hat den Fokus nicht: sein Fokus-Unterstrich ist eingezogen, auch wenn das Farbfeld darüber offen und unterstrichen ist.
            await PumpRealTime();
            var underline = Named<TextBox>(window, "CustomColorField").GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains(FieldChrome.UnderlineClass));
            Assert.Equal(0, underline.RenderTransform!.Value.M11);
            SaveShot(window, "verwaltung-team-farbe-palette", theme);

            // Tab geht vom Raster zum Feld „Eigene Farbe“, Umschalt+Tab zurück auf die Farbe.
            Press(window, PhysicalKey.Tab);
            await Pump();
            Assert.Same(Named<TextBox>(window, "CustomColorField"), Focused());
            Press(window, PhysicalKey.Tab, RawInputModifiers.Shift);
            await Pump();
            Assert.Equal("Pflaume", FocusedColor());

            // Enter wählt und schließt; erst jetzt ist die Karte ungespeichert, und Strg+S sendet den Farbcode.
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.False(field.Flyout.IsOpen);
            Assert.Same(field, Focused());
            Assert.Contains(":focus-visible", field.Classes);
            Assert.Equal("Farbe im Kalender, Pflaume", AutomationProperties.GetName(field));
            Assert.True(team.HasUnsavedChanges);
            PressSave(window);
            await Pump(Settling);
            var put = Assert.Single(api.Calls, c => c.Route == $"PUT /api/employees/{SpaSample.Lena.Id}");
            Assert.Equal("#663083", JsonSerializer.Deserialize<EmployeeInput>(put.Body!, ApiClient.Json)!.Color);
            Assert.False(team.HasUnsavedChanges);

            // Im Vollbild 1920 × 1080 öffnet die Aufklappfläche nach unten, mit 4 Abstand zum Feld, und liegt ganz im Fenster.
            await SetSize(window, 1920, 1080);
            field = Named<Button>(window, "ColorButton");
            field.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            panel = Named<Control>(window, "ColorPanel");
            var flyout = EdgesOf(panel.FindAncestorOfType<FlyoutPresenter>()!);
            Assert.Equal(4, flyout.Top - EdgesOf(field).Bottom, 0.5);
            Assert.True(flyout.Bottom <= window.ClientSize.Height, $"Aufklappfläche {flyout.Top} bis {flyout.Bottom}");
            SaveShot(window, "verwaltung-team-farbe-palette-1920", theme);

            // Ein Farbcode der Palette mit Enter wählt deren Farbe und leert das Feld; das nächste Esc schließt, statt den Text zurückzuholen.
            Press(window, PhysicalKey.Tab);
            window.KeyTextInput("#663083");
            Press(window, PhysicalKey.Enter);
            await Pump();
            Assert.Equal("", Named<TextBox>(window, "CustomColorField").Text ?? "");
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(field.Flyout!.IsOpen);

            // Ein gültiger Farbcode gilt auch, wenn die Aufklappfläche ohne Enter verlassen wird.
            ClickCenter(window, field);
            await Pump(Settling);
            Press(window, PhysicalKey.Tab);
            window.KeyTextInput("#2f6f5e");
            field.Flyout.Hide();
            await Pump(Settling);
            Assert.Equal("Farbe im Kalender, Tanne", AutomationProperties.GetName(field));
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
