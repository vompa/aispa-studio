using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Schnellwechsel per PIN am Empfangsgerät (ADR 0042) in der Windows-App.</summary>
public sealed class QuickSwitchTests
{
    private sealed class MovingTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = TestData.At(10);

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    internal static readonly SharedDeviceDto Device = new(Guid.NewGuid(), "Empfang links", TestData.LocationId, "Wien", TestData.At(8), 5);

    internal static readonly List<QuickSwitchPerson> People =
    [
        new("u1", "Rita", StaffRole.Reception),
        new("u2", "Nina Kovač", StaffRole.Reception),
        new("u3", "Katrin Aigner", StaffRole.Manager),
    ];

    private static StubApi Api() => new StubApi()
        .On("GET /api/system/status", new SystemStatus("1", "Test", DateTimeOffset.UtcNow))
        .OnDeviceCheck(Device, People)
        .On("GET /api/locations", new List<LocationDto>());

    [Fact]
    public async Task Am_Empfangsgeraet_Name_waehlen_und_PIN_eingeben()
    {
        var api = Api().On("POST /api/auth/quick-switch", null, HttpStatusCode.Unauthorized);
        var main = new MainViewModel(api.Client());
        await main.StartAsync();

        var login = Assert.IsType<LoginViewModel>(main.Content);
        Assert.True(login.IsQuickSwitch);
        Assert.False(login.ShowCodeForm);
        Assert.Equal("Empfangsgerät „Empfang links“ · Wien", login.DeviceText);
        Assert.Equal(3, login.People.Count);

        var rita = login.People.Single(p => p.Name == "Rita");
        login.ChoosePersonCommand.Execute(rita);
        Assert.Same(rita, login.Person);
        login.PinEntry.Pin = "123";
        Assert.False(login.QuickSwitchCommand.CanExecute(null));
        login.PinEntry.Pin = "1234";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        Assert.Contains("PIN falsch", login.PinEntry.Error, StringComparison.Ordinal);
        Assert.Null(login.Error);
        Assert.Equal("", login.PinEntry.Pin);

        api.OnSignIn("POST /api/auth/quick-switch", TestData.Reception()).On("GET /api/auth/me", TestData.Reception());
        login.PinEntry.Pin = "1234";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        Assert.Equal("Person wechseln", shell.SignOutText);
        Assert.Contains("{\"userId\":\"u1\",\"pin\":\"1234\"}", api.Calls.Last(c => c.Route == "POST /api/auth/quick-switch").Body, StringComparison.Ordinal);

        // „Anderes Konto“ klappt die Anmeldung mit Code auf.
        login.RequestCodeCommand.Execute(null);
        Assert.True(login.ShowCodeForm);
    }

    [Fact]
    public async Task Ohne_Eingabe_warnt_die_App_und_meldet_dann_ab()
    {
        var time = new MovingTime();
        var api = Api().On("GET /api/auth/me", TestData.Reception()).On("POST /api/auth/logout", null);
        var main = new MainViewModel(api.Client(), time: time);
        await main.StartAsync();
        Assert.IsType<ShellViewModel>(main.Content);
        Assert.Equal(Device, main.Device);

        time.Now += TimeSpan.FromSeconds(4 * 60 + 40);
        await main.TickAsync();
        Assert.Equal(20, main.IdleSecondsLeft);
        Assert.Equal("Ohne Eingabe wird in 20 Sekunden abgemeldet.", main.IdleText);

        main.KeepWorkingCommand.Execute(null);
        Assert.False(main.IsIdleWarning);
        time.Now += TimeSpan.FromMinutes(4);
        await main.TickAsync();
        Assert.IsType<ShellViewModel>(main.Content);

        time.Now += TimeSpan.FromMinutes(1);
        await main.TickAsync();
        Assert.Contains(api.Calls, c => c.Route == "POST /api/auth/logout");
        Assert.True(Assert.IsType<LoginViewModel>(main.Content).IsQuickSwitch);
    }

    [Fact]
    public async Task Nur_die_bestaetigte_Geraetevorgabe_bleibt_beim_Abmelden_und_bis_zum_Widerruf_erhalten()
    {
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store);
        var server = Api().On("POST /api/auth/logout", null);
        var api = server.Client(cache);
        await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", TestContext.Current.CancellationToken);
        Assert.Equal(Device, store.Load().SharedDevice);
        Assert.DoesNotContain("api/auth/quick-switch", store.Load().Responses.Keys);

