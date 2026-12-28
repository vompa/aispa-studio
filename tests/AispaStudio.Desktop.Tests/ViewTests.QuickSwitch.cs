using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Personenwahl und PIN-Abfrage (Design-Brief 5.16 und 5.37) an der Sperre und an der Anmeldung: Raster, Lesbarkeit, Tastatur, Feldgröße und Namen.</summary>
public sealed partial class ViewTests
{
    private const string LongPersonName = "Gerhard-Maximilian Zehetner-Oberhuber";

    private static readonly QuickSwitchPerson[] DeskPeople =
    [
        new("o1", "Birgit Rainer", StaffRole.Manager, 4), new("o2", "Daniel Url", StaffRole.Therapist, 4), new("o3", LongPersonName, StaffRole.Therapist, 4),
        new("o4", "Ivana Marić", StaffRole.Reception, 4), new("o5", "Nina Kovač", StaffRole.Reception, 4), new("o6", "Örjan Lind", StaffRole.Therapist, 4),
        new("o7", "Sarah Pölzl", StaffRole.Reception, 4), new("o8", "Simon Berger", StaffRole.Therapist, 4), new("o9", "Theresa Winkler", StaffRole.Therapist, 4),
        new("o10", "Ulrike Hofer", StaffRole.Therapist, 4), new("o11", "Vera Lang", StaffRole.Therapist, 4), new("o12", "Walter Graf", StaffRole.Therapist, 4),
    ];

    /// <summary>Die gesperrte Katrin Aigner und <paramref name="others"/> andere Personen.</summary>
    private static List<QuickSwitchPerson> TeamAtDesk(int others) => [new("u1", "Katrin Aigner", StaffRole.Owner, 6), .. DeskPeople.Take(others)];

    /// <summary>Sichtbare Kacheln der Personenwahl in der Reihenfolge der Oberfläche.</summary>
    private static List<Control> PersonTiles(Window window) =>
        [.. window.GetVisualDescendants().OfType<Control>().Where(c => c is ToggleButton or ListBoxItem && c.DataContext is QuickSwitchChoice && c.IsEffectivelyVisible)];

    private static Control PersonTile(Window window, string name) => PersonTiles(window).Single(t => ((QuickSwitchChoice)t.DataContext!).Name == name);

    private static string? FocusedPerson(Window window) => ((Focused(window) as Control)?.DataContext as QuickSwitchChoice)?.Name;

    /// <summary>Sperrt das Empfangsgerät und öffnet „Andere Person“.</summary>
    private static async Task<CalendarViewModel> LockAndChooseOtherAsync(Window window, MainViewModel main)
    {
        var calendar = await SignedInCalendar(main);
        await Pump();
        await LockByKeyAsync(window);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        SaveShot(window, "sperre-pin-empfangsgeraet", "hell");
        ClickCenter(window, Named<Button>(window, "LockOther"));
        await Pump(Settling);
        Assert.Equal(LockStage.People, main.Lock?.Stage);
        SaveShot(window, "sperre-personen-vor-der-wahl", "hell");
        return calendar;
    }

    private static StubApi DeskApi(int others) => LockApi().OnDeviceCheck(QuickSwitchTests.Device, TeamAtDesk(others));

