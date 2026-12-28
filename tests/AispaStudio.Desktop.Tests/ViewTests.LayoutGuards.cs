using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.VisualTree;
using static AispaStudio.Desktop.Tests.ReportSample;

namespace AispaStudio.Desktop.Tests;

/// <summary>Wächter für das finale Design der Masken (M14): der Größenschalter für Referenzbilder und die Prüfungen aller Verwaltungsmasken bei 1920 × 1009 als Inhaberin.</summary>
public sealed partial class ViewTests
{
    private const double MaskWindowWidth = 1920;
    private const double MaskWindowHeight = 1009;
    private const double BandMaxWidth = 1200;
    private const double InputMaxWidth = 720;

    // Layoutrundung: Rahmen und Abstände ergeben bei der Breite 720 gelegentlich 721.
    private const double Tolerance = 1.5;

    // Bekannte Abweichungen, jede mit Maske, Element und Grund. Ein neuer Verstoß, der hier nicht steht, macht die Wächter rot. Seit T-331b ist die Liste leer.
    private static readonly (string Area, string Element, string Reason)[] KnownFindings =
    [
    ];

    private sealed record MaskReading(string Area, IReadOnlyList<string> Wide, IReadOnlyList<string> OutsideWindow, IReadOnlyList<string> CrowdedGroups, IReadOnlyList<string> UnderFab);

    private static readonly Lazy<Task<IReadOnlyList<MaskReading>>> MaskReadings = new(ReadAllMasks);

    [Fact]
    public Task Bildgroesse_stellt_ein_ganzes_Fenster_auf_die_gesetzte_Groesse_und_laesst_kleine_Fenster_stehen() => Session.Dispatch(() =>
    {
        var whole = new Window { Width = 1440, Height = 900 };
        var small = new Window { Width = 600, Height = 400 };
        whole.Show();
        small.Show();

        FitWindowForImage(whole, (1920, 1009));
        FitWindowForImage(small, (1920, 1009));

        Assert.Equal(new PixelSize(1920, 1009), whole.CaptureRenderedFrame()!.PixelSize);
        Assert.Equal(new PixelSize(600, 400), small.CaptureRenderedFrame()!.PixelSize);
        whole.Close();
        small.Close();
        return Task.FromResult(true);
    }, CancellationToken.None);

    [Fact]
    public async Task Given_alle_Verwaltungsmasken_When_bei_1920_x_1009_gezeigt_Then_keine_Karte_kein_Band_ueber_1200_und_kein_Feld_ueber_720()
    {
        var readings = await MaskReadings.Value;

        Assert.True(readings.Count >= 18, $"Nur {readings.Count} Verwaltungsmasken gelesen");
        AssertNoUnlisted(readings.SelectMany(r => r.Wide), KnownFindings);
    }

    [Fact]
    public async Task Given_alle_Verwaltungsmasken_When_bei_1920_x_1009_gezeigt_Then_liegt_der_Hauptknopf_ganz_im_Fenster_und_je_Karte_nur_einer()
    {
        var readings = await MaskReadings.Value;

        AssertNoUnlisted(readings.SelectMany(r => r.OutsideWindow.Concat(r.CrowdedGroups)), KnownFindings);
    }

    [Fact]
    public async Task Given_alle_Verwaltungsmasken_When_bei_1920_x_1009_gezeigt_Then_schneidet_nichts_die_Flaeche_des_KI_Knopfs()
    {
        var readings = await MaskReadings.Value;

        AssertNoUnlisted(readings.SelectMany(r => r.UnderFab), KnownFindings);
    }

    private static void AssertNoUnlisted(IEnumerable<string> findings, (string Area, string Element, string Reason)[] listed)
    {
        var unlisted = findings.Where(f => !listed.Any(l => f.StartsWith($"{l.Area}: ", StringComparison.Ordinal) && f.Contains(l.Element, StringComparison.Ordinal))).ToList();
        Assert.True(unlisted.Count == 0, string.Join(Environment.NewLine, unlisted));
    }

    /// <summary>Beispieldaten für alle Verwaltungsmasken: Team, Behandlungen, Lager, Berichte, Kosten und Buchhaltung.</summary>
    private static StubApi AllMasksApi() => StockSample.Api(AddReports(AddCosts(AddBusinessInfo(TeamApi()), "2026-10"))
        .On("GET /api/system/modules", new SystemModules(false, true, true, true, true, true, true, true))
        .On("GET /api/pos/revenue-accounts", new List<RevenueAccountDto>()), period: "from=2026-09-19&until=2026-10-19", locationList: false);