        await api.SignOutAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Device, store.Load().SharedDevice);
        server.Down = true;
        Assert.False((await api.RevokeDeviceAsync(TestContext.Current.CancellationToken)).Ok);
        Assert.Equal(Device, store.Load().SharedDevice);
        server.Down = false;
        server.On("DELETE /api/auth/shared-device", null, HttpStatusCode.NoContent);
        Assert.True((await api.RevokeDeviceAsync(TestContext.Current.CancellationToken)).Ok);
        Assert.Null(store.Load().SharedDevice);
    }

    [Fact]
    public async Task Ein_gemerktes_Empfangsgeraet_ohne_lokale_Leerlaufvorgabe_braucht_den_Server()
    {
        var session = new MemorySessionStore();
        session.Save("test-session");
        var cookie = new MemorySessionStore();
        cookie.Save("test-device");
        var cache = new OfflineCache(new MemoryOfflineStore());
        var server = Api().On("GET /api/auth/me", TestData.Reception());
        var api = new ApiClient(new Uri("http://localhost/"), session, server, cache, deviceStore: cookie);
        Assert.NotNull((await api.GetAsync<CurrentUser>("api/auth/me", TestContext.Current.CancellationToken)).Value);
        server.Down = true;
        var main = new MainViewModel(api);

        await main.StartAsync();

        Assert.Null(main.Content);
        Assert.False(main.IsSignedIn);
        Assert.Contains("Leerlaufzeit", main.StatusText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Fehler_beim_Pruefen_des_Empfangsgeraets_nennt_den_HTTP_Status(HttpStatusCode status)
    {
        var session = new MemorySessionStore();
        session.Save("test-session");
        var device = new MemorySessionStore();
        device.Save("test-device");
        var server = Api().On("GET /api/auth/me", TestData.Reception()).On("GET /api/auth/quick-switch", null, status);
        var api = new ApiClient(new Uri("http://localhost/"), session, server, deviceStore: device);
        var main = new MainViewModel(api);
        await main.StartAsync();
        Assert.Null(main.Content);
        Assert.False(main.CanShowContent);
        Assert.True(main.IsConnected);
        Assert.Contains($"HTTP {(int)status}", main.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Empfangsgeraet_meldet_die_App_nicht_ab()
    {
        var time = new MovingTime();
        var api = Api().On("GET /api/auth/me", TestData.Reception()).On("GET /api/auth/quick-switch", new QuickSwitchState(null, []));
        var main = new MainViewModel(api.Client(deviceStore: new MemorySessionStore()), time: time);
        await main.StartAsync();

        time.Now += TimeSpan.FromHours(3);
        await main.TickAsync();

        var shell = Assert.IsType<ShellViewModel>(main.Content);
        Assert.Equal("Abmelden", shell.SignOutText);
        Assert.DoesNotContain(api.Calls, c => c.Route == "POST /api/auth/logout");
    }

    [Fact]
    public async Task Eigene_PIN_festlegen()
    {
        var api = Api().On("PUT /api/auth/pin", null, HttpStatusCode.NoContent);
        var shell = new ShellViewModel(api.Client(), TestData.Reception(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()),
            "", () => Task.CompletedTask);

        string? focus = null;
        shell.FocusRequested += field => focus = field;
        shell.PinInput = "12";
        // Zu kurz ist „Speichern“ aktiv; der Klick meldet den Fehler am Feld, setzt den Fokus dorthin und sendet nichts.
        Assert.True(shell.SavePinCommand.CanExecute(null));
        await shell.SavePinCommand.ExecuteAsync(null);
        Assert.Equal(("Bitte eine PIN mit mindestens 4 Ziffern eintragen.", ShellViewModel.PinField), (shell.PinError, focus));
        Assert.DoesNotContain(api.Calls, c => c.Route == "PUT /api/auth/pin");
        shell.PinInput = shell.PinRepeat = "4711";
        Assert.Null(shell.PinError);
        await shell.SavePinCommand.ExecuteAsync(null);

        Assert.True(shell.HasPin);
        Assert.Equal(4, shell.PinLength);
        Assert.Equal(("", ""), (shell.PinInput, shell.PinRepeat));
        Assert.StartsWith("PIN festgelegt", shell.PinText, StringComparison.Ordinal);
        Assert.Contains("\"pin\":\"4711\"", api.Calls.Last().Body, StringComparison.Ordinal);
        Assert.Equal("Neue PIN", shell.PinLabel);
        Assert.Equal("4 bis 6 Ziffern.", shell.PinHelp);
        shell.Dispose();
    }

    [Fact]
    public async Task Eigene_PIN_mit_abweichender_Wiederholung_meldet_den_Fehler_am_zweiten_Feld_und_sendet_nichts()
    {
        var api = Api().On("PUT /api/auth/pin", null, HttpStatusCode.NoContent);
        var shell = new ShellViewModel(api.Client(), TestData.Reception(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()),
            "", () => Task.CompletedTask);
        string? focus = null;
        shell.FocusRequested += field => focus = field;
        shell.PinInput = "4711";
        shell.PinRepeat = "4712";

        await shell.SavePinCommand.ExecuteAsync(null);

        Assert.NotNull(shell.PinRepeatError);
        Assert.Equal((null, ShellViewModel.PinRepeatField, false), (shell.PinError, focus, shell.HasPin));
        Assert.DoesNotContain(api.Calls, c => c.Route == "PUT /api/auth/pin");
        shell.PinRepeat = "4711";
        Assert.Null(shell.PinRepeatError);
        shell.Dispose();
    }

    [Fact]
    public async Task Eigene_PIN_entfernen()
    {
        var api = Api().On("PUT /api/auth/pin", null, HttpStatusCode.NoContent).On("DELETE /api/auth/pin", null, HttpStatusCode.NoContent);
        var shell = new ShellViewModel(api.Client(), TestData.Reception(), null, TimeProvider.System, new ThemeController(new MemorySettingsStore()),
            "", () => Task.CompletedTask);
        var before = shell.RemovePinCommand.CanExecute(null);
        shell.PinInput = shell.PinRepeat = "4711";
        await shell.SavePinCommand.ExecuteAsync(null);

        await shell.RemovePinCommand.ExecuteAsync(null);

        Assert.False(before);
        Assert.False(shell.HasPin);
        Assert.Null(shell.PinLength);
        Assert.False(shell.RemovePinCommand.CanExecute(null));
        Assert.Equal("DELETE /api/auth/pin", api.Calls.Last().Route);
        Assert.StartsWith("PIN entfernt", shell.PinText, StringComparison.Ordinal);
        Assert.Equal("PIN", shell.PinLabel);
        Assert.Equal("4 bis 6 Ziffern.", shell.PinHelp);
        shell.Dispose();
    }

    [Fact]
    public async Task Leitung_meldet_den_PC_als_Empfangsgeraet_an_und_wieder_ab()
    {
        var api = Api()
            .On("GET /api/locations", new List<LocationDto> { TestData.Location })
            .OnDeviceRegistration(Device)
            .On("DELETE /api/auth/shared-device", null, HttpStatusCode.NoContent);
        SharedDeviceDto? changed = Device;
        var devices = new DevicesViewModel(api.Client(new OfflineCache(new MemoryOfflineStore())), new MemorySettingsStore())
        { CanManageDevice = true, DeviceChanged = d => changed = d };
        await devices.InitializeAsync();

        Assert.Equal(TestData.LocationId, devices.DeviceLocation?.Id);
        devices.DeviceName = "Empfang links";
        await devices.RegisterDeviceCommand.ExecuteAsync(null);
        Assert.True(devices.IsSharedDevice);
        Assert.Equal(Device, changed);
        Assert.Contains("\"idleMinutes\":5", api.Calls.Last(c => c.Route == "POST /api/auth/shared-device").Body, StringComparison.Ordinal);

        await devices.RevokeDeviceCommand.ExecuteAsync(null);
        Assert.False(devices.IsSharedDevice);
        Assert.Null(changed);
        await devices.DisposeAsync();
    }

    private const string Switch = "POST /api/auth/quick-switch";

    private const string Verify = "POST /api/auth/pin/verify";

    private static List<QuickSwitchPerson> Desk(int ninasLength) => [People[0] with { PinLength = 4 }, People[1] with { PinLength = ninasLength }];

    private static void Choose(LoginViewModel login, string name) => login.ChoosePersonCommand.Execute(login.People.Single(p => p.Name == name));

    /// <summary>Gesperrte App von Katrin am Empfangsgerät, ohne Fenster; die Uhr stellt der Test.</summary>
    private static async Task<(LockViewModel Lock, OfflineCache Offline, ViewTests.SteppedTime Time)> LockAsync(StubApi stub, Action<LockViewModel> release, Func<LockViewModel, Task>? switchPerson = null)
    {
        var time = new ViewTests.SteppedTime();
        time.Stop();
        var user = TestData.Owner() with { HasPin = true, PinLength = 6 };
        var offline = new OfflineCache(new MemoryOfflineStore(), time) { Tenant = user.Access!.TenantId };
        var api = stub.Client(offline);
        var shell = new ShellViewModel(api, user, null, time, new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);
        await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", TestContext.Current.CancellationToken);
        shell.ApplyDeviceAccess(Device);
        LockViewModel locked = null!;
        locked = new LockViewModel(api, shell, time, () => release(locked), _ => switchPerson?.Invoke(locked) ?? Task.CompletedTask);
        await UntilAsync(() => locked.People is { People.Count: > 0, LoadQuickSwitchCommand.IsRunning: false });
        return (locked, offline, time);
    }

    /// <summary>Wartet auf einen Zustand, den eine Fortsetzung auf einem anderen Thread herstellt.</summary>
    private static async Task UntilAsync(Func<bool> reached)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!reached())
        {
            Assert.False(limit.IsCancellationRequested, "Der erwartete Zustand kam nicht.");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Auffrischen_uebernimmt_die_neue_PIN_Laenge_und_eine_fehlende_Person()
    {
        var api = Api().OnDeviceCheck(Device, Desk(4)).On(Switch, null, HttpStatusCode.Unauthorized);
        var login = new LoginViewModel(api.Client(), _ => Task.CompletedTask);
        await login.LoadQuickSwitchAsync();
        Choose(login, "Nina Kovač");
        login.PinEntry.Pin = "12";
        await login.LoadQuickSwitchAsync();
        Assert.Equal((4, "12"), (login.PinEntry.Length, login.PinEntry.Pin));

        api.OnDeviceCheck(Device, Desk(6));
        await login.LoadQuickSwitchAsync();
        Assert.Equal((6, ""), (login.PinEntry.Length, login.PinEntry.Pin));

        // Eine abgelehnte PIN lädt selbst nach; der Grund bleibt am Feld.
        api.OnDeviceCheck(Device, Desk(5));
        login.PinEntry.Pin = "123456";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        Assert.Equal((5, ""), (login.PinEntry.Length, login.PinEntry.Pin));
        Assert.Contains("PIN falsch", login.PinEntry.Error, StringComparison.Ordinal);

        api.OnDeviceCheck(Device, [People[0], People[2]]);
        login.PinEntry.Pin = "12345";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        Assert.True(login.IsChoosingPerson);
        Assert.Equal(["Katrin Aigner", "Rita"], login.People.Select(p => p.Name));

        // An der Sperre kommt die Länge der eigenen PIN aus derselben Liste.
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, [.. Desk(4), new("u3", "Katrin", StaffRole.Owner, 5)]), _ => { });
        Assert.Equal(5, locked.PinEntry.Length);
    }

    [Fact]
    public async Task Die_Kalenderfarbe_aus_der_Personenliste_steht_auf_der_Kachel_und_in_der_PIN_Abfrage()
    {
        var api = Api().OnDeviceCheck(Device, [People[0], People[1] with { Color = "#2f6f5e" }]);
        var login = new LoginViewModel(api.Client(), _ => Task.CompletedTask);
        await login.LoadQuickSwitchAsync();

        var nina = login.People.Single(p => p.Name == "Nina Kovač");
        Assert.Equal((true, "#2f6f5e"), (nina.HasColor, nina.Color));
        Choose(login, "Nina Kovač");
        Assert.Equal("#2f6f5e", login.PinEntry.Color);

        // Ohne Farbe bleibt der Kreis ruhig; die Farbe der Person davor bleibt nicht stehen.
        login.ChooseOtherPersonCommand.Execute(null);
        Assert.False(login.People.Single(p => p.Name == "Rita").HasColor);
        Choose(login, "Rita");
        Assert.False(login.PinEntry.HasColor);

        // Eine neue Farbe kommt beim Auffrischen auf dieselbe Kachel.
        api.OnDeviceCheck(Device, [People[0] with { Color = "#7a4fb3" }, People[1]]);
        await login.LoadQuickSwitchAsync();
        Assert.Equal("#7a4fb3", login.PinEntry.Color);
        Assert.False(nina.HasColor);
    }

    [Fact]
    public async Task An_der_Sperre_gilt_die_Farbe_aus_der_Personenliste_auch_fuer_Personen_die_der_Kalender_nicht_kennt()
    {
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, [People[0] with { Color = "#7a4fb3" }, People[1], new("u3", "Katrin", StaffRole.Owner, 6, "#2f6f5e")]), _ => { });

        Assert.Equal("#7a4fb3", locked.People!.People.Single(p => p.Name == "Rita").Color);
        Assert.False(locked.People.People.Single(p => p.Name == "Nina Kovač").HasColor);

        // Die gesperrte Person selbst: Die Farbe gilt auch, nachdem ihre PIN-Abfrage neu geöffnet ist.
        locked.ShowPinCommand.Execute(null);
        Assert.Equal("#2f6f5e", locked.PinEntry.Color);
    }

    [Fact]
    public async Task Waehrend_der_Pruefung_fuehrt_kein_Weg_weg_und_eine_spaete_Antwort_wechselt_niemanden()
    {
        var time = new ViewTests.SteppedTime();
        time.Stop();
        var answer = new TaskCompletionSource();
        var api = Api().OnDeviceCheck(Device, Desk(4)).OnSignIn(Switch, TestData.Reception()).Hold(Switch, answer.Task);
        CurrentUser? signedIn = null;
        var login = new LoginViewModel(api.Client(), user =>
        {
            signedIn = user;
            return Task.CompletedTask;
        }, time: time);
        await login.LoadQuickSwitchAsync();
        Choose(login, "Nina Kovač");
        login.PinEntry.Pin = "1234";
        var running = login.QuickSwitchCommand.ExecuteAsync(null);
        login.StepBackCommand.Execute(null);
        Assert.Equal(("Nina Kovač", "1234"), (login.Person?.Name, login.PinEntry.Pin));
        login.ChooseOtherPersonCommand.Execute(null);
        Assert.Equal(("Nina Kovač", "1234"), (login.Person?.Name, login.PinEntry.Pin));
        login.PinEntry.ForgotCommand!.Execute(null);
        Assert.Equal(("Nina Kovač", "1234", false), (login.Person?.Name, login.PinEntry.Pin, login.CodeRequested));

        await UntilAsync(() => api.Calls.Any(c => c.Route == Switch));
        time.Advance(TimeSpan.FromSeconds(10));
        answer.SetResult();
        await running;
        Assert.Equal((null, "", UiText.T("controls.pinEntry.noAnswer")), (signedIn, login.PinEntry.Pin, login.PinEntry.Error));

        var checking = new TaskCompletionSource();
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, Desk(4)).On(Verify, null, HttpStatusCode.NoContent).Hold(Verify, checking.Task), _ => { });
        locked.ShowPinCommand.Execute(null);
        locked.PinEntry.Pin = "123456";
        running = locked.UnlockCommand.ExecuteAsync(null);
        locked.BackCommand.Execute(null);
        Assert.Equal((LockStage.Pin, "123456"), (locked.Stage, locked.PinEntry.Pin));
        locked.ChooseOtherCommand.Execute(null);
        Assert.Equal((LockStage.Pin, "123456"), (locked.Stage, locked.PinEntry.Pin));
        checking.SetResult();
        await running;
    }

    [Fact]
    public async Task Sperrzeit_gilt_je_Person()
    {
        var api = Api().OnDeviceCheck(Device, Desk(4)).On(Switch, new { detail = "Zu viele Fehlversuche.", lockedMinutes = 12 }, HttpStatusCode.Locked);
        var login = new LoginViewModel(api.Client(), _ => Task.CompletedTask);
        await login.LoadQuickSwitchAsync();
        Choose(login, "Nina Kovač");
        login.PinEntry.Pin = "1234";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        Assert.True(login.PinEntry.IsReadOnly);

        login.ChooseOtherPersonCommand.Execute(null);
        Choose(login, "Rita");
        Assert.Equal((false, null), (login.PinEntry.IsReadOnly, login.PinEntry.Error));
        login.ChooseOtherPersonCommand.Execute(null);
        Choose(login, "Nina Kovač");
        Assert.True(login.PinEntry.IsReadOnly);
    }

    [Fact]
    public async Task Die_PIN_ist_beim_Freigeben_schon_geleert_und_nach_dem_Schliessen_der_Sperre_geschieht_nichts_mehr()
    {
        List<string> pins = [];
        var stub = Api().OnDeviceCheck(Device, Desk(4)).On(Verify, null, HttpStatusCode.NoContent).OnSignIn(Switch, TestData.Reception())
            .On("POST /api/customers", new { }, HttpStatusCode.Created);
        var (locked, _, _) = await LockAsync(stub, l => pins.Add("Entsperren:" + l.PinEntry.Pin));
        locked.PinEntry.Pin = "123456";
        await locked.UnlockCommand.ExecuteAsync(null);
        (locked, _, _) = await LockAsync(stub, _ => { }, l =>
        {
            pins.Add("Wechsel:" + l.People!.PinEntry.Pin);
            return Task.CompletedTask;
        });
        Choose(locked.People!, "Nina Kovač");
        locked.People!.PinEntry.Pin = "1234";
        await locked.People.QuickSwitchCommand.ExecuteAsync(null);
        Assert.Equal(["Entsperren:", "Wechsel:"], pins);

        // Die Sperre endet anders (etwa Abmelden nach Leerlauf), während der Server noch prüft bzw. Vorgemerktes hinausgeht.
        var answer = new TaskCompletionSource();
        stub.Hold(Verify, answer.Task).Hold("POST /api/customers", answer.Task);
        stub.Calls.Clear();
        (locked, var offline, _) = await LockAsync(stub, _ => pins.Add("spät"), _ =>
        {
            pins.Add("spät");
            return Task.CompletedTask;
        });
        offline.Enqueue(new PendingChange(Guid.NewGuid(), "api/customers", "{}", "Neue Kundin", TestData.At(10), null));
        Choose(locked.People!, "Nina Kovač");
        (locked.PinEntry.Pin, locked.People!.PinEntry.Pin) = ("123456", "1234");
        var unlocking = locked.UnlockCommand.ExecuteAsync(null);
        var switching = locked.People.QuickSwitchCommand.ExecuteAsync(null);
        locked.Close();
        Assert.Equal(("", ""), (locked.PinEntry.Pin, locked.People.PinEntry.Pin));
        answer.SetResult();
        await Task.WhenAll(unlocking, switching);
        Assert.Equal(2, pins.Count);
        Assert.DoesNotContain(stub.Calls, c => c.Route == Switch);
    }

    [Fact]
    public async Task PIN_vergessen_nennt_an_der_Sperre_Abmelden_und_an_der_Anmeldung_das_andere_Konto()
    {
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, Desk(4)), _ => { });
        locked.ShowPinCommand.Execute(null);
        Assert.False(locked.PinEntry.ShowsForgotHint);
        locked.PinEntry.ToggleForgotHintCommand.Execute(null);
        Assert.True(locked.PinEntry.ShowsForgotHint);
        Assert.Same(locked.SignOutCommand, locked.PinEntry.ForgotCommand);
        Assert.Contains($"„{locked.SignOutText}“", locked.PinEntry.ForgotStepChoose, StringComparison.Ordinal);

        // Auch wer die gesperrte App übernehmen will, kommt nur über das Abmelden zur Anmeldung ohne PIN; der Hinweis der gesperrten Person ist dann zu.
        locked.ChooseOtherCommand.Execute(null);
        Choose(locked.People!, "Nina Kovač");
        Assert.Same(locked.SignOutCommand, locked.People!.PinEntry.ForgotCommand);
        Assert.False(locked.PinEntry.ShowsForgotHint);

        var login = new LoginViewModel(Api().OnDeviceCheck(Device, Desk(4)).Client(), _ => Task.CompletedTask);
        await login.LoadAsync();
        Choose(login, "Rita");
        login.PinEntry.ToggleForgotHintCommand.Execute(null);
        Assert.Contains($"„{login.OtherAccountText}“", login.PinEntry.ForgotStepChoose, StringComparison.Ordinal);
        login.PinEntry.Pin = "12";
        login.PinEntry.ForgotCommand!.Execute(null);
        Assert.Equal((true, true, false, ""), (login.IsChoosingPerson, login.ShowCodeForm, login.PinEntry.ShowsForgotHint, login.PinEntry.Pin));

        // Schritt 2 nennt die Anmeldung, die es in der Betriebsart gibt.
        Choose(login, "Rita");
        Assert.Equal(UiText.T("controls.pinEntry.forgot.signIn"), login.PinEntry.ForgotStepSignIn);
        var standalone = new LoginViewModel(Api().OnDeviceCheck(Device, Desk(4)).On("GET /api/system/modules", new { standalone = true }).Client(), _ => Task.CompletedTask);
        await standalone.LoadAsync();
        Choose(standalone, "Rita");
        Assert.Equal(UiText.T("controls.pinEntry.forgot.signInPassword"), standalone.PinEntry.ForgotStepSignIn);
    }

    [Fact]
    public async Task Waehrend_des_Abmeldens_an_der_Sperre_wechselt_niemand_die_Person()
    {
        const string Pending = "POST /api/customers";
        var switched = false;
        var stub = Api().OnDeviceCheck(Device, Desk(4)).OnSignIn(Switch, TestData.Reception()).Hold(Pending, new TaskCompletionSource().Task);
        var (locked, offline, time) = await LockAsync(stub, _ => { }, _ =>
        {
            switched = true;
            return Task.CompletedTask;
        });
        offline.Enqueue(new PendingChange(Guid.NewGuid(), "api/customers", "{}", "Neue Kundin", time.GetUtcNow(), null));
        locked.ChooseOtherCommand.Execute(null);
        Choose(locked.People!, "Nina Kovač");
        var other = locked.People!.PinEntry;

        // „Abmelden“ aus dem Hinweis bei der PIN der anderen Person; das Vorgemerkte hängt.
        Assert.Same(locked.SignOutCommand, other.ForgotCommand);
        var signingOut = locked.SignOutCommand.ExecuteAsync(null);
        await UntilAsync(() => stub.Calls.Any(c => c.Route == Pending));
        Assert.Equal((true, true, true), (locked.IsSigningOut, other.IsReadOnly, locked.PinEntry.IsReadOnly));
        // Der Knopf zeigt den laufenden Text, der Schritt nennt weiter seinen Namen.
        Assert.Equal((UiText.T("shell.account.syncing"), UiText.T("controls.pinEntry.forgot.choose", new { action = UiText.T("shell.account.signOut") })),
            (other.ForgotCommandText, other.ForgotStepChoose));

        other.Pin = "1234";
        var switching = locked.People.QuickSwitchCommand.ExecuteAsync(null);
        time.Advance(TimeSpan.FromSeconds(5));
        await UntilAsync(() => switching.IsCompleted);
        Assert.False(switched);
        Assert.DoesNotContain(stub.Calls, c => c.Route == Switch);

        time.Advance(TimeSpan.FromSeconds(10));
        await signingOut;
        Assert.Equal((false, false), (locked.IsSigningOut, other.IsReadOnly));
    }

    [Fact]
    public async Task Gilt_die_PIN_nicht_mehr_nennt_die_Sperre_den_Weg_zu_einer_neuen()
    {
        // Etwa nach der Beförderung zur Leitung bei laufender App: Der Server antwortet wie ohne PIN.
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, Desk(4)).On(Verify, null, HttpStatusCode.Conflict), _ => Assert.Fail("Nicht freigeben."));
        locked.ShowPinCommand.Execute(null);
        locked.PinEntry.Pin = "123456";
        await locked.UnlockCommand.ExecuteAsync(null);

        Assert.Equal((UiText.T("shell.lock.pinNoLongerValid"), true, ""), (locked.PinEntry.Error, locked.PinEntry.ShowsForgotHint, locked.PinEntry.Pin));
    }

    [Fact]
    public async Task Esc_schliesst_zuerst_den_Hinweis_PIN_vergessen_und_laesst_die_Ziffern_stehen()
    {
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, Desk(4)), _ => { });
        locked.ShowPinCommand.Execute(null);
        locked.PinEntry.Pin = "12";
        locked.PinEntry.ToggleForgotHintCommand.Execute(null);
        locked.BackCommand.Execute(null);
        Assert.Equal((false, "12", LockStage.Pin), (locked.PinEntry.ShowsForgotHint, locked.PinEntry.Pin, locked.Stage));
        locked.BackCommand.Execute(null);
        Assert.Equal(("", LockStage.Pin), (locked.PinEntry.Pin, locked.Stage));

        // PIN-Abfrage einer anderen Person, an der Sperre wie an der Anmeldung.
        locked.ChooseOtherCommand.Execute(null);
        Choose(locked.People!, "Nina Kovač");
        var other = locked.People!.PinEntry;
        other.Pin = "12";
        other.ToggleForgotHintCommand.Execute(null);
        locked.BackCommand.Execute(null);
        Assert.Equal((false, "12", true), (other.ShowsForgotHint, other.Pin, locked.People.IsPinStep));
    }

    /// <summary>Speicher der Anmeldung, den ein anderes Programm festhält.</summary>
    private sealed class BlockedSessionStore : ISessionStore
    {
        public string? Load() => null;

        public void Save(string cookie) => throw new IOException("Datei gesperrt");

        public void Clear() => throw new IOException("Datei gesperrt");
    }

    [Fact]
    public async Task Eine_Ausnahme_in_der_Pruefung_leert_das_Feld_und_nennt_den_naechsten_Schritt()
    {
        var api = Api().OnDeviceCheck(Device, Desk(4)).OnSignIn(Switch, TestData.Reception());
        var login = new LoginViewModel(api.Client(session: new BlockedSessionStore()), _ => Task.CompletedTask);
        await login.LoadQuickSwitchAsync();
        Choose(login, "Nina Kovač");
        login.PinEntry.Pin = "1234";
        var switchFailure = await Record.ExceptionAsync(() => login.QuickSwitchCommand.ExecuteAsync(null));

        // Eine HTML-Seite statt der Antwort, etwa von einem Proxy.
        var (locked, _, _) = await LockAsync(Api().OnDeviceCheck(Device, Desk(4)).OnHtml(Verify), _ => Assert.Fail("Nicht freigeben."));
        locked.PinEntry.Pin = "123456";
        var focused = 0;
        locked.PinEntry.FocusRequested += () => focused++;
        var unlockFailure = await Record.ExceptionAsync(() => locked.UnlockCommand.ExecuteAsync(null));

        var failed = UiText.T("controls.pinEntry.failed");
        Assert.Equal(("", failed, false), (login.PinEntry.Pin, login.PinEntry.Error, login.PinEntry.IsReadOnly));
        Assert.Equal(("", failed, false, 1), (locked.PinEntry.Pin, locked.PinEntry.Error, locked.PinEntry.IsReadOnly, focused));
        // Die Ausnahme geht weiter ins Protokoll der App.
        Assert.NotNull(switchFailure);
        Assert.NotNull(unlockFailure);
    }

    [Fact]
    public async Task Vorgemerktes_und_PIN_teilen_sich_zehn_Sekunden_und_nichts_geht_verloren()
    {
        const string Pending = "POST /api/customers";
        var never = new TaskCompletionSource().Task;
        var switched = false;
        var stub = Api().OnDeviceCheck(Device, Desk(4)).OnSignIn(Switch, TestData.Reception()).Hold(Switch, never).Hold(Pending, never);
        var (locked, offline, time) = await LockAsync(stub, _ => { }, _ =>
        {
            switched = true;
            return Task.CompletedTask;
        });
        offline.Enqueue(new PendingChange(Guid.NewGuid(), "api/customers", "{}", "Neue Kundin", time.GetUtcNow(), null));
        Choose(locked.People!, "Nina Kovač");
        var entry = locked.People!.PinEntry;
        entry.Pin = "1234";
        var running = locked.People.QuickSwitchCommand.ExecuteAsync(null);
        await UntilAsync(() => stub.Calls.Any(c => c.Route == Pending));
        time.Advance(TimeSpan.FromMilliseconds(400));
        await UntilAsync(() => entry.ShowsChecking);
        Assert.DoesNotContain(stub.Calls, c => c.Route == Switch);

        // Hängt nur der Abgleich, geht die PIN trotzdem noch in derselben Frist hinaus.
        time.Advance(TimeSpan.FromMilliseconds(4600));
        await UntilAsync(() => stub.Calls.Any(c => c.Route == Switch));
        Assert.True(entry.ShowsChecking);
        time.Advance(TimeSpan.FromSeconds(5));
        await UntilAsync(() => running.IsCompleted);

        Assert.Equal(("", UiText.T("controls.pinEntry.noAnswer"), false, 1), (entry.Pin, entry.Error, switched, offline.Pending.Count));
    }

    [Fact]
    public async Task Ohne_Recht_kein_Anmelden_als_Empfangsgeraet()
    {
        var devices = new DevicesViewModel(Api().Client(), new MemorySettingsStore());
        await devices.InitializeAsync();
        Assert.False(devices.RegisterDeviceCommand.CanExecute(null));
        await devices.DisposeAsync();
    }
}
