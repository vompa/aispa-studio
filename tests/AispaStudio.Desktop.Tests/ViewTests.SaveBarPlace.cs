using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>
/// design.md Abschnitt 6 Punkt 5 und masken.md R5 (Auftraggeber, 22.12.2026, T-423): „Speichern / Verwerfen“ steht in den Verwaltungsmasken direkt unter dem Formular in dessen Spalte;
/// reicht die Höhe nicht, bleibt die Leiste am unteren Rand im Bild und das Formular rollt.
/// </summary>
public sealed partial class ViewTests
{
    [Fact]
    public Task Verwerfen_trifft_auch_wenn_beim_Druecken_eine_Fehlerzeile_erscheint() => Render("hell", "probe-speichern-leiste-klick", async (window, main) =>
    {
        // Given eine kurze Maske mit einer ungültigen Zahl, deren Fehler erst beim Verlassen des Felds erscheint
        var model = await OpenSettingsArea<PosSettingsViewModel>(window, main, "Kassa");
        await SetWindowSize(window, 1920, 1080);
        var field = Named<NumberField>(window, "LimitField");
        var original = field.Text;
        ClickCenter(window, field);
        field.SelectAll();
        window.KeyTextInput("150");
        await Pump(Settling);
        var discard = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DiscardButton" && b.IsEffectivelyVisible);
        var before = TopOf(window, discard);
        var at = new Point(LeftOf(window, discard) + 30, before + 8);

        // When die Maustaste gedrückt und erst nach dem Neuzeichnen losgelassen wird
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        await Pump(Settling);
        Assert.Equal(before, TopOf(window, discard), 1.0);
        window.MouseUp(at, MouseButton.Left);
        await Pump(Settling);

        // Then ist verworfen
        Assert.Equal(original, field.Text);
        Assert.False(model.HasUnsavedChanges);
        return main;
    }, SettingsApi());

    /// <summary>Höchster Abstand zwischen Formular und Leiste: 16 unter dem Formular, Linie 1 und 12 darüber, dazu Rundung.</summary>
    private const double SaveBarGap = 32;

    private static StubApi SaveBarApi(string mask) => mask switch
    {
        "Firmendaten" => CompanyApi(),
        "Standorte" => LocationsApi(),
        "Kalender-Abos" => AdminSubscriptionsApi(),
        "Handbuch" => HandbookApi(),
        "Kassa" or "Zahlungen" or "Erinnerungen" => SettingsApi(),
        "Kosten" or "Buchhaltung" or "Betriebsinfo" => ReportsApi(),
        "Postfach" => IntakeApi(),
        "Aktionen" => PromotionsApi(),
        "Lohn" => PayrollApi(),
        "Personenkarte" => TeamApi(),
        "Zuständigkeiten" => DutiesApi(),
        _ => throw new ArgumentOutOfRangeException(nameof(mask), mask, null),
    };

