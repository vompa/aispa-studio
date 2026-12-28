using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

/// <summary>Sperre und Schnellwechsel in zwei Schritten (Design-Brief 5.37, T-472): Ablauf mit Esc, Laden, Prüfen und Sperrzeit mit steuerbarer Uhr.</summary>
public sealed partial class ViewTests
{
    private const string DeviceState = "GET /api/auth/quick-switch";

    /// <summary>Uhr des Beispieltags: Bis <see cref="Stop"/> laufen Zeitgeber echt (Start der App), danach nur noch mit <see cref="Advance"/>.</summary>
    internal sealed class SteppedTime : TimeProvider
    {
        private readonly List<Held> _held = [];
        private DateTimeOffset _now = SpaSample.At(11, 40);
        private bool _stopped;

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");

        public void Stop() => _stopped = true;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (!_stopped)
            {
                return base.CreateTimer(callback, state, dueTime, period);
            }

            var timer = new Held(callback, state, _now + dueTime);
            _held.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            _now += by;
            foreach (var timer in _held.Where(t => t.Due <= _now).ToList())
            {
                _held.Remove(timer);
                timer.Fire();
            }
        }

        private sealed class Held(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
        {
            private bool _disposed;

            public DateTimeOffset Due { get; } = due;

            public void Fire()
            {
                if (!_disposed)
                {
                    callback(state);
                }
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) => !_disposed;

            public void Dispose() => _disposed = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private static bool ShowsText(Window window, string text) =>
        window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text == text);

    private static List<string> TileNames(Window window) => [.. PersonTiles(window).Select(t => ((QuickSwitchChoice)t.DataContext!).Name)];

    private static bool HasPinBox(Window window) => window.GetVisualDescendants().OfType<PinField>().Any(b => b.IsEffectivelyVisible);

    /// <summary>Öffnet die App mit einer Uhr, die ab hier der Test stellt, und sperrt sie.</summary>
    private static async Task<(Window Window, MainViewModel Main, SteppedTime Time)> LockedAppAsync(StubApi stub, Action? beforeLock = null)
    {
        var time = new SteppedTime();
        var (window, main) = new SavedOnThisPc().OpenApp(stub, time);
        await SignedInCalendar(main);
        await Pump(Settling);
        time.Stop();
        beforeLock?.Invoke();
        await LockByKeyAsync(window);
        Assert.Equal(LockStage.Cover, main.Lock?.Stage);
        return (window, main, time);
    }

    [Fact]
    public Task Personenwahl_und_PIN_sind_an_Sperre_und_Anmeldung_zwei_Schritte_und_Esc_geht_je_einen_zurueck() => Session.Dispatch(async () =>
    {
        QuickSwitchPerson[] unsorted = [new("o2", "Daniel Url", StaffRole.Therapist, 4), new("u1", "Katrin Aigner", StaffRole.Owner, 6), new("o1", "Birgit Rainer", StaffRole.Manager, 4)];
        var (window, main, _) = await LockedAppAsync(LockApi().OnDeviceCheck(QuickSwitchTests.Device, unsorted));
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        for (var round = 0; round < 2; round++)
        {
            ClickCenter(window, Named<Button>(window, "LockOther"));
            await Pump(Settling);
            // Die gesperrte Person zuerst, dann alphabetisch; noch kein PIN-Feld.
            Assert.Equal(["Katrin Aigner", "Birgit Rainer", "Daniel Url"], TileNames(window));
            Assert.False(HasPinBox(window));
            if (round == 0)
            {
                await ChooseTypeAndStepBackAsync(window);
            }

            // Auch beim zweiten Mal führt die gesperrte Person zu ihrer PIN-Abfrage.
            ClickCenter(window, PersonTile(window, "Katrin Aigner"));
            await Pump(Settling);
            Assert.Equal(LockStage.Pin, main.Lock?.Stage);
        }

        window.KeyTextInput("12");
        Press(window, PhysicalKey.Escape);
        await Pump();
        Assert.Equal((LockStage.Pin, ""), (main.Lock?.Stage, VisiblePinBox(window).Text ?? ""));
        Press(window, PhysicalKey.Escape);
        Assert.Equal(LockStage.Cover, main.Lock?.Stage);
        window.Close();

        var login = new LoginViewModel(new StubApi().OnDeviceCheck(QuickSwitchTests.Device, unsorted).Client(), _ => Task.CompletedTask);
        await login.LoadAsync();
        window = await Show(new LoginView { DataContext = login });
        Assert.Equal(["Birgit Rainer", "Daniel Url", "Katrin Aigner"], TileNames(window));
        Assert.False(HasPinBox(window));
        await ChooseTypeAndStepBackAsync(window);
        window.Close();

        // Genau eine Person ist an der Anmeldung schon gewählt; der Weg zurück bleibt.
        login = new LoginViewModel(new StubApi().OnDeviceCheck(QuickSwitchTests.Device, [unsorted[0]]).Client(), _ => Task.CompletedTask);
        await login.LoadAsync();
        window = await Show(new LoginView { DataContext = login });
        Assert.Same(VisiblePinBox(window), Focused(window));
        Press(window, PhysicalKey.Escape);
        await Pump(Settling);
        Assert.Equal("Daniel Url", FocusedPerson(window));
        window.Close();
        return true;

        static async Task ChooseTypeAndStepBackAsync(Window window)
        {
            ClickCenter(window, PersonTile(window, "Daniel Url"));
            await Pump(Settling);
            Assert.Empty(TileNames(window));
            Assert.True(ShowsText(window, "Daniel Url"));
            Assert.Same(VisiblePinBox(window), Focused(window));
            window.KeyTextInput("12");
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.Equal("", VisiblePinBox(window).Text ?? "");
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(HasPinBox(window));
            Assert.Equal("Daniel Url", FocusedPerson(window));
        }
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_oeffnet_andere_Person_sofort_und_trennt_Laden_und_Fehler_vom_leeren_Zustand() => Session.Dispatch(async () =>
    {
        var none = UiText.T("shell.lock.noOther");
        var loading = UiText.T("controls.quickSwitchPicker.loading");
        var answer = new TaskCompletionSource();
        var stub = DeskApi(3);
        var (window, main, time) = await LockedAppAsync(stub, () => stub.Hold(DeviceState, answer.Task));
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        ClickCenter(window, Named<Button>(window, "LockOther"));
        await Pump();
        Assert.Equal(LockStage.People, main.Lock?.Stage);
        Assert.Equal((false, false), (ShowsText(window, none), ShowsText(window, loading)));
        time.Advance(TimeSpan.FromMilliseconds(300));
        await Pump();
        Assert.Equal((false, true), (ShowsText(window, none), ShowsText(window, loading)));
        SaveShot(window, "sperre-personen-laden", "hell");

        stub.On(DeviceState, null, HttpStatusCode.InternalServerError);
        answer.SetResult();
        await Pump(Settling);
        var failed = window.GetVisualDescendants().OfType<InfoBar>().Single(b => b.IsEffectivelyVisible);
        Assert.Equal((InfoBarSeverity.Error, false, false), (failed.Severity, ShowsText(window, none), ShowsText(window, loading)));
        SaveShot(window, "sperre-personen-fehler", "hell");

        stub.OnDeviceCheck(QuickSwitchTests.Device, TeamAtDesk(3));
        ClickCenter(window, ButtonWithText(window, UiText.T("controls.quickSwitchPicker.retry")));
        await Pump(Settling);
        Assert.Equal(4, PersonTiles(window).Count);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Personenwahl_zeigt_an_Sperre_und_Anmeldung_ab_300_ms_Text_und_Balken_auch_beim_neuen_Versuch() => Session.Dispatch(async () =>
    {
        var answer = new TaskCompletionSource();
        var stub = DeskApi(3);
        var (window, _, time) = await LockedAppAsync(stub, () => stub.Hold(DeviceState, answer.Task));
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        ClickCenter(window, Named<Button>(window, "LockOther"));
        await FailRetryAndLoadAsync(window, stub, time, answer);
        window.Close();

        // Die Anmeldung zeigt die Personenwahl, sobald sie das Gerät kennt; danach fehlen die Personen.
        time = new SteppedTime();
        time.Stop();
        stub = new StubApi().OnDeviceCheck(QuickSwitchTests.Device, []);
        var login = new LoginViewModel(stub.Client(), _ => Task.CompletedTask, time: time);
        await login.LoadAsync();
        window = await Show(new LoginView { DataContext = login });
        answer = new TaskCompletionSource();
        stub.Hold(DeviceState, answer.Task);
        login.LoadQuickSwitchCommand.Execute(null);
        await FailRetryAndLoadAsync(window, stub, time, answer);
        window.Close();
        return true;

        static async Task FailRetryAndLoadAsync(Window window, StubApi stub, SteppedTime time, TaskCompletionSource answer)
        {
            await AssertLoadingAsync(window, time);
            stub.On(DeviceState, null, HttpStatusCode.InternalServerError);
            answer.SetResult();
            await Pump(Settling);

            answer = new TaskCompletionSource();
            stub.OnDeviceCheck(QuickSwitchTests.Device, TeamAtDesk(3)).Hold(DeviceState, answer.Task);
            ClickCenter(window, ButtonWithText(window, UiText.T("controls.quickSwitchPicker.retry")));
            await AssertLoadingAsync(window, time);
            answer.SetResult();
            await Pump(Settling);
            Assert.Equal((4, (false, false)), (PersonTiles(window).Count, Loading(window)));
        }

        static async Task AssertLoadingAsync(Window window, SteppedTime time)
        {
            await Pump();
            Assert.Equal((false, false), Loading(window));
            time.Advance(TimeSpan.FromMilliseconds(300));
            await Pump();
            Assert.Equal((true, true), Loading(window));
        }

        static (bool Text, bool Bar) Loading(Window window) =>
            (ShowsText(window, UiText.T("controls.quickSwitchPicker.loading")), window.GetVisualDescendants().OfType<ProgressBar>().Any(b => b.IsEffectivelyVisible && b.IsIndeterminate));
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_verwirft_Eingaben_waehrend_der_Pruefung_nennt_sie_ab_400_ms_und_gibt_nach_10_s_auf() => Session.Dispatch(async () =>
    {
        const string Checking = "PIN wird geprüft …";
        var answer = new TaskCompletionSource();
        var stub = LockApi().On(VerifyPin, null, HttpStatusCode.Unauthorized).Hold(VerifyPin, answer.Task);
        var (window, main, time) = await LockedAppAsync(stub);
        Press(window, PhysicalKey.Enter);
        await Pump(Settling);
        window.KeyTextInput("123456");
        var pin = VisiblePinBox(window);
        window.KeyTextInput("7");
        Press(window, PhysicalKey.Backspace);
        Press(window, PhysicalKey.Escape);
        await Pump();
        Assert.Equal((true, "123456", false), (pin.IsReadOnly, pin.Text, ShowsText(window, Checking)));
        time.Advance(TimeSpan.FromMilliseconds(400));
        await Pump();
        Assert.True(ShowsText(window, Checking));
        SaveShot(window, "sperre-pin-wird-geprueft", "hell");
        answer.SetResult();
        await Pump(Settling);
        Assert.Equal((false, "", FieldMessageKind.Error, false), (pin.IsReadOnly, pin.Text ?? "", FrameOf(pin).MessageKind, ShowsText(window, Checking)));
        Assert.Same(pin, Focused(window));

        stub.Hold(VerifyPin, new TaskCompletionSource().Task);
        window.KeyTextInput("123456");
        await Pump();
        time.Advance(TimeSpan.FromSeconds(10));
        await Pump(Settling);
        Assert.Equal((false, "", "Der Server antwortet nicht. PIN noch einmal eingeben."), (pin.IsReadOnly, pin.Text ?? "", FrameOf(pin).Message));
        Assert.Same(pin, Focused(window));
        Assert.True(main.IsLocked);
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_zaehlt_die_Sperrzeit_der_PIN_herunter_und_nimmt_solange_keine_Ziffer_an() => Session.Dispatch(async () =>
    {
        var stub = LockApi().On(VerifyPin, new { title = "Gesperrt.", detail = "Zu viele Fehlversuche.", lockedMinutes = 12 }, HttpStatusCode.Locked);
        var (window, main, time) = await LockedAppAsync(stub);
        window.KeyTextInput("1");
        window.KeyTextInput("23456");
        await Pump(Settling);
        var pin = VisiblePinBox(window);
        Assert.Contains("noch 12 Minuten", FrameOf(pin).Message, StringComparison.Ordinal);
        SaveShot(window, "sperre-pin-gesperrt", "hell");

        time.Advance(TimeSpan.FromSeconds(61));
        await main.TickAsync();
        await Pump();
        Assert.Contains("noch 11 Minuten", FrameOf(pin).Message, StringComparison.Ordinal);

        // Auch über das Sperrbild kommt keine Ziffer ins Feld.
        Press(window, PhysicalKey.Escape);
        Assert.Equal(LockStage.Cover, main.Lock?.Stage);
        window.KeyTextInput("1");
        window.KeyTextInput("23456");
        await Pump(Settling);
        Assert.Equal((LockStage.Pin, true, ""), (main.Lock?.Stage, pin.IsReadOnly, pin.Text ?? ""));
        Assert.Single(stub.Calls, c => c.Route == VerifyPin);

        // Die Sperre kann inzwischen aufgehoben sein (neue PIN an einem anderen Gerät): Der Knopf gibt das Feld für einen Versuch frei, der Server entscheidet.
        ClickCenter(window, ButtonWithText(window, UiText.T("controls.pinEntry.retry")));
        await Pump(Settling);
        Assert.Equal((false, FieldMessageKind.None, (IInputElement?)pin), (pin.IsReadOnly, FrameOf(pin).MessageKind, Focused(window)));
        window.KeyTextInput("123456");
        await Pump(Settling);
        Assert.Equal((true, 2), (pin.IsReadOnly, stub.Calls.Count(c => c.Route == VerifyPin)));
        Assert.Contains("noch 12 Minuten", FrameOf(pin).Message, StringComparison.Ordinal);

        time.Advance(TimeSpan.FromMinutes(12));
        await main.TickAsync();
        await Pump();
        Assert.Equal((false, FieldMessageKind.None), (pin.IsReadOnly, FrameOf(pin).MessageKind));
        window.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task Sperre_schliesst_nur_Popups_des_eigenen_Fensters() => Session.Dispatch(async () =>
    {
        var popup = new Popup { Child = new TextBlock { Text = "Hinweis" } };
        var other = new Window { Content = new Panel { Children = { popup } }, Width = 300, Height = 200 };
        other.Show();
        popup.IsOpen = true;
        var (window, main, _) = await LockedAppAsync(LockApi());
        var openedBefore = popup.IsOpen;
        popup.IsOpen = false;
        popup.IsOpen = true;
        await Pump();
        Assert.Equal((true, true, true), (openedBefore, popup.IsOpen, main.IsLocked));
        other.Close();
        window.Close();
        return true;
    }, CancellationToken.None);

    [Theory]
    [MemberData(nameof(ImageThemes))]
    public Task Sperre_PIN_vergessen_zeigt_den_Weg_in_der_Karte_Esc_gibt_den_Fokus_zurueck_und_Abmelden_fuehrt_zur_Anmeldung(string theme) =>
        Render(theme, "sperre-pin-vergessen-abgemeldet", async (window, main) =>
        {
            var calendar = await SignedInCalendar(main);
            await LockByKeyAsync(window);
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            var card = Named<Border>(window, "LockPinCard");
            var link = VisibleNamed<Button>(window, "PinForgot");
            Assert.DoesNotContain(card.GetVisualDescendants().OfType<Control>(), c => c.Name == "PinForgotHint" && c.IsEffectivelyVisible);

            // Nur mit der Tastatur: Enter auf dem Link klappt den Weg in der Karte auf, die Sperre bleibt.
            link.Focus();
            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            var hint = VisibleNamed<Control>(window, "PinForgotHint");
            Assert.True(card.IsVisualAncestorOf(hint));
            Assert.True(ShowsText(hint, UiText.T("shell.account.pin")));
            Assert.Equal((true, LockStage.Pin), (main.IsLocked, main.Lock?.Stage));
            SaveShot(window, "sperre-pin-vergessen", theme);

            var signOut = VisibleNamed<Button>(window, "PinForgotAction");
            signOut.Focus();
            Press(window, PhysicalKey.Escape);
            await Pump(Settling);
            Assert.False(hint.IsEffectivelyVisible);
            Assert.Same(link, Focused(window));

            Press(window, PhysicalKey.Enter);
            await Pump(Settling);
            ClickCenter(window, signOut);
            await Pump(Settling);
            Assert.IsType<LoginViewModel>(main.Content);
            Assert.Null(main.Lock);
            return calendar;
        }, LockApi());

    [Fact]
    public Task Anmeldung_PIN_vergessen_zeigt_den_Weg_ueber_Anderes_Konto_und_oeffnet_die_Anmeldung_mit_Code() => Session.Dispatch(async () =>
    {
        var login = new LoginViewModel(new StubApi().OnDeviceCheck(QuickSwitchTests.Device, [.. DeskPeople.Take(2)]).Client(), _ => Task.CompletedTask);
        await login.LoadAsync();
        var window = await Show(new LoginView { DataContext = login });
        ClickCenter(window, PersonTile(window, "Daniel Url"));
        await Pump(Settling);
        ClickCenter(window, VisibleNamed<Button>(window, "PinForgot"));
        await Pump(Settling);
        var action = VisibleNamed<Button>(window, "PinForgotAction");
        Assert.Equal(login.OtherAccountText, action.Content);
        SaveShot(window, "anmeldung-pin-vergessen", "hell");

        ClickCenter(window, action);
        await Pump(Settling);
        Assert.False(HasPinBox(window));
        Assert.Same(Named<TextBox>(window, "CodeBox"), Focused(window));
        window.Close();
        return true;
    }, CancellationToken.None);
}
