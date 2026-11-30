using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.Tests;

public sealed partial class ViewTests
{
    private const string DeviceRegistrationRoute = "POST /api/auth/shared-device";

    private sealed class RecoveryCookieStore(string original) : ISessionStore
    {
        private string? _cookie = original;

        public string? Load() => _cookie;
        public void Save(string cookie) => throw new IOException("Gerätecookie kann nicht gespeichert werden.");
        public void Clear() => _cookie = null;
    }

    [Fact]
    public Task Geraeteneuanmeldung_sperrt_vor_Versand_und_neue_Leerlauffrist_gilt_trotz_Speicherfehler() => Session.Dispatch(async () =>
    {
        var time = new StoppedTime();
        var user = TestData.Owner() with { Rights = [AccessRight.ManageStaff] };
        var offline = new MemoryOfflineStore();
        var cache = new OfflineCache(offline, time) { Tenant = user.Access!.TenantId };
        var session = new MemorySessionStore();
        session.Save("test-session");
        var cookies = new RecoveryCookieStore("test-device");
        var previous = QuickSwitchTests.Device with { IdleMinutes = 60 };
        var replacement = previous with { Id = Guid.NewGuid(), IdleMinutes = 2 };
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
        var ct = TestContext.Current.CancellationToken;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestStarted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var connected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var main = new MainViewModel(new ApiClient(address, session, offline: cache, deviceStore: cookies), time: time)
        { ProbeWindow = TimeSpan.Zero, StartupWindow = TimeSpan.Zero };
        using var idlePeer = new TcpClient();
        var server = ServeAsync();
        try
        {
            // Eine bereits verbundene Gegenstelle ohne Anfrage darf die übrigen HTTP-Verbindungen nicht aufhalten.
            await idlePeer.ConnectAsync(IPAddress.Loopback, address.Port, ct);
            await connected.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            await main.StartAsync();
            var shell = Assert.IsType<ShellViewModel>(main.Content);
            Assert.Equal(previous, main.Device);
            Assert.True(main.CanShowContent);
            await shell.Devices.InitializeAsync();
            shell.Devices.DeviceIdleMinutes = 2;
            time.Advance(TimeSpan.FromSeconds(90));
            var changing = shell.Devices.RegisterDeviceCommand.ExecuteAsync(null);
            var headers = await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.Contains("aispa.device=test-device", headers, StringComparison.Ordinal);
            Assert.False(main.CanShowContent);
            response.SetResult();
            await changing.WaitAsync(TimeSpan.FromSeconds(5), ct);

            Assert.Equal(replacement, main.Device);
            Assert.Same(shell, main.Content);
            Assert.True(main.CanShowContent);
            Assert.Equal("test-device", cookies.Load());
            Assert.Equal("test-session", session.Load());
            Assert.Contains("lokalen Speicher", shell.Devices.DeviceError, StringComparison.Ordinal);

            using var offlineApi = new StubApi { Down = true };
            var reopened = new ApiClient(address, session, offlineApi, new OfflineCache(offline, time), cookies);
            var restarted = new MainViewModel(reopened, time: time) { ProbeWindow = TimeSpan.Zero };
            await restarted.StartAsync();
            Assert.False(restarted.CanShowContent);
            Assert.True(restarted.IsDeviceAccessBlocked);

            time.Advance(TimeSpan.FromSeconds(90));
            await main.TickAsync();
            Assert.False(main.IsSignedIn);
            Assert.Null(session.Load());
            return true;
        }
        finally
        {
            idlePeer.Close();
            response.TrySetResult();
            await stop.CancelAsync();
            await server;
        }

        async Task ServeAsync()
        {
            var requests = new List<Task>();
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var connection = await listener.AcceptTcpClientAsync(stop.Token).ConfigureAwait(false);
                    requests.Add(ServeConnectionAsync(connection));
                    connected.TrySetResult();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }

            await Task.WhenAll(requests).ConfigureAwait(false);
        }

        async Task ServeConnectionAsync(TcpClient connection)
        {
            using (connection)
            {
                var headers = await SessionBoundaryTests.ReadHeadersAsync(connection).ConfigureAwait(false);
                var request = headers.Split('\n')[0].Split(' ');
                if (request.Length < 2)
                {
                    return;
                }
                if (request[0] == "POST" && request[1] == "/api/v1/auth/shared-device")
                {
                    requestStarted.TrySetResult(headers);
                    await response.Task.ConfigureAwait(false);
                    await SessionBoundaryTests.RespondAsync(connection, JsonSerializer.Serialize(replacement, ApiClient.Json),
                        "aispa.device=replacement-device; Path=/").ConfigureAwait(false);
                    return;
                }

                object? body = request[1] switch
                {
                    "/api/v1/system/status" => new SystemStatus("1", "Production", time.GetUtcNow()),
                    "/api/v1/auth/me" => user,
                    "/api/v1/auth/quick-switch" => new QuickSwitchState(
                        headers.Contains("aispa.device=replacement-device", StringComparison.Ordinal) ? replacement : previous, []),
                    "/api/v1/locations" => new[] { TestData.Location },
                    _ => null,
                };
                await SessionBoundaryTests.RespondAsync(connection, body is null ? "" : JsonSerializer.Serialize(body, ApiClient.Json), null)
                    .ConfigureAwait(false);
            }
        }
    }, CancellationToken.None);

    [Fact]
    public Task Spaete_Geraetebestaetigung_erlaubt_regulaere_Anmeldung_und_holt_die_alte_Person_nicht_zurueck() => Session.Dispatch(async () =>
    {
        var user = TestData.Owner();
        var nextUser = TestData.Reception();
        var previous = QuickSwitchTests.Device;
        var replacement = previous with { Id = Guid.NewGuid() };
        var session = new MemorySessionStore();
        session.Save("test-session");
        var cookies = new MemorySessionStore();
        cookies.Save("test-device");
        var response = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stub = Api()
            .On("GET /api/auth/me", user)
            .On("GET /api/locations", new[] { TestData.Location })
            .On("POST /api/auth/logout", null, HttpStatusCode.NoContent)
            .OnSignIn("POST /api/auth/device-code/redeem", nextUser)
            .OnDeviceCheck(previous, QuickSwitchTests.People)
            .OnDeviceRegistration(replacement)
            .Hold(DeviceRegistrationRoute, response.Task);
        var main = new MainViewModel(stub.Client(new OfflineCache(new MemoryOfflineStore()), session, cookies));
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        await PumpUntil(() => shell.Devices.DeviceLocation is not null);
        var changing = shell.Devices.RegisterDeviceCommand.ExecuteAsync(null);
        try
        {
            await PumpUntil(() => stub.Calls.Any(c => c.Route == DeviceRegistrationRoute));
            var signingOut = shell.SignOutCommand.ExecuteAsync(null);
            Assert.Null(main.Content);
            Assert.Null(main.User);
            stub.OnDeviceCheck(replacement, QuickSwitchTests.People);
            response.SetResult();
            await Task.WhenAll(changing, signingOut).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        finally
        {
            response.TrySetResult();
        }

        Assert.False(main.IsDeviceAccessBlocked);
        Assert.Null(main.User);
        var login = Assert.IsType<LoginViewModel>(main.Content);
        Assert.False(login.IsDeviceRecovery);
        login.RequestCodeCommand.Execute(null);
        login.Code = "ABCD1234";
        await login.SignInCommand.ExecuteAsync(null);
        Assert.Equal(nextUser.Id, main.User?.Id);
        Assert.NotSame(shell, Assert.IsType<ShellViewModel>(main.Content));
        return true;
    }, CancellationToken.None);

    [Theory]
    [InlineData(true, 1100)]
    [InlineData(true, 1440)]
    [InlineData(false, 1100)]
    public Task Gesperrter_Empfang_ist_nur_nach_berechtigter_Online_Neuanmeldung_offen(bool authorized, int width) => Session.Dispatch(async () =>
    {
        var user = authorized ? TestData.Owner() : TestData.Reception();
        var time = new StoppedTime();
        var cache = new OfflineCache(new MemoryOfflineStore(), time) { Tenant = user.Access!.TenantId };
        cache.Put("api/auth/me", JsonSerializer.Serialize(user, ApiClient.Json));
        cache.Flush();
        var session = new MemorySessionStore();
        session.Save("test-session");
        var devices = new MemorySessionStore();
        devices.Save("test-device");
        var device = QuickSwitchTests.Device with { IdleMinutes = 2 };
        var stub = Api()
            .On("GET /api/locations", new[] { TestData.Location })
            .On("POST /api/auth/logout", null, HttpStatusCode.NoContent)
            .OnSignIn("POST /api/auth/device-code/redeem", user)
            .OnDeviceRegistration(device)
            .OnDeviceCheck(device, QuickSwitchTests.People);
        stub.Down = true;
        var main = new MainViewModel(stub.Client(cache, session, devices), time: time) { ProbeWindow = TimeSpan.Zero };
        var window = new MainWindow { DataContext = main, Width = width, Height = 680 };
        window.Show();
        try
        {
            await main.StartAsync();
            await Pump();
            Assert.False(main.CanShowContent);
            Assert.Null(main.User);
            var recovery = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "DeviceRecoveryLogin");
            Assert.True(recovery.IsEffectivelyVisible);
            Assert.True(recovery.Bounds.Width >= 24 && recovery.Bounds.Height >= 24);
            stub.Down = false;
            await Assert.IsAssignableFrom<IAsyncRelayCommand>(recovery.Command).ExecuteAsync(null);
            var login = Assert.IsType<LoginViewModel>(main.Content);
            Assert.True(login.ShowCodeForm);
            Assert.Empty(login.People);
            Assert.False(login.QuickSwitchCommand.CanExecute(null));
            login.Code = "ABCD1234";
            var signingIn = login.SignInCommand.ExecuteAsync(null);
            if (!authorized)
            {
                await signingIn;
                Assert.False(main.CanShowContent);
                Assert.False(main.DialogHost.HasDialog);
                Assert.DoesNotContain(stub.Calls, c => c.Route == DeviceRegistrationRoute);
                Assert.Null(session.Load());
                return true;
            }

            await PumpUntil(() => main.DialogHost.HasDialog);
            Assert.False(main.IsSignedIn);
            Assert.DoesNotContain(stub.Calls, c => c.Route == DeviceRegistrationRoute);
            var dialog = Assert.IsType<DeviceRecoveryDialogViewModel>(main.DialogHost.Current);
            await Pump();
            var name = window.GetVisualDescendants().OfType<TextBox>().Single(box => box.Name == "RecoveryDeviceName");
            Assert.True(name.IsEffectivelyVisible);
            Assert.True(name.Bounds.Width >= 24 && name.Bounds.Height >= 24);
            dialog.Location = Assert.Single(dialog.Locations);
            dialog.IdleMinutes = 2;
            await dialog.RegisterCommand.ExecuteAsync(null);
            await signingIn;

            Assert.IsType<ShellViewModel>(main.Content);
            Assert.True(main.CanShowContent);
            Assert.Equal(device, main.Device);
            Assert.Single(stub.Calls, c => c.Route == DeviceRegistrationRoute);
            return true;
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
