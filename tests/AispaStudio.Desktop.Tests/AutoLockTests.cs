using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Automatische Sperre nach einer Zeit ohne Eingabe (Design-Brief 5.37, T-477).</summary>
public sealed class AutoLockTests
{
    private sealed class MovingTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = TestData.At(10);

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
    }

    private readonly MovingTime _time = new();

    private static StubApi Api(bool withPin = true) => new StubApi()
        .On("GET /api/system/status", new SystemStatus("1", "Test", DateTimeOffset.UtcNow))
        .On("GET /api/auth/me", withPin ? TestData.Reception() with { HasPin = true, PinLength = 4 } : TestData.Reception())
        .On("GET /api/auth/quick-switch", new QuickSwitchState(null, []))
        .On("POST /api/auth/pin/verify", null, HttpStatusCode.NoContent)
        .On("PUT /api/auth/pin", null, HttpStatusCode.NoContent)
        .On("POST /api/auth/logout", null)
        .On("GET /api/locations", new List<LocationDto>());

    private static MemorySettingsStore Stored(int minutes)
    {
        var settings = new MemorySettingsStore();
        settings.Save(new DesktopSettings(AutoLockMinutes: minutes));
        return settings;
    }

    private async Task<(MainViewModel Main, ShellViewModel Shell)> OpenAsync(StubApi stub, ISettingsStore settings)
    {
        var main = new MainViewModel(stub.Client(), time: _time, theme: new ThemeController(settings));
        await main.StartAsync();
        return (main, Assert.IsType<ShellViewModel>(main.Content));
    }

    private Task PassAsync(MainViewModel main, TimeSpan time)
    {
        _time.Now += time;
        return main.TickAsync();
    }

    private static async Task SaveChoiceAsync(ShellViewModel shell, int minutes)
    {
        await shell.Devices.InitializeAsync();
        shell.Devices.AutoLock = shell.Devices.AutoLockChoices.Single(c => c.Minutes == minutes);
        shell.Devices.SaveAutoLockCommand.Execute(null);
    }

    [Fact]
    public async Task Sperrt_nach_der_Zeit_ohne_Eingabe_und_beginnt_nach_dem_Entsperren_neu()
    {
        var (main, _) = await OpenAsync(Api(), new MemorySettingsStore());

        await PassAsync(main, TimeSpan.FromMinutes(4));
        main.NoteActivity();
        await PassAsync(main, TimeSpan.FromSeconds(299));
        Assert.Null(main.Lock);
        await PassAsync(main, TimeSpan.FromSeconds(1));
        Assert.True(main.IsLocked);

        await PassAsync(main, TimeSpan.FromHours(1));
        main.Lock!.PinEntry.Pin = "1234";
        await main.Lock.UnlockCommand.ExecuteAsync(null);
        await main.TickAsync();
        Assert.Null(main.Lock);
    }

    public enum Obstacle
    {
        NoPin,
        Offline,
        Off,
    }

    [Theory]
    [InlineData(Obstacle.NoPin)]
    [InlineData(Obstacle.Offline)]
    [InlineData(Obstacle.Off)]
    public async Task Sperrt_ohne_PIN_ohne_Verbindung_und_bei_Aus_nicht_und_sagt_dazu_nichts(Obstacle obstacle)
    {
        var stub = Api(withPin: obstacle != Obstacle.NoPin);
        var (main, shell) = await OpenAsync(stub, Stored(obstacle == Obstacle.Off ? 0 : 5));
        if (obstacle == Obstacle.Offline)
        {
            stub.Down = true;
            await shell.CheckConnectionCommand.ExecuteAsync(null);
            Assert.True(shell.IsOffline);
        }

        var toast = shell.Toast;
        await PassAsync(main, TimeSpan.FromHours(1));
        Assert.Null(main.Lock);
        Assert.False(main.DialogHost.HasDialog);
        Assert.Equal(toast, shell.Toast);

        // Gegenprobe: Ohne das Hindernis sperrt derselbe Ablauf.
        switch (obstacle)
        {
            case Obstacle.NoPin:
                shell.PinInput = shell.PinRepeat = "4711";
                await shell.SavePinCommand.ExecuteAsync(null);
                break;
            case Obstacle.Offline:
                stub.Down = false;
                await shell.CheckConnectionCommand.ExecuteAsync(null);
                break;
            default:
                await SaveChoiceAsync(shell, 2);
                break;
        }

        await main.TickAsync();
        Assert.True(main.IsLocked);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(5, false)]
    public async Task Am_Empfangsgeraet_sperrt_nur_die_kuerzere_Zeit_und_die_Abmeldung_bleibt(int minutes, bool locks)
    {
        var stub = Api().OnDeviceCheck(QuickSwitchTests.Device, QuickSwitchTests.People);
        var (main, _) = await OpenAsync(stub, Stored(minutes));
        var locked = false;
        main.PropertyChanged += (_, _) => locked |= main.IsLocked;

        await PassAsync(main, TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
        Assert.False(locked);
        await PassAsync(main, TimeSpan.FromSeconds(1));
        Assert.Equal(locks, locked);
        await PassAsync(main, TimeSpan.FromMinutes(5 - minutes));

        Assert.Contains(stub.Calls, c => c.Route == "POST /api/auth/logout");
        Assert.IsType<LoginViewModel>(main.Content);
    }

    [Fact]
    public async Task Geraete_speichert_die_Wahl_und_sie_gilt_sofort()
    {
        var folder = Directory.CreateTempSubdirectory("aispa-autolock-");
        try
        {
            // Eine Datei von vor T-477 kennt das Feld nicht: dann gelten 5 Minuten.
            var file = Path.Combine(folder.FullName, "einstellungen.json");
            await File.WriteAllTextAsync(file, """{"printerWidth":48}""", TestContext.Current.CancellationToken);
            var settings = new FileSettingsStore(file);
            var (main, shell) = await OpenAsync(Api(), settings);
            await shell.Devices.InitializeAsync();
            Assert.Equal(("5 Minuten", false), (shell.Devices.AutoLock?.Title, shell.Devices.SaveAutoLockCommand.CanExecute(null)));

            await SaveChoiceAsync(shell, 10);
            Assert.Equal((10, 48), (settings.Load().AutoLockMinutes, settings.Load().PrinterWidth));
            Assert.Equal(("Gespeichert für diesen PC.", false), (shell.Devices.AutoLockSavedText, shell.Devices.SaveAutoLockCommand.CanExecute(null)));

            await PassAsync(main, TimeSpan.FromMinutes(5));
            Assert.Null(main.Lock);
            await PassAsync(main, TimeSpan.FromMinutes(5));
            Assert.True(main.IsLocked);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    /// <summary>Die Kassa am Empfangsgerät mit einem Termin zum Abrechnen.</summary>
    private static StubApi PosApi(bool withPin = true, bool onDevice = true)
    {
        var stub = Api(withPin)
            .On("GET /api/locations", new List<LocationDto> { SpaSample.Vienna })
            .On("GET /api/pos/settings", new PosSettingsDto(20m, false))
            .On("GET /api/pos/registers", new List<CashRegisterDto> { SpaSample.Register })
            .On($"GET /api/pos/registers/{SpaSample.Register.Id}/bills", new List<BillDto>())
            .On("POST /api/pos/bills", SpaSample.Bill())
            .On($"POST /api/pos/bills/{SpaSample.BillId}/checkout", SpaSample.Receipt());
        return onDevice ? stub.OnDeviceCheck(QuickSwitchTests.Device with { LocationId = SpaSample.LocationId }, QuickSwitchTests.People) : stub;
    }

    private static async Task PayAsync(ShellViewModel shell)
    {
        await shell.CheckoutAsync(SpaSample.Paying);
        shell.Pos.FillRestCommand.Execute(shell.Pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        await shell.Pos.PayCommand.ExecuteAsync(null);
        Assert.True(shell.Pos.HasReceipt, shell.Pos.Error);
    }

    private static void OpenCalendar(ShellViewModel shell) => shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Calendar);

    private static async Task UnlockAsync(MainViewModel main)
    {
        main.Lock!.PinEntry.Pin = "1234";
        await main.Lock.UnlockCommand.ExecuteAsync(null);
        Assert.Null(main.Lock);
    }

    public enum NextStep
    {
        NextSale,
        OtherArea,
        Nothing,
    }

    [Theory]
    [InlineData(NextStep.NextSale)]
    [InlineData(NextStep.OtherArea)]
    [InlineData(NextStep.Nothing)]
    public async Task Am_Empfangsgeraet_sperrt_nach_dem_Kassieren_erst_der_naechste_Schritt_und_nur_einmal(NextStep step)
    {
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi();
        var (main, shell) = await OpenAsync(stub, new MemorySettingsStore());

        // Eine lange Zahlung zählt nicht: Die 30 Sekunden beginnen mit dem Beleg.
        await PassAsync(main, TimeSpan.FromSeconds(40));
        await PayAsync(shell);
        await main.TickAsync();
        Assert.Null(main.Lock);

        // Nach dem Senden per Mail lädt die Kassa denselben Beleg neu; der Vorgang ist damit nicht zu Ende.
        var paid = shell.Pos.Receipt!;
        stub.On($"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?q={paid.Receipt.Number}", new List<ReceiptDto> { paid.Receipt });
        await shell.Pos.ReloadReceiptAfterSendingAsync(paid.Receipt.Id);
        Assert.NotSame(paid, shell.Pos.Receipt);
        await PassAsync(main, TimeSpan.FromSeconds(29));
        main.NoteActivity();
        await PassAsync(main, TimeSpan.FromSeconds(29));
        Assert.Null(main.Lock);

        await TakeAsync(step);
        await main.TickAsync();
        Assert.True(main.IsLocked);

        await UnlockAsync(main);
        foreach (var later in new[] { NextStep.Nothing, NextStep.OtherArea, NextStep.NextSale })
        {
            await TakeAsync(later);
            await main.TickAsync();
            Assert.Null(main.Lock);
        }

        Task TakeAsync(NextStep next)
        {
            switch (next)
            {
                case NextStep.NextSale:
                    return shell.CheckoutAsync(SpaSample.Paying);
                case NextStep.OtherArea:
                    OpenCalendar(shell);
                    return Task.CompletedTask;
                default:
                    return PassAsync(main, TimeSpan.FromSeconds(1));
            }
        }
    }

    public enum NoCheckoutLock
    {
        OwnPc,
        Off,
        NoPin,
        Substitute,
    }

    [Theory]
    [InlineData(NoCheckoutLock.OwnPc)]
    [InlineData(NoCheckoutLock.Off)]
    [InlineData(NoCheckoutLock.NoPin)]
    [InlineData(NoCheckoutLock.Substitute)]
    public async Task Nach_dem_Kassieren_bleibt_die_App_sonst_offen(NoCheckoutLock reason)
    {
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi(withPin: reason != NoCheckoutLock.NoPin, onDevice: reason != NoCheckoutLock.OwnPc);
        if (reason == NoCheckoutLock.Off)
        {
            stub.On("GET /api/pos/settings", new PosSettingsDto(20m, false, LockAfterCheckout: false));
        }

        var main = new MainViewModel(stub.Client(new OfflineCache(new MemoryOfflineStore(), _time)), time: _time, theme: new ThemeController(new MemorySettingsStore()));
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        await shell.Pos.InitializeAsync(SpaSample.LocationId);
        if (reason == NoCheckoutLock.Substitute)
        {
            stub.Down = true;
            await shell.CheckConnectionCommand.ExecuteAsync(null);
        }

        await PayAsync(shell);
        Assert.Equal(reason == NoCheckoutLock.Substitute, shell.Pos.Receipt!.IsSubstitute);
        if (reason == NoCheckoutLock.Substitute)
        {
            // Mit Verbindung ließe sich wieder sperren; der Ersatzbeleg löst trotzdem nichts aus.
            stub.Down = false;
            await shell.CheckConnectionCommand.ExecuteAsync(null);
            Assert.False(shell.IsOffline);
        }

        await PassAsync(main, TimeSpan.FromSeconds(31));
        Assert.Null(main.Lock);
        OpenCalendar(shell);
        await main.TickAsync();
        Assert.Null(main.Lock);
        Assert.False(main.DialogHost.HasDialog);
        Assert.Null(shell.Toast);
    }

    [Fact]
    public async Task Kassa_Einstellungen_speichern_den_Schalter_und_die_Kassa_uebernimmt_ihn_ohne_Neuanmeldung()
    {
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi()
            .On("GET /api/auth/me", TestData.Owner() with { HasPin = true, PinLength = 4 })
            .OnJson("PUT /api/pos/settings", body =>
            {
                var input = JsonSerializer.Deserialize<PosSettingsInput>(body!, ApiClient.Json)!;
                return new PosSettingsDto(input.DiscountLimitPercent, true, input.CashDiscountPercent ?? 0, input.LockAfterCheckout!.Value);
            });
        var (main, shell) = await OpenAsync(stub, new MemorySettingsStore());
        await shell.Pos.InitializeAsync(SpaSample.LocationId);
        var settings = shell.AdminPage.PosSettings!;
        await settings.LoadAsync();
        Assert.Equal((true, false), (settings.LockAfterCheckout, settings.HasUnsavedChanges));

        settings.LockAfterCheckout = false;
        Assert.True(settings.HasUnsavedChanges);
        Assert.True(await settings.SaveChangesAsync());
        Assert.Equal((false, false), (settings.LockAfterCheckout, settings.HasUnsavedChanges));
        await PayAsync(shell);
        OpenCalendar(shell);
        await main.TickAsync();
        Assert.Null(main.Lock);

        settings.LockAfterCheckout = true;
        Assert.True(await settings.SaveChangesAsync());
        await PayAsync(shell);
        OpenCalendar(shell);
        await main.TickAsync();
        Assert.True(main.IsLocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Lesen_in_der_eingebetteten_Hilfe_zaehlt_als_Eingabe(bool inPanel)
    {
        var (main, shell) = await OpenAsync(Api(), new MemorySettingsStore());

        await PassAsync(main, TimeSpan.FromMinutes(4));
        (inPanel ? shell.Companion.HelpArea! : shell.Help).OnWebMessage("""{"type":"activity"}""");
        await PassAsync(main, TimeSpan.FromMinutes(4));
        Assert.Null(main.Lock);

        await PassAsync(main, TimeSpan.FromMinutes(1));
        Assert.True(main.IsLocked);
    }

    [Fact]
    public async Task Sperrt_bei_unbemerktem_Ausfall_erst_mit_Antwort_des_Servers_und_fragt_hoechstens_alle_30_Sekunden()
    {
        var stub = Api();
        var (main, _) = await OpenAsync(stub, Stored(5));
        var before = Checks();
        stub.Down = true;

        await PassAsync(main, TimeSpan.FromMinutes(5));
        for (var second = 0; second < 29; second++)
        {
            await PassAsync(main, TimeSpan.FromSeconds(1));
        }

        Assert.Equal((false, before + 1), (main.IsLocked, Checks()));
        await PassAsync(main, TimeSpan.FromSeconds(1));
        Assert.Equal((false, before + 2), (main.IsLocked, Checks()));

        stub.Down = false;
        await PassAsync(main, TimeSpan.FromSeconds(30));
        Assert.True(main.IsLocked);
        await UnlockAsync(main);

        // Wer während des Ausfalls weiterarbeitet, wird danach nicht mitten in der Arbeit gesperrt.
        stub.Down = true;
        await PassAsync(main, TimeSpan.FromMinutes(5));
        main.NoteActivity();
        stub.Down = false;
        await PassAsync(main, TimeSpan.FromSeconds(30));
        Assert.Null(main.Lock);

        int Checks() => stub.Requests.Count(r => r.EndsWith("/system/status", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nach_dem_Aufwachen_hebt_die_erste_Eingabe_die_abgelaufene_Zeit_nicht_auf(bool onDevice)
    {
        var stub = onDevice ? Api().OnDeviceCheck(QuickSwitchTests.Device, QuickSwitchTests.People) : Api();
        var (main, _) = await OpenAsync(stub, new MemorySettingsStore());

        _time.Now += TimeSpan.FromHours(2);
        main.NoteActivity();
        await main.TickAsync();

        Assert.Equal((!onDevice, onDevice), (main.IsLocked, main.Content is LoginViewModel));
    }

    /// <summary>„Bezahlen“ ist geklickt, der Server antwortet erst mit <c>Answer</c>.</summary>
    private static async Task<(Task Paying, TaskCompletionSource Answer)> StartPayingAsync(StubApi stub, ShellViewModel shell)
    {
        await shell.CheckoutAsync(SpaSample.Paying);
        shell.Pos.FillRestCommand.Execute(shell.Pos.Payments.First(p => p.Method == PaymentMethod.Cash));
        var answer = new TaskCompletionSource();
        stub.Hold($"POST /api/pos/bills/{SpaSample.BillId}/checkout", answer.Task);
        return (shell.Pos.PayCommand.ExecuteAsync(null), answer);
    }

    [Fact]
    public async Task Kommt_die_Zahlung_erst_nach_dem_Bereichswechsel_an_sperrt_der_naechste_Wechsel()
    {
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi();
        var (main, shell) = await OpenAsync(stub, new MemorySettingsStore());
        var (paying, answer) = await StartPayingAsync(stub, shell);
        OpenCalendar(shell);
        answer.SetResult();
        await paying;
        Assert.True(shell.Pos.HasReceipt, shell.Pos.Error);
        await main.TickAsync();
        Assert.Null(main.Lock);

        shell.SelectedPage = shell.Pages.First(p => p.Page == shell.Customers);
        await main.TickAsync();
        Assert.True(main.IsLocked);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Das_Kassieren_der_vorigen_Person_sperrt_die_naechste_nicht(bool atLock, bool lateAnswer)
    {
        const string QuickSwitch = "POST /api/auth/quick-switch";
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi();
        var (main, shell) = await OpenAsync(stub, new MemorySettingsStore());
        var (paying, answer) = await StartPayingAsync(stub, shell);
        if (!lateAnswer)
        {
            answer.SetResult();
            await paying;
        }

        LoginViewModel login;
        if (atLock)
        {
            shell.LockCommand.Execute(null);
            main.Lock!.ChooseOtherCommand.Execute(null);
            login = main.Lock.People!;
            await (login.LoadQuickSwitchCommand.ExecutionTask ?? Task.CompletedTask);
        }
        else
        {
            await shell.SignOutCommand.ExecuteAsync(null);
            login = Assert.IsType<LoginViewModel>(main.Content);
        }

        var next = TestData.Reception() with { Id = "u2", DisplayName = "Nina Kovač", HasPin = true, PinLength = 4 };
        stub.OnSignIn(QuickSwitch, next).On("GET /api/auth/me", next);
        login.ChoosePersonCommand.Execute(login.People.Single(p => p.Name == next.DisplayName));
        login.PinEntry.Pin = "1234";
        await login.QuickSwitchCommand.ExecuteAsync(null);
        Assert.NotSame(shell, Assert.IsType<ShellViewModel>(main.Content));
        if (lateAnswer)
        {
            answer.SetResult();
            await paying;
        }

        await PassAsync(main, TimeSpan.FromSeconds(31));
        Assert.Null(main.Lock);
    }

    [Theory]
    [InlineData(NextStep.Nothing)]
    [InlineData(NextStep.OtherArea)]
    [InlineData(NextStep.NextSale)]
    public async Task Storno_des_eben_bezahlten_Belegs_zeigt_den_Stornobeleg_und_sperrt_erst_beim_naechsten_Schritt(NextStep step)
    {
        _time.Now = SpaSample.At(11, 40);
        var stub = PosApi();
        var (main, shell) = await OpenAsync(stub, new MemorySettingsStore());
        await PayAsync(shell);
        var paid = shell.Pos.Receipt!.Receipt;
        var voided = paid with { Id = Guid.NewGuid() };
        var list = $"GET /api/pos/registers/{SpaSample.Register.Id}/receipts?date={DateOnly.FromDateTime(_time.Now.Date):yyyy-MM-dd}";
        stub.On(list, new List<ReceiptDto> { paid });
        await shell.Pos.LoadReceiptsAsync(paid.Id);
        stub.On(list, new List<ReceiptDto> { voided, paid }).On($"POST /api/pos/receipts/{paid.Id}/void", voided);
        shell.Pos.VoidReasonInput = "Falsche Zahlungsart";
        await shell.Pos.VoidReceiptCommand.ExecuteAsync(null);
        await main.TickAsync();
        Assert.Null(main.Lock);
        Assert.Equal((voided.Id, false), (shell.Pos.SelectedReceiptItem?.Receipt.Id, shell.Pos.HasReceipt));

        switch (step)
        {
            case NextStep.OtherArea:
                OpenCalendar(shell);
                break;
            case NextStep.NextSale:
                await shell.CheckoutAsync(SpaSample.Paying);
                break;
            default:
                _time.Now += TimeSpan.FromSeconds(30);
                break;
        }

        await main.TickAsync();
        Assert.True(main.IsLocked);
    }
}