    private static async Task OpenSaveBarMask(Window window, MainViewModel main, string mask)
    {
        switch (mask)
        {
            case "Firmendaten":
                await OpenAdminPage(window, main);
                break;
            case "Standorte":
                await OpenLocations(window, main);
                break;
            case "Kalender-Abos":
                await OpenAdminSubscriptions(window, main);
                break;
            case "Handbuch":
                var handbook = (await OpenHandbook(window, main)).AdminPage.Handbook!;
                handbook.SelectedRow = handbook.Entries[0];
                break;
            case "Kassa":
                await OpenSettingsArea<PosSettingsViewModel>(window, main, mask);
                break;
            case "Zahlungen":
                await OpenSettingsArea<PaymentsViewModel>(window, main, mask);
                break;
            case "Erinnerungen":
                await OpenSettingsArea<RemindersViewModel>(window, main, mask);
                break;
            case "Kosten" or "Buchhaltung":
                await OpenArea(window, main, mask);
                break;
            case "Betriebsinfo":
                var info = (await OpenReports(window, main, ReportsViewModel.BusinessInfoTab)).Reports.BusinessInfo!;
                info.SelectedRow = info.Rows[0];
                break;
            case "Postfach":
                // Das Postfach wird seit T-445 in der Seitenleiste bearbeitet; die Leiste steht dort im Fuß.
                await EditFirstMailbox(await OpenIntake(window, main));
                break;
            case "Aktionen":
                var promotions = (await OpenPromotions(window, main)).Promotions;
                promotions.SelectedRow = promotions.Rows[0];
                break;
            case "Lohn":
                await OpenTeam(window, main);
                await ClickSection(window, "Lohn");
                break;
            case "Personenkarte":
                await OpenTeam(window, main);
                await ClickRow(window, "Lena Huber");
                await ClickCardArea(window, "Profil");
                break;
            case "Zuständigkeiten":
                await OpenTeam(window, main);
                await ClickSection(window, "Rechte und Zuständigkeiten");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mask), mask, null);
        }

        await Pump(Settling);
    }

    /// <summary>
    /// Die sichtbare Speichern-Leiste der Maske und das rollende Formular, zu dem sie gehört (der Bildlauf neben ihrem Fuß). Im Team liegt der Bildlauf tiefer, in der Karte der Person
    /// bzw. im Abschnitt; dort nennt der Fall ihn beim Namen.
    /// </summary>
    private static (SaveBar Bar, ScrollViewer Scroll, Control Form) SaveBarAndForm(Window window, string mask)
    {
        var bar = Assert.Single(window.GetVisualDescendants().OfType<SaveBar>(), bar => bar.IsEffectivelyVisible);
        if (mask is "Personenkarte" or "Zuständigkeiten")
        {
            var named = VisibleNamed<ScrollViewer>(window, mask == "Personenkarte" ? "CardScroll" : "RightsScroll");
            return (bar, named, Assert.IsAssignableFrom<Control>(named.Content));
        }

        for (Visual? node = bar; node is not null; node = node.GetVisualParent())
        {
            if (node.GetVisualParent() is Panel parent && parent.Children.OfType<ScrollViewer>().FirstOrDefault(scroll => scroll.IsVisible) is { } scroll)
            {
                return (bar, scroll, Assert.IsAssignableFrom<Control>(scroll.Content));
            }
        }

        throw new InvalidOperationException("Neben der Speichern-Leiste steht kein rollendes Formular.");
    }

    /// <summary>Unterkante des Formulars nach seinem Inhalt; die Fläche selbst füllt im Bildlauf immer die ganze Höhe.</summary>
    private static double FormEnd(Window window, Control form) => TopOf(window, form) + form.DesiredSize.Height - form.Margin.Top - form.Margin.Bottom;

    [Theory]
    [InlineData("Firmendaten")]
    [InlineData("Standorte")]
    [InlineData("Kalender-Abos")]
    [InlineData("Handbuch")]
    [InlineData("Kassa")]
    [InlineData("Zahlungen")]
    [InlineData("Kosten")]
    [InlineData("Buchhaltung")]
    [InlineData("Erinnerungen")]
    [InlineData("Postfach")]
    [InlineData("Lohn")]
    [InlineData("Aktionen")]
    [InlineData("Betriebsinfo")]
    [InlineData("Personenkarte")]
    [InlineData("Zuständigkeiten")]
    public async Task Speichern_Leiste_steht_direkt_unter_dem_Formular_und_bleibt_im_niedrigen_Fenster_im_Bild(string mask)
    {
        var shot = $"speichern-leiste-{mask.ToLowerInvariant()}";
        try
        {
            await Render("hell", $"{shot}-sehr-gross", async (window, main) =>
            {
                await OpenSaveBarMask(window, main, mask);

                // Hohes Fenster: jedes Formular ist kürzer als der Platz, die Leiste folgt direkt darauf.
                await SetWindowSize(window, 1920, 5000);
                var (bar, scroll, form) = SaveBarAndForm(window, mask);
                Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 1, $"{mask}: Das Formular passt nicht in das hohe Fenster, der Test prüft den Abstand nicht (Inhalt {scroll.Extent.Height:0}, Platz {scroll.Viewport.Height:0})");
                if (mask == "Postfach")
                {
                    // Seitenleiste (masken.md R5): Die Leiste steht fest im Fuß unter dem rollenden Inhalt, nicht darin.
                    Assert.False(scroll.IsVisualAncestorOf(bar), $"{mask}: Die Speichern-Leiste liegt im rollenden Inhalt der Seitenleiste");
                    Assert.True(BottomOf(window, scroll) <= TopOf(window, bar) + 1, $"{mask}: Die Speichern-Leiste steht nicht unter dem Formular der Seitenleiste");
                }
                else
                {
                    var gap = TopOf(window, bar) - FormEnd(window, form);
                    Assert.True(gap is >= 0 and <= SaveBarGap, $"{mask}: Zwischen Formular und Speichern-Leiste liegen {gap:0} px");
                }
                Assert.True(Math.Abs(LeftOf(window, bar) - LeftOf(window, form)) <= 1, $"{mask}: Die Leiste beginnt nicht an der linken Kante des Formulars");

                // Mindestfenster: Die Leiste bleibt im Bild, das Formular rollt.
                await SetWindowSize(window, 1100, 680);
                (bar, scroll, form) = SaveBarAndForm(window, mask);
                Assert.True(BottomOf(window, bar) <= window.Bounds.Height, $"{mask}: Im Mindestfenster liegt die Speichern-Leiste außerhalb des Bildes");
                Assert.True(BottomOf(window, scroll) <= TopOf(window, bar) + 1, $"{mask}: Das Formular liegt im Mindestfenster über der Speichern-Leiste");
                SaveShot(window, $"{shot}-klein", "hell");

                // „Sehr groß“ im Mindestfenster: Die Leiste bleibt im Bild.
                ChooseTextSize(main, TextSize.ExtraLarge);
                await Pump(Settling);
                await Pump(Settling);
                (bar, _, _) = SaveBarAndForm(window, mask);
                Assert.True(BottomOf(window, bar) <= window.Bounds.Height, $"{mask}: Mit „Sehr groß“ liegt die Speichern-Leiste im Mindestfenster außerhalb des Bildes");
                return main;
            }, SaveBarApi(mask));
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