    [Fact]
    public Task Personenwahl_behaelt_beim_Auffrischen_den_Fokus_auf_derselben_Person() => Session.Dispatch(async () =>
    {
        var stub = DeskApi(3);
        var (window, main, _) = await LockedAppAsync(stub);
        var answer = new TaskCompletionSource();
        // Neue PIN-Länge der Person im Fokus, eine neue Person davor, eine weniger dahinter.
        stub.OnDeviceCheck(QuickSwitchTests.Device,
            [new("u1", "Katrin Aigner", StaffRole.Owner, 6), new("o0", "Anna Neu", StaffRole.Therapist, 4), DeskPeople[0], DeskPeople[1] with { PinLength = 6 }]).Hold(DeviceState, answer.Task);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        ClickCenter(window, Named<Button>(window, "LockOther"));
        await Pump(Settling);
        Press(window, PhysicalKey.ArrowRight);
        Assert.Equal("Daniel Url", FocusedPerson(window));

        answer.SetResult();
        await Pump(Settling);

        Assert.Equal(["Katrin Aigner", "Anna Neu", "Birgit Rainer", "Daniel Url"], TileNames(window));
        Assert.Equal("Daniel Url", FocusedPerson(window));
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.Equal(("Daniel Url", 6), (main.Lock?.People?.Person?.Name, (VisiblePinBox(window) as PinField)?.ExpectedLength));
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_zeigt_andere_Personen_in_zwei_gleichen_Spalten_und_kuerzt_lange_Namen() => Render("hell", "sperre-personen-raster", async (window, main) =>
    {
        var calendar = await LockAndChooseOtherAsync(window, main);
        var tiles = PersonTiles(window);
        Assert.Equal(13, tiles.Count);
        var lefts = tiles.Select(t => Math.Round(t.TranslatePoint(default, window)!.Value.X)).ToList();
        Assert.Equal(2, lefts.Distinct().Count());
        Assert.Equal(lefts, tiles.Select((_, i) => lefts[i % 2]));
        Assert.Single(tiles.Select(t => Math.Round(t.Bounds.Width)).Distinct());
        Assert.Single(tiles.Select(t => Math.Round(t.Bounds.Height)).Distinct());

        // Fünf Zeilen stehen ganz da, mehr rollen: Die Karte wächst nicht weiter.
        var scroll = tiles[0].FindAncestorOfType<ScrollViewer>()!;
        var fifthRow = tiles[9].TranslatePoint(new Point(0, tiles[9].Bounds.Height), scroll)!.Value.Y;
        Assert.True(fifthRow <= scroll.Bounds.Height, $"fünfte Zeile bis {fifthRow} in {scroll.Bounds.Height}");
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{scroll.Extent.Height} in {scroll.Viewport.Height}");

        // Ein langer Name kürzt; der volle steht im Hinweis.
        var name = PersonTile(window, LongPersonName).GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == LongPersonName);
        Assert.True(name.TextLayout.TextLines[0].HasCollapsed);
        Assert.Contains(name.GetSelfAndVisualAncestors().OfType<Control>().TakeWhile(c => c is not ScrollViewer), c => ToolTip.GetTip(c) as string == LongPersonName);
        return calendar;
    }, DeskApi(12));

    [Theory]
    [InlineData("hell")]
    [InlineData("dunkel")]
    public Task Sperre_Personen_sind_in_beiden_Farbschemata_lesbar(string theme) => Render(theme, "sperre-personen-lesbar", async (window, main) =>
    {
        var calendar = await LockAndChooseOtherAsync(window, main);
        AssertReadable("in Ruhe");
        window.MouseMove(PersonTile(window, "Sarah Pölzl").TranslatePoint(new Point(20, 20), window)!.Value);
        await Pump(Settling);
        AssertReadable("Zeiger darauf");
        SaveShot(window, "sperre-personen-farbe", theme);

        // Die PIN-Abfrage behält die Kalenderfarbe der Kachel; wer keine hat, bekommt nicht die der Person davor.
        Assert.Equal(Color.Parse(SpaSample.Lena.Color), await ColorAfterChoosingAsync(SpaSample.Lena.DisplayName));
        SaveShot(window, "sperre-pin-farbe", theme);
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        var soft = CircleColor(PersonTile(window, "Daniel Url"));
        Assert.Equal(soft, await ColorAfterChoosingAsync("Daniel Url"));
        return calendar;

        async Task<Color> ColorAfterChoosingAsync(string name)
        {
            ClickCenter(window, PersonTile(window, name));
            await Pump(Settling);
            return CircleColor(Named<Border>(window, "LockPeopleCard"));
        }

        static Color CircleColor(Control place) =>
            ColorOf(place.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("avatar") && b.IsEffectivelyVisible).Background);

        void AssertReadable(string state)
        {
            foreach (var tile in PersonTiles(window))
            {
                var surface = ColorOf(tile.GetVisualDescendants().OfType<ContentPresenter>().First().Background);
                foreach (var text in tile.GetVisualDescendants().OfType<TextBlock>().Where(t => !t.GetVisualAncestors().OfType<Border>().Any(b => b.Classes.Contains("avatar"))))
                {
                    var opacity = text.GetSelfAndVisualAncestors().TakeWhile(v => v != tile).Aggregate(1.0, (all, v) => all * v.Opacity);
                    var contrast = Contrast(ColorOf(text.Foreground), surface, opacity);
                    Assert.True(contrast >= 4.5, $"{theme}, {state}, „{text.Text}“: {contrast:0.00}:1");
                }
            }
        }
    }, LockApi().OnDeviceCheck(QuickSwitchTests.Device,
        [.. TeamAtDesk(7), new("o13", SpaSample.Lena.DisplayName, StaffRole.Therapist, 4), new("o14", "Gerhard Zehetner", StaffRole.Backoffice, 4)]));

