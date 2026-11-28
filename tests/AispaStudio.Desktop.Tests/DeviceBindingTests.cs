using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

public sealed class DeviceBindingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly SharedDeviceDto NewDevice = QuickSwitchTests.Device with { IdleMinutes = 2 };
    private static readonly SharedDeviceInput Registration = new(NewDevice.Name, NewDevice.LocationId, NewDevice.IdleMinutes);

    private sealed class DeviceStore : ISessionStore
    {
        public string? Cookie { get; private set; }
        public Action? BeforeLoad { get; set; }
        public Action? BeforeSave { get; set; }
        public string? Load()
        {
            BeforeLoad?.Invoke();
            return Cookie;
        }

        public void Save(string cookie)
        {
            BeforeSave?.Invoke();
            Cookie = cookie;
        }

        public void Clear() => Cookie = null;
    }

    private sealed class PreparedStore : IOfflineStore
    {
        private readonly MemoryOfflineStore _store = new();
        public Action? BeforeLoad { get; set; }
        public Action<OfflineState>? BeforeSave { get; set; }
        public Action<OfflineState>? AfterSave { get; set; }
        public OfflineState Load()
        {
            BeforeLoad?.Invoke();
            return _store.Load();
        }

        public void Clear() => _store.Clear();

        public void Save(OfflineState state)
        {
            BeforeSave?.Invoke(state);
            _store.Save(state);
            AfterSave?.Invoke(state);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrierung_merkt_sich_die_Absicht_vor_Versand_und_uebernimmt_die_Antwort_vor_Speicherung(bool failCookie)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var address = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/");
        var person = new MemorySessionStore();
        person.Save("current-user");
        var cookie = new DeviceStore();
        var disk = new MemoryOfflineStore();
        var api = new ApiClient(address, person, offline: new OfflineCache(disk), deviceStore: cookie);
        var savedCookie = false;
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var maySend = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // A fresh empty GET establishes the initial live state so the pre-send transition can be awaited.
        var observe = api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct);
        using (var get = await listener.AcceptTcpClientAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Ct))
        {
            await SessionBoundaryTests.ReadHeadersAsync(get);
            await SessionBoundaryTests.RespondAsync(get, JsonSerializer.Serialize(new QuickSwitchState(null, []), ApiClient.Json), null);
        }

        Assert.True((await observe).Ok);
        api.DeviceAccessChanged += async access =>
        {
            if (!access.IsConfirmed)
            {
                ready.SetResult();
                await maySend.Task.WaitAsync(Ct);
            }
        };
        cookie.BeforeSave = () =>
        {
            Assert.Equal(NewDevice, api.DeviceAccess.Device);
            Assert.False(api.HasConfirmedOfflineDeviceState);
            savedCookie = true;
            if (failCookie)
            {
                throw new IOException("Das Gerätekennzeichen ist nicht schreibbar.");
            }
        };
        var registration = api.RegisterDeviceAsync(Registration, Ct);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5), Ct);
        Assert.Equal(DeviceBindingKind.Registering, disk.Load().DeviceBinding?.Kind);
        Assert.False(listener.Pending());
        maySend.SetResult();
        using (var post = await listener.AcceptTcpClientAsync(Ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), Ct))
        {
            await SessionBoundaryTests.ReadHeadersAsync(post);
            await SessionBoundaryTests.RespondAsync(post, JsonSerializer.Serialize(NewDevice, ApiClient.Json), "aispa.device=new-device; Path=/");
        }

        if (failCookie)
        {
            await Assert.ThrowsAsync<IOException>(() => registration);
        }
        else
        {
            Assert.True((await registration).Ok);
        }

        Assert.True(savedCookie);
        Assert.Equal(NewDevice, api.DeviceAccess.Device);
        var reopened = new ApiClient(address, person, offline: new OfflineCache(disk), deviceStore: cookie);
        Assert.Equal(!failCookie, reopened.HasConfirmedOfflineDeviceState);
        Assert.Equal(failCookie ? DeviceBindingKind.Registering : DeviceBindingKind.Registered, disk.Load().DeviceBinding?.Kind);
        Assert.Equal(failCookie ? null : NewDevice, reopened.DeviceAccess.Device);
    }

    [Fact]
    public async Task Fehlgeschlagene_Vorbereitung_erhaelt_nachgewiesenen_Vorzustand_und_sendet_keine_Aenderung()
    {
        var disk = new PreparedStore();
        var server = new StubApi().On("GET /api/auth/quick-switch", new QuickSwitchState(null, []));
        var api = server.Client(new OfflineCache(disk));
        Assert.True((await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        var prior = disk.Load().DeviceBinding;
        disk.BeforeSave = _ => throw new IOException("Vorbereitung nicht schreibbar.");

        await Assert.ThrowsAsync<IOException>(() => api.RegisterDeviceAsync(Registration, Ct));

        Assert.Equal(prior, disk.Load().DeviceBinding);
        Assert.True(api.HasConfirmedOfflineDeviceState);
        Assert.True(api.DeviceAccess.IsConfirmed);
        Assert.Equal("GET /api/auth/quick-switch", Assert.Single(server.Calls).Route);
    }

    [Fact]
    public async Task Bestaetigter_Endzustand_bleibt_nach_nachgelagertem_Speicherfehler_gueltig()
    {
        var disk = new PreparedStore();
        var server = new StubApi().On("DELETE /api/auth/shared-device", null, HttpStatusCode.NoContent);
        var api = server.Client(new OfflineCache(disk));
        var reported = new List<Exception>();
        api.LocalStateFailed += reported.Add;
        var cleanupFailure = new IOException("Nachgelagerter Bereinigungsfehler.");
        disk.AfterSave = state =>
        {
            if (state.DeviceBinding?.Kind == DeviceBindingKind.NoDevice)
            {
                throw cleanupFailure;
            }
        };

        Assert.True((await api.RevokeDeviceAsync(Ct)).Ok);

        Assert.True(api.HasConfirmedOfflineDeviceState);
        Assert.Equal(DeviceBindingKind.NoDevice, disk.Load().DeviceBinding?.Kind);
        Assert.Same(cleanupFailure, Assert.Single(reported));
    }

    [Fact]
    public async Task Frische_Bestaetigung_des_neuen_Kennzeichens_schliesst_eine_offene_Registrierung_ab()
    {
        var address = new Uri("http://localhost");
        var disk = new PreparedStore();
        var cookie = new MemorySessionStore();
        var person = new MemorySessionStore();
        using var server = new StubApi().OnDeviceRegistration(NewDevice)
            .On("GET /api/auth/quick-switch", new QuickSwitchState(NewDevice, []));
        var api = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        disk.BeforeSave = state =>
        {
            if (state.DeviceBinding?.Kind == DeviceBindingKind.Registered)
            {
                throw new IOException("Die Gerätebestätigung ist noch nicht schreibbar.");
            }
        };

        await Assert.ThrowsAsync<IOException>(() => api.RegisterDeviceAsync(Registration, Ct));
        Assert.Equal(NewDevice, api.DeviceAccess.Device);
        Assert.Equal(DeviceBindingKind.Registering, disk.Load().DeviceBinding?.Kind);
        Assert.NotNull(cookie.Load());

        disk.BeforeSave = null;
        var restarted = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.False(restarted.HasConfirmedOfflineDeviceState);
        Assert.True((await restarted.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        Assert.True(restarted.HasConfirmedOfflineDeviceState);
        Assert.Equal(DeviceBindingKind.Registered, disk.Load().DeviceBinding?.Kind);
    }

    [Fact]
    public async Task Bestaetigter_Widerruf_bleibt_live_wenn_die_lokale_Endbestaetigung_scheitert()
    {
        var address = new Uri("http://localhost");
        var disk = new PreparedStore();
        var cookie = new MemorySessionStore();
        cookie.Save("registered-device");
        var person = new MemorySessionStore();
        using var server = new StubApi().On("DELETE /api/auth/shared-device", null, HttpStatusCode.NoContent)
            .On("GET /api/auth/quick-switch", new QuickSwitchState(NewDevice, []));
        var api = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.True((await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        disk.BeforeSave = state =>
        {
            if (state.DeviceBinding?.Kind == DeviceBindingKind.NoDevice)
            {
                throw new IOException("Die Bestätigung des Widerrufs ist noch nicht schreibbar.");
            }
        };

        await Assert.ThrowsAsync<IOException>(() => api.RevokeDeviceAsync(Ct));

        Assert.Equal(new WorkstationDeviceAccess(true, null), api.DeviceAccess);
        Assert.Null(cookie.Load());
        Assert.Equal(DeviceBindingKind.Revoking, disk.Load().DeviceBinding?.Kind);
        var reopened = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.False(reopened.HasConfirmedOfflineDeviceState);
    }

    [Fact]
    public async Task Verlorene_Registrierungsantwort_bleibt_offen_bis_ein_neues_Kennzeichen_bestaetigt_ist()
    {
        var address = new Uri("http://localhost");
        var disk = new MemoryOfflineStore();
        var cookie = new MemorySessionStore();
        cookie.Save("previous-device");
        var person = new MemorySessionStore();
        const string RegisterRoute = "POST /api/auth/shared-device";
        using var server = new StubApi().OnDeviceRegistration(NewDevice)
            .Hold(RegisterRoute, Task.FromException(new HttpRequestException("Die Antwort ging verloren.")))
            .On("GET /api/auth/quick-switch", new QuickSwitchState(null, []));
        var api = new ApiClient(address, person, server, new OfflineCache(disk), cookie);

        Assert.False((await api.RegisterDeviceAsync(Registration, Ct)).Ok);
        Assert.Equal(DeviceBindingKind.Registering, disk.Load().DeviceBinding?.Kind);
        var reopened = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.False((await reopened.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        Assert.False(reopened.DeviceAccess.IsConfirmed);

        server.Hold(RegisterRoute, Task.CompletedTask);
        Assert.True((await reopened.RegisterDeviceAsync(Registration, Ct)).Ok);
        Assert.Equal(NewDevice, reopened.DeviceAccess.Device);
        Assert.Equal(DeviceBindingKind.Registered, disk.Load().DeviceBinding?.Kind);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Geraeteantwort_eines_frueheren_GET_veraendert_die_neue_Registrierung_nicht(bool oldDevicePresent)
    {
        var address = new Uri("http://localhost");
        var disk = new MemoryOfflineStore();
        var cookie = new MemorySessionStore();
        cookie.Save("previous-device");
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        const string ReadRoute = "GET /api/auth/quick-switch";
        using var server = new StubApi().OnDeviceRegistration(NewDevice)
            .On(ReadRoute, new QuickSwitchState(oldDevicePresent ? QuickSwitchTests.Device : null, []))
            .Hold(ReadRoute, gate.Task);
        var api = new ApiClient(address, new MemorySessionStore(), server, new OfflineCache(disk), cookie);
        var previous = api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct);
        try
        {
            Assert.True((await api.RegisterDeviceAsync(Registration, Ct)).Ok);
        }
        finally
        {
            gate.TrySetResult();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await previous).Status);
        Assert.Equal(NewDevice, api.DeviceAccess.Device);
        Assert.Equal(NewDevice, disk.Load().DeviceBinding?.Device);
    }

    [Theory]
    [InlineData(DeviceBindingKind.Registering)]
    [InlineData(DeviceBindingKind.Registered)]
    public async Task Ohne_lokalen_Nachweis_bleibt_der_Zugriff_bis_zur_erneuten_Pruefung_eingeschraenkt(DeviceBindingKind failedRead)
    {
        var address = new Uri("http://localhost");
        var disk = new PreparedStore();
        var cookie = new MemorySessionStore();
        var person = new MemorySessionStore();
        using var server = new StubApi().OnDeviceRegistration(NewDevice);
        var api = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        disk.AfterSave = state =>
        {
            if (state.DeviceBinding?.Kind == failedRead)
            {
                disk.BeforeLoad = () => throw new IOException("Der geschriebene Zustand ist kurzzeitig nicht lesbar.");
            }
        };

        await Assert.ThrowsAsync<IOException>(() => api.RegisterDeviceAsync(Registration, Ct));

        var maySend = failedRead == DeviceBindingKind.Registered;
        Assert.Equal(maySend ? 1 : 0, server.Calls.Count);
        Assert.Equal(maySend, api.DeviceAccess.IsConfirmed);
        Assert.False(api.HasConfirmedOfflineDeviceState);
        disk.BeforeLoad = null;
        Assert.Equal(failedRead, disk.Load().DeviceBinding?.Kind);
        var reopened = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.Equal(maySend, reopened.HasConfirmedOfflineDeviceState);
    }

    [Fact]
    public async Task Lesefehler_beim_Start_bewahrt_Geraetevorgang_und_Warteschlange_bis_zur_Erholung()
    {
        var address = new Uri("http://localhost");
        var disk = new PreparedStore();
        var pending = new PendingChange(Guid.NewGuid(), "api/locations/test/appointments", "{}", "Termin", DateTimeOffset.UtcNow, null);
        var receipt = new PendingChange(Guid.NewGuid(), "api/pos/registers/test/receipts", "{}", "Beleg", DateTimeOffset.UtcNow, null);
        var failed = new FailedChange(Guid.NewGuid(), "Eintrag", "Abgelehnt", DateTimeOffset.UtcNow);
        var marker = new DeviceBindingState(address.AbsoluteUri + "|", Guid.NewGuid(), DeviceBindingKind.Registering, null, null);
        var original = OfflineState.Empty() with { DeviceBinding = marker };
        original.Pending.AddRange([pending, receipt]);
        original.Failed.Add(failed);
        disk.Save(original);
        disk.BeforeLoad = () => throw new IOException("Die Datei ist vorübergehend nicht lesbar.");
        var writes = 0;
        disk.AfterSave = _ => writes++;
        using var server = new StubApi().On("GET /api/auth/me", TestData.Reception());
        var offline = new OfflineCache(disk);
        var api = new ApiClient(address, new MemorySessionStore(), server, offline);

        Assert.True((await api.GetAsync<CurrentUser>("api/auth/me", Ct)).Ok);
        offline.Flush();
        Assert.Throws<IOException>(() => offline.Clear());
        await Assert.ThrowsAsync<IOException>(() => api.RegisterDeviceAsync(Registration, Ct));
        Assert.Equal(0, writes);
        Assert.Equal("GET /api/auth/me", Assert.Single(server.Calls).Route);

        disk.BeforeLoad = null;
        Assert.Equal(new[] { pending.Id, receipt.Id }, offline.Pending.Select(change => change.Id));
        Assert.Equal(failed.Id, Assert.Single(offline.Failed).Id);
        Assert.True(api.HasUnresolvedDeviceChange);
        Assert.True((await api.GetAsync<CurrentUser>("api/auth/me", Ct)).Ok);
        offline.Flush();

        var preserved = disk.Load();
        Assert.Equal(marker, preserved.DeviceBinding);
        Assert.Equal(new[] { pending.Id, receipt.Id }, preserved.Pending.Select(change => change.Id));
        Assert.Equal(failed.Id, Assert.Single(preserved.Failed).Id);
        Assert.Contains("api/auth/me", preserved.Responses.Keys);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"people\":[]}")]
    [InlineData("{\"device\":null}")]
    [InlineData("{\"device\":null,\"people\":null}")]
    [InlineData("{\"device\":null,\"people\":[{\"userId\":\"team\",\"displayName\":\"Team\",\"role\":\"Reception\"}]}")]
    public async Task Unvollstaendige_Geraeteantwort_bewahrt_die_bestaetigte_Vorgabe(string json)
    {
        var disk = new MemoryOfflineStore();
        var cookie = new MemorySessionStore();
        cookie.Save("current-device");
        const string ReadRoute = "GET /api/auth/quick-switch";
        using var server = new StubApi().On(ReadRoute, new QuickSwitchState(NewDevice, []));
        var api = new ApiClient(new Uri("http://localhost"), new MemorySessionStore(), server, new OfflineCache(disk), cookie);
        Assert.True((await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        var preserved = disk.Load().DeviceBinding;
        server.OnBytes(ReadRoute, System.Text.Encoding.UTF8.GetBytes(json));

        var incomplete = await api.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct);

        Assert.Equal(HttpStatusCode.BadGateway, incomplete.Status);
        Assert.Equal(NewDevice, api.DeviceAccess.Device);
        Assert.Equal(preserved, disk.Load().DeviceBinding);
        Assert.True(api.HasConfirmedOfflineDeviceState);
    }

    [Fact]
    public async Task Uebergaenglich_unlesbares_Kennzeichen_wird_vor_einer_neuen_Geraeteabfrage_wieder_geladen()
    {
        var address = new Uri("http://localhost");
        var disk = new MemoryOfflineStore();
        var cookie = new DeviceStore();
        cookie.Save("current-device");
        var person = new MemorySessionStore();
        const string ReadRoute = "GET /api/auth/quick-switch";
        using var server = new StubApi().On(ReadRoute, new QuickSwitchState(NewDevice, []));
        var previous = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        Assert.True((await previous.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        var marker = disk.Load().DeviceBinding;
        var firstRead = true;
        cookie.BeforeLoad = () =>
        {
            if (firstRead)
            {
                firstRead = false;
                throw new IOException("Das Kennzeichen ist vorübergehend nicht lesbar.");
            }
        };
        var reopened = new ApiClient(address, person, server, new OfflineCache(disk), cookie);
        server.On(ReadRoute, new QuickSwitchState(null, []));

        Assert.False((await reopened.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        Assert.False(reopened.DeviceAccess.IsConfirmed);
        Assert.Equal(marker, disk.Load().DeviceBinding);

        server.On(ReadRoute, new QuickSwitchState(NewDevice, []));
        Assert.True((await reopened.GetAsync<QuickSwitchState>("api/auth/quick-switch", Ct)).Ok);
        Assert.Equal(NewDevice, reopened.DeviceAccess.Device);
        Assert.Equal(marker, disk.Load().DeviceBinding);
    }

    [Fact]
    public async Task Einzelplatz_speichert_die_Geraetebindung_ohne_persoenlichen_Offlinebestand()
    {
        var address = new Uri("http://localhost");
        var disk = new MemoryOfflineStore();
        var cookie = new MemorySessionStore();
        var person = new MemorySessionStore();
        using var server = new StubApi().OnDeviceRegistration(NewDevice).On("GET /api/auth/me", TestData.Reception());
        var api = new ApiClient(address, person, server, deviceStore: cookie, deviceMetadata: new OfflineCache(disk));

        Assert.True((await api.RegisterDeviceAsync(Registration, Ct)).Ok);
        Assert.True((await api.GetAsync<CurrentUser>("api/auth/me", Ct)).Ok);

        Assert.Null(api.Offline);
        Assert.Equal(DeviceBindingKind.Registered, disk.Load().DeviceBinding?.Kind);
        Assert.Empty(disk.Load().Responses);
    }
}