    private static Task<IReadOnlyList<MaskReading>> ReadAllMasks() => Session.Dispatch<IReadOnlyList<MaskReading>>(async () =>
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        var main = new MainViewModel(AllMasksApi().Client(), time: new SampleTime());
        var window = new MainWindow { DataContext = main, Width = MaskWindowWidth, Height = MaskWindowHeight };
        window.Show();
        var shell = await OpenAdminPage(window, main);
        var readings = new List<MaskReading>();
        foreach (var area in shell.AdminPage.Areas.ToList())
        {
            shell.AdminPage.SelectedArea = area;
            await Pump(Settling);
            await Pump(Settling);
            readings.Add(ReadMask(area.Key, window));
        }

        window.Close();
        return readings;
    }, CancellationToken.None);

    private static MaskReading ReadMask(string area, Window window)
    {
        var visible = window.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.Bounds.Height > 0).ToList();
        var wide = new List<string>();
        foreach (var control in visible)
        {
            var width = control.Bounds.Width;
            if (control is Border { } border && border.Classes.Contains("card") && width > BandMaxWidth + Tolerance)
            {
                wide.Add($"{area}: Karte {MaskElement(control)} ist {width:0} breit");
            }
            else if (control is InfoBar or HintStrip && width > BandMaxWidth + Tolerance)
            {
                wide.Add($"{area}: Band {MaskElement(control)} ist {width:0} breit");
            }
            else if (IsInput(control) && !control.GetVisualAncestors().OfType<Control>().Any(IsInput) && width > InputMaxWidth + Tolerance)
            {
                wide.Add($"{area}: Feld {MaskElement(control)} ist {width:0} breit");
            }
        }

        var primaries = visible.OfType<Button>().Where(b => b.Classes.Contains("primary")).ToList();
        var outside = primaries.Where(b => !FitsInWindow(window, b)).Select(b => $"{area}: Hauptknopf {MaskElement(b)} liegt nicht ganz im Fenster").ToList();
        var crowded = primaries.GroupBy(GroupOf).Where(g => g.Count() > 1).Select(g => $"{area}: {g.Count()} Hauptknöpfe in {MaskElement(g.Key)}").ToList();
        return new MaskReading(area, wide, outside, crowded, UnderFab(area, window, visible));
    }

    private static bool IsInput(Control control) => control is TextBox or ComboBox or AutoCompleteBox or DateField or TimeField or NumberField or MoneyField;

    private static bool FitsInWindow(Window window, Control control)
    {
        var (left, top, right, bottom) = (LeftOf(window, control), TopOf(window, control), RightOf(window, control), BottomOf(window, control));
        var clipped = control.GetVisualAncestors().OfType<ScrollViewer>()
            .Any(s => left < LeftOf(window, s) - 0.5 || right > LeftOf(window, s) + s.Viewport.Width + 0.5 || top < TopOf(window, s) - 0.5 || bottom > TopOf(window, s) + s.Viewport.Height + 0.5);
        return !clipped && left >= -0.5 && top >= -0.5 && right <= window.Bounds.Width + 0.5 && bottom <= window.Bounds.Height + 0.5;
    }

    private static Control GroupOf(Control button) =>
        button.GetVisualAncestors().OfType<Control>().FirstOrDefault(c => c is SidePanel || (c is Border b && b.Classes.Contains("card"))) ?? TopLevel.GetTopLevel(button) ?? button;

    private static List<string> UnderFab(string area, Window window, List<Control> visible)
    {
        var fab = window.GetVisualDescendants().OfType<Button>().First(b => b.Name == "CompanionFab");
        var zone = new Rect(LeftOf(window, fab), TopOf(window, fab), fab.Bounds.Width, fab.Bounds.Height);
        return [.. visible.Where(c => (c is TextBlock { Text.Length: > 0 } || c is Button or TextBox or ComboBox or CheckBox or ToggleSwitch or DateField or TimeField or NumberField or MoneyField)
                && c != fab && !fab.IsVisualAncestorOf(c) && !c.IsVisualAncestorOf(fab))
            .Where(c => new Rect(LeftOf(window, c), TopOf(window, c), c.Bounds.Width, c.Bounds.Height).Intersects(zone.Deflate(0.5)))
            .Select(c => $"{area}: {MaskElement(c)} schneidet den KI-Knopf")];
    }

    private static string MaskElement(Control control) =>
        $"{control.GetType().Name}{(string.IsNullOrEmpty(control.Name) ? "" : " " + control.Name)}{(control is TextBlock t ? $" „{t.Text}“" : "")}{(control is ContentControl { Content: string s } ? $" „{s}“" : "")} [{control.DataContext?.GetType().Name}]";
}