    [Theory]
    [InlineData("hell")]
    [InlineData("dunkel")]
    public Task Anmeldung_am_Empfangsgeraet_zeigt_die_Kalenderfarbe_auf_Kachel_und_PIN_Abfrage(string theme) => Render(theme, "anmeldung-pin-farbe", async (window, main) =>
    {
        var api = new StubApi()
            .On("GET /api/system/status", new SystemStatus("0.9.0", "Production", DateTimeOffset.UtcNow))
            .OnDeviceCheck(QuickSwitchTests.Device,
                [DeskPeople[0] with { Color = "#2f6f5e" }, DeskPeople[1], DeskPeople[3] with { Color = "#b3541e" }, DeskPeople[4] with { Color = "#7a4fb3" }, DeskPeople[6] with { Color = "#e0b43a" }]);
        var signedOut = new MainViewModel(api.Client());
        window.DataContext = signedOut;
        await signedOut.StartAsync();
        await Pump(Settling);

        Assert.Equal(Color.Parse("#2f6f5e"), Circle(PersonTile(window, "Birgit Rainer")));
        Assert.Equal(ColorOf(window, "AccentSoftBrush"), Circle(PersonTile(window, "Daniel Url")));
        SaveShot(window, "anmeldung-personen-farbe", theme);

        ClickCenter(window, PersonTile(window, "Birgit Rainer"));
        await Pump(Settling);
        Assert.Equal(Color.Parse("#2f6f5e"), Circle(window.GetVisualDescendants().OfType<PinEntryView>().Single(v => v.IsEffectivelyVisible)));
        return signedOut;

        static Color Circle(Control place) =>
            ColorOf(place.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("avatar") && b.IsEffectivelyVisible).Background);
    });

    [Fact]
    public Task Sperre_Personen_sind_ein_Tabstopp_Pfeile_und_Buchstaben_bewegen_nur_und_nichts_erreicht_die_App_dahinter() => Render("hell", "sperre-personen-tasten", async (window, main) =>
    {
        var calendar = await LockAndChooseOtherAsync(window, main);
        var people = main.Lock!.People!;
        Assert.Equal("Birgit Rainer", FocusedPerson(window));

        List<string?> path = [];
        foreach (var key in (PhysicalKey[])[PhysicalKey.ArrowLeft, PhysicalKey.ArrowRight, PhysicalKey.ArrowDown, PhysicalKey.End, PhysicalKey.ArrowDown, PhysicalKey.Home, PhysicalKey.S, PhysicalKey.S, PhysicalKey.N, PhysicalKey.X])
        {
            Press(window, key);
            path.Add(FocusedPerson(window));
        }

        window.KeyPress(Key.Oem3, RawInputModifiers.None, PhysicalKey.Semicolon, "ö");
        path.Add(FocusedPerson(window));
        Assert.Equal(["Katrin Aigner", "Birgit Rainer", LongPersonName, "Simon Berger", "Simon Berger", "Katrin Aigner", "Sarah Pölzl", "Simon Berger", "Nina Kovač", "Nina Kovač", "Örjan Lind"], path);
        Assert.Null(people.Person);

        // Ein Klick neben die Karte lässt den Fokus auf der Person; Kürzel mit Strg bleiben auch hier gesperrt.
        window.MouseDown(new Point(5, 5), MouseButton.Left);
        window.MouseUp(new Point(5, 5), MouseButton.Left);
        Press(window, PhysicalKey.N);
        Assert.Equal("Nina Kovač", FocusedPerson(window));
        Press(window, PhysicalKey.N, RawInputModifiers.Control);
        await Pump();
        Assert.Equal((false, false, true), (calendar.HasPanel, calendar.ShowKeyHelp, main.IsLocked));

        Press(window, PhysicalKey.N);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        Assert.Equal("Nina Kovač", people.Person?.Name);
        Assert.Same(VisiblePinBox(window), Focused(window));

        // Auch vom PIN-Feld und vom Knopf darunter erreicht ein durchgelassener Buchstabe die App dahinter nicht.
        Press(window, PhysicalKey.N);
        Named<Button>(window, "LockOtherAgain").Focus();
        Press(window, PhysicalKey.N);
        await Pump();
        Assert.Equal((false, false, "", LockStage.People), (calendar.HasPanel, calendar.ShowKeyHelp, people.PinEntry.Pin, main.Lock?.Stage));
        VisiblePinBox(window).Focus();

        // Esc führt auf die gewählte Person zurück, Umschalt+Tab verlässt die Gruppe. Im Raster lässt die Sperre Buchstaben durch, auch am Knopf darunter erreichen sie die App nicht.
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Named<Button>(window, "LockBack").Focus();
        Press(window, PhysicalKey.N);
        await Pump();
        Assert.Equal((false, false, LockStage.People), (calendar.HasPanel, calendar.ShowKeyHelp, main.Lock?.Stage));
        PersonTile(window, "Nina Kovač").Focus();
        Assert.Equal("Nina Kovač", FocusedPerson(window));
        Press(window, PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.Null(FocusedPerson(window));
        return calendar;
    }, DeskApi(8));

    [Fact]
    public Task PIN_Feld_ist_an_Sperre_und_Anmeldung_gross_und_mittig_und_beim_Festlegen_kurz() => Session.Dispatch(async () =>
    {
        var login = await LoginIn("Empfangsgerät");
        var window = await Show(new LoginView { DataContext = login });
        AssertLarge(window, "Anmeldung");
        window.Close();
        await WithLockAsync(LockApi().OnDeviceCheck(QuickSwitchTests.Device, TeamAtDesk(7)), async locked =>
        {
            Press(locked, PhysicalKey.Enter);
            await Pump(Settling);
            AssertLarge(locked, "eigene PIN");
            ClickCenter(locked, Named<Button>(locked, "LockOther"));
            await Pump(Settling);
            ClickCenter(locked, PersonTile(locked, "Daniel Url"));
            await Pump(Settling);
            AssertLarge(locked, "andere Person");
        });
        await WithLockAsync(Api(), locked =>
        {
            var pin = Named<PinField>(locked, "LockPinInput");
            Assert.Equal((120, SizeOf(pin, "FontSizeText")), (pin.Bounds.Width, pin.FontSize));
            return Task.CompletedTask;
        });
        return true;

        static void AssertLarge(Window window, string place)
        {
            var pin = (PinField)VisiblePinBox(window);
            pin.Text = "12";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var frame = FrameOf(pin);
            Assert.True(pin.Bounds.Width >= 360 && Math.Abs(pin.Bounds.Width - frame.Bounds.Width) < 1, $"{place}: {pin.Bounds.Width} in {frame.Bounds.Width}");
            Assert.True(pin.FontSize == 24, $"{place}: Schrift {pin.FontSize}");
            var dots = pin.GetVisualDescendants().OfType<TextPresenter>().Single();
            var middle = dots.TranslatePoint(new Point(dots.TextLayout.HitTestTextPosition(1).X, 0), pin)!.Value.X - 3;
            Assert.True(Math.Abs(middle - (pin.Bounds.Width / 2)) <= 3, $"{place}: Punkte bei {middle}, Mitte {pin.Bounds.Width / 2}");
            var eye = pin.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible);
            Assert.True(eye.Bounds is { Width: >= 32, Height: >= 32 }, $"{place}: Auge {eye.Bounds.Size}");
            pin.Text = "";
        }
    }, CancellationToken.None);

    /// <summary>Öffnet die App mit <paramref name="stub"/>, sperrt sie und übergibt das Fenster.</summary>
    private static async Task WithLockAsync(StubApi stub, Func<Window, Task> act)
    {
        var (window, main) = new SavedOnThisPc().OpenApp(stub);
        await SignedInCalendar(main);
        await Pump();
        await LockByKeyAsync(window);
        await act(window);
        window.Close();
    }

    [Fact]
    public Task PIN_Feld_nennt_sich_selbst_und_jede_Ansicht_der_Sperre_hat_lesbare_Namen() => Session.Dispatch(async () =>
    {
        var alone = new PinField();
        var labeled = new PinField();
        var window = await ShowAsync("hell", alone, new FormField { Label = "Neue PIN", Content = labeled });
        var eye = alone.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible);
        var names = (ControlAutomationPeerName(alone), ControlAutomationPeerName(labeled), ControlAutomationPeerName(eye), AutomationProperties.GetHelpText(eye));
        window.Close();
        Assert.Equal((UiText.T("controls.pinField.name"), "Neue PIN", UiText.T("controls.pinField.revealName"), UiText.T("controls.pinField.reveal")), names);

        var problems = new List<string>();
        await WithLockAsync(DeskApi(7), async locked =>
        {
            Press(locked, PhysicalKey.Enter);
            await Pump(Settling);
            Assert.Equal(5, ScanNames(locked, "PIN-Abfrage", problems));
            ClickCenter(locked, Named<Button>(locked, "LockOther"));
            await Pump(Settling);
            Assert.Equal(8 + 1, ScanNames(locked, "Andere Person", problems));
            Assert.Equal("Daniel Url, Therapie", ControlAutomationPeerName(PersonTile(locked, "Daniel Url")));
            Assert.Equal(UiText.T("shell.lock.back", new { name = "Katrin Aigner" }), ControlAutomationPeerName(Named<Button>(locked, "LockBack")));
            ClickCenter(locked, PersonTile(locked, "Daniel Url"));
            await Pump(Settling);
            Assert.Equal(4, ScanNames(locked, "PIN der anderen Person", problems));
            Assert.Equal("PIN für Daniel Url", ControlAutomationPeerName((PinField)VisiblePinBox(locked)));
        });
        await WithLockAsync(Api(), locked =>
        {
            Assert.Equal(6, ScanNames(Named<Border>(locked, "LockSetPinCard"), "PIN festlegen", problems));
            return Task.CompletedTask;
        });
        AssertNoUnreadableNames(problems);
        return true;
    }, CancellationToken.None);
}
