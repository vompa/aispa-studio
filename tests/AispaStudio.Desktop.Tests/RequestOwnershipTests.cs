using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.Tests;

public sealed class RequestOwnershipTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string, bool, bool> Requests
    {
        get
        {
            var cases = new TheoryData<string, bool, bool>();
            foreach (var path in new[] { "api/appointments", "api/customers", "api/area-visits", "api/appointment-groups" })
            {
                cases.Add(path, true, true);
                cases.Add(path, true, false);
                cases.Add(path, false, false);
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Requests))]
    public async Task Beim_Senden_bestimmter_Betrieb_behaelt_die_Vormerkung(string path, bool known, bool logout)
    {
        var origin = Guid.NewGuid();
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store) { Tenant = known ? origin : null, User = new OfflineUser("anna", "Anna") };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = new StubApi().Hold("POST /" + path, release.Task);
        var api = server.Client(cache);
        var id = Guid.NewGuid();
        var send = SubmitAsync(api, path, id);
        Assert.Contains(server.Calls, call => call.Route == "POST /" + path);
        if (logout)
        {
            await api.SignOutAsync(Ct);
        }

        if (!logout)
        {
            cache.Tenant = Guid.NewGuid();
            cache.User = new OfflineUser("ben", "Ben");
        }

        release.SetException(new HttpRequestException("Test: offline"));
        var (queued, hasPreview) = await send;
        Assert.Equal(known, queued);
        Assert.False(hasPreview);
        if (logout)
        {
            cache.Tenant = Guid.NewGuid();
        }
        Assert.Empty(cache.Pending);
        Assert.Null(cache.Get($"api/customers/{id}"));
        cache.Tenant = origin;
        if (known)
        {
            var saved = Assert.Single(store.Load().Pending);
            Assert.Equal(origin, saved.TenantId);
            Assert.Equal("anna", saved.UserId);
            Assert.Equal(path, saved.Path);
            Assert.Single(cache.Pending);
        }
        else
        {
            Assert.Empty(store.Load().Pending);
        }
    }

    private static async Task<(bool Queued, bool HasPreview)> SubmitAsync(ApiClient api, string path, Guid id)
    {
        var visit = TestData.Appointment(10, TestData.Anna) with { Id = id };
        return path switch
        {
            "api/customers" => State(await api.CreateCustomerAsync(new("Test", "Gast", null, null, null, null, id), Ct)),
            "api/appointments" => State(await api.PostOrQueueAsync(path, new { Id = id }, "Test", visit, ct: Ct)),
            "api/area-visits" => State(await api.BookAreaVisitAsync(new(TestData.LocationId, TestData.Room.Id, visit.CustomerId, visit.Start, visit.End, ClientId: id), "Test", "Test", Ct)),
            "api/appointment-groups" => State(await api.BookGroupAsync(new(TestData.LocationId, visit.Start, [], ClientId: id), "Test", Ct)),
            _ => throw new ArgumentOutOfRangeException(nameof(path)),
        };

        static (bool, bool) State<T>(ApiResult<T> result) => (result.Queued, result.Value is not null);
    }

    [Fact]
    public async Task Ohne_Betrieb_startet_kein_Abgleich()
    {
        var cache = new OfflineCache(new MemoryOfflineStore()) { Tenant = Guid.NewGuid() };
        cache.Enqueue(new(Guid.NewGuid(), "api/customers", "{}", "Test", TestData.At(9), null));
        cache.Tenant = null;
        var stub = new StubApi().On("POST /api/customers", new { });
        Assert.Equal(0, await stub.Client(cache).SyncAsync(Ct));
        Assert.Empty(stub.Calls);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Unterbrochener_Abgleich_behaelt_Zuordnung_und_bestaetigte_Version(bool logout, bool foreignChange)
    {
        var origin = Guid.NewGuid();
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store) { Tenant = origin };
        var stub = new StubApi { Down = true };
        var api = stub.Client(cache);
        var seen = TestData.Appointment(10, TestData.Anna) with { Version = 7 };
        var path = $"api/appointments/{seen.Id}/move";
        foreach (var hour in new[] { 11, 12 })
        {
            var move = new MoveAppointmentRequest(TestData.At(hour), null, null, null, seen.Version);
            Assert.True((await api.PostOrQueueAsync(path, move, "Test", seen with { Start = move.Start }, ct: Ct)).Queued);
        }

        var nextId = cache.Pending[1].Id;
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        stub.Down = false;
        stub.On("POST /" + path, seen with { Version = 8 }).Hold("POST /" + path, hold.Task);
        var events = new List<AppointmentDto>();
        api.Synced += events.Add;
        var sync = api.SyncAsync(Ct);
        Assert.Single(stub.Calls, call => call.Route == "POST /" + path);
        if (logout)
        {
            await api.SignOutAsync(Ct);
        }

        cache.Tenant = Guid.NewGuid();
        hold.SetResult();
        Assert.Equal(1, await sync);
        Assert.Empty(events);
        Assert.Empty(cache.Pending);
        Assert.Empty(cache.Failed);
        Assert.Single(stub.Calls, call => call.Route == "POST /" + path);
        var remaining = Assert.Single(store.Load().Pending);
        Assert.Equal(nextId, remaining.Id);
        Assert.Equal(8u, JsonSerializer.Deserialize<MoveAppointmentRequest>(remaining.Body, ApiClient.Json)!.ExpectedVersion);

        var reopened = new OfflineCache(store) { Tenant = origin };
        var editable = Assert.Single(reopened.Pending).Preview!;
        Assert.Equal(8u, editable.Version);
        var third = new MoveAppointmentRequest(TestData.At(13), null, null, null, editable.Version);
        var offline = new StubApi { Down = true };
        Assert.True((await offline.Client(reopened).PostOrQueueAsync(path, third, "dritte", editable with { Start = third.Start }, ct: Ct)).Queued);

        using var resumed = new MoveServer(seen with { Version = foreignChange ? 9u : 8u });
        var restarted = new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), resumed, reopened);
        Assert.Equal(2, await restarted.SyncAsync(Ct));
        Assert.Empty(reopened.Pending);
        Assert.Equal(new uint?[] { 8, foreignChange ? 8u : 9u }, resumed.Attempts.Select(move => move.ExpectedVersion));
        if (foreignChange)
        {
            Assert.Equal(2, reopened.Failed.Count);
            Assert.All(reopened.Failed, failure => Assert.Equal("Fremde Änderung", failure.Reason));
        }
        else
        {
            Assert.Empty(reopened.Failed);
            Assert.Equal(10u, resumed.Current.Version);
        }
    }
    private sealed class MoveServer(AppointmentDto current) : HttpMessageHandler
    {
        public AppointmentDto Current { get; private set; } = current;

        public List<MoveAppointmentRequest> Attempts { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var move = await request.Content!.ReadFromJsonAsync<MoveAppointmentRequest>(ApiClient.Json, cancellationToken);
            Attempts.Add(move!);
            if (move!.ExpectedVersion != Current.Version)
            {
                return new(HttpStatusCode.Conflict) { Content = JsonContent.Create(new BookingRejected("Fremde Änderung", [], Current: Current), options: ApiClient.Json) };
            }

            Current = Current with { Version = Current.Version + 1, Start = move.Start };
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(Current, options: ApiClient.Json) };
        }
    }

    [Fact]
    public async Task Ausstehender_Post_erhaelt_Anschluss_auch_nach_vollstaendig_geleerter_Queue()
    {
        var tenant = Guid.NewGuid();
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store) { Tenant = tenant };
        var seen = TestData.Appointment(10, TestData.Anna) with { Version = 7 };
        var path = $"api/appointments/{seen.Id}/move";
        var move = new MoveAppointmentRequest(TestData.At(11), null, null, null, seen.Version);
        var stub = new StubApi { Down = true };
        var api = stub.Client(cache);
        Assert.True((await api.PostOrQueueAsync(path, move, "erste", seen, ct: Ct)).Queued);

        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        stub.Down = false;
        stub.Hold("POST /" + path, hold.Task);
        var fallback = api.PostOrQueueAsync(path, move with { Start = TestData.At(12) }, "zweite", seen, ct: Ct);
        stub.Hold("POST /" + path, Task.CompletedTask).On("POST /" + path, seen with { Version = 8 });
        Assert.Equal(1, await api.SyncAsync(Ct));
        Assert.Empty(cache.Pending);
        hold.SetException(new HttpRequestException("offline"));
        Assert.Equal(8u, (await fallback).Value!.Version);

        // Ein erst nach Abschluss gestarteter Post mit demselben Ausgangsstand erhält keine frühere Freigabe.
        stub.Down = true;
        Assert.Equal(7u, (await api.PostOrQueueAsync(path, move, "zu spät", seen, ct: Ct)).Value!.Version);
        var reopened = new OfflineCache(store) { Tenant = tenant };
        using var server = new MoveServer(seen with { Version = 8 });
        var restarted = new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), server, reopened);
        Assert.Equal(2, await restarted.SyncAsync(Ct));
        Assert.Equal(new uint?[] { 8, 7 }, server.Attempts.Select(attempt => attempt.ExpectedVersion));
        Assert.Equal("zu spät", Assert.Single(reopened.Failed).Description);
    }

    [Fact]
    public void Altdaten_binden_nur_passende_Folgeauftraege_an_den_sendenden_Betrieb()
    {
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store);
        var seen = TestData.Appointment(10, TestData.Anna) with { Version = 0 };
        var change = new PendingChange(Guid.NewGuid(), $"api/appointments/{seen.Id}/move", """{ "expectedVersion": 0 }""", "legacy", TestData.At(10), seen);
        cache.Enqueue(change);
        cache.Enqueue(change with { Id = Guid.NewGuid(), Description = "passend" });
        cache.Enqueue(change with { Id = Guid.NewGuid(), TenantId = other, Description = "B" });
        cache.Enqueue(change with { Id = Guid.NewGuid(), TenantId = tenant, Body = """{"expectedVersion":3}""", Description = "anderer Stand" });
        cache.Enqueue(change with { Id = Guid.NewGuid(), TenantId = tenant, Preview = seen with { Id = Guid.NewGuid() }, Description = "anderer Termin" });
        cache.Tenant = tenant;
        cache.Complete(change.Id, null, tenant, seen with { Version = 1 });

        var reopened = new OfflineCache(store) { Tenant = other };
        var foreign = Assert.Single(reopened.Pending);
        Assert.Equal(("B", 0u, change.Body), (foreign.Description, foreign.Preview!.Version, foreign.Body));
        reopened.Tenant = tenant;
        var own = reopened.Pending.ToDictionary(entry => entry.Description);
        Assert.Equal((tenant, 1u), (own["passend"].TenantId, own["passend"].Preview!.Version));
        Assert.Equal(3u, own["anderer Stand"].Preview!.Version);
        Assert.Equal(0u, own["anderer Termin"].Preview!.Version);
    }

    [Theory]
    [InlineData("""{ "expectedVersion": 8 }""", 8u)]
    [InlineData("""{ "expectedVersion": 0 }""", 0u)]
    [InlineData("""{ "expectedVersion": null }""", 7u)]
    [InlineData("{}", 7u)]
    public void Altes_Speicherformat_verwendet_die_Bodyversion_fuer_bearbeitbare_Vorschau(string body, uint shown)
    {
        var preview = TestData.Appointment(10, TestData.Anna) with { Version = 7 };
        var legacy = JsonSerializer.Serialize(new { id = Guid.NewGuid(), path = "api/appointments", body, description = "Test", createdAt = TestData.At(10), preview }, ApiClient.Json);
        var change = JsonSerializer.Deserialize<PendingChange>(legacy, ApiClient.Json)!;
        Assert.Equal((body, shown), (change.Body, change.Preview!.Version));

        using var saved = JsonDocument.Parse(JsonSerializer.Serialize(change, ApiClient.Json));
        var names = saved.RootElement.EnumerateObject().Select(property => property.Name).ToList();
        Assert.Equal(1, names.Count(name => name == "body"));
        Assert.Equal(1, names.Count(name => name == "preview"));
        Assert.DoesNotContain("rawBody", names);
        Assert.DoesNotContain("rawPreview", names);
    }

    [Fact]
    public async Task Spaete_Ablehnung_bleibt_im_urspruenglichen_Betrieb()
    {
        var origin = Guid.NewGuid();
        var store = new MemoryOfflineStore();
        var cache = new OfflineCache(store) { Tenant = origin };
        var queued = new PendingChange(Guid.NewGuid(), "api/customers", "{}", "Test", TestData.At(9), null);
        cache.Enqueue(queued);
        cache.Enqueue(queued with { Id = Guid.NewGuid() });
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stub = new StubApi().On("POST /api/customers", new { message = "Abgelehnt" }, HttpStatusCode.Conflict)
            .Hold("POST /api/customers", held.Task);
        var sync = stub.Client(cache).SyncAsync(Ct);
        cache.Tenant = Guid.NewGuid();
        held.SetResult();
        Assert.Equal(1, await sync);
        Assert.Empty(cache.Pending);
        Assert.Empty(cache.Failed);
        cache.Tenant = origin;
        Assert.Single(cache.Pending);
        Assert.Equal(queued.Id, Assert.Single(cache.Failed).Id);
        Assert.Single(stub.Calls);
    }

}
