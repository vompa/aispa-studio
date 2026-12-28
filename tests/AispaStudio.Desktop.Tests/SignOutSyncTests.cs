using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;

namespace AispaStudio.Desktop.Tests;

/// <summary>Abmelden gleicht zuerst ab, wenn eigenes Vorgemerktes wartet und der Server erreichbar ist (Konto-Menü, 20.12.2026).</summary>
public sealed class SignOutSyncTests
{
    private const string Route = "POST /api/customers";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static StubApi Api() => new StubApi()
        .On("GET /api/system/status", new SystemStatus("0.9.0", "Development", DateTimeOffset.UtcNow));

    private static (ShellViewModel Shell, OfflineCache Cache, Func<bool> SignedOut) Start(StubApi stub, Action? onSignOut = null, IOfflineStore? store = null)
    {
        var user = TestData.Owner();
        var cache = new OfflineCache(store ?? new MemoryOfflineStore(), TimeProvider.System) { Tenant = user.Access!.TenantId };
        var signedOut = false;
        var shell = new ShellViewModel(stub.Client(cache), user, null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test",
            () =>
            {
                onSignOut?.Invoke();
                signedOut = true;
                return Task.CompletedTask;
            });
        cache.Enqueue(new PendingChange(Guid.NewGuid(), "api/customers", "{}", "Neue Kundin", DateTimeOffset.UtcNow, null));
        return (shell, cache, () => signedOut);
    }

    [Fact]
    public async Task Abmelden_mit_Verbindung_sendet_zuerst_das_eigene_Vorgemerkte()
    {
        var stub = Api().On(Route, new { }, HttpStatusCode.Created);
        var sentFirst = false;
        var (shell, cache, signedOut) = Start(stub, () => sentFirst = stub.Calls.Any(c => c.Route == Route));

        await shell.SignOutCommand.ExecuteAsync(null);

        Assert.True(signedOut());
        Assert.True(sentFirst, "Die Vormerkung ging erst nach dem Abmelden oder gar nicht an den Server.");
        Assert.Empty(cache.Pending);
    }

    [Fact]
    public async Task Abmelden_ohne_Verbindung_meldet_ab_und_die_Vormerkung_bleibt()
    {
        var stub = Api();
        var (shell, cache, signedOut) = Start(stub);
        stub.Down = true;
        await shell.CheckInAsync(ct: Ct);
        Assert.True(shell.IsOffline);
        var before = stub.Calls.Count;

        await shell.SignOutCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        Assert.True(signedOut());
        Assert.Single(cache.Pending);
        Assert.Equal(before, stub.Calls.Count);
    }

    [Fact]
    public async Task Scheitert_der_Abgleich_am_lokalen_Speicher_meldet_Abmelden_trotzdem_ab()
    {
        var store = new FailingStore();
        var (shell, _, signedOut) = Start(Api().On(Route, new { }, HttpStatusCode.Created), store: store);
        store.Fail = true;

        await shell.SignOutCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        Assert.True(signedOut());
        Assert.False(shell.IsSyncingBeforeSignOut);
    }

    [Theory]
    [InlineData("Katrin Aigner", "Katrin")]
    [InlineData("Mag. Anna Huber", "Anna")]
    [InlineData("Huber, Anna", "Huber")]
    public void Vorname_in_der_Leiste_laesst_Titel_und_Komma_weg(string name, string first)
    {
        var user = TestData.Owner() with { DisplayName = name };
        var shell = new ShellViewModel(Api().Client(), user, null, TimeProvider.System, new ThemeController(new MemorySettingsStore()), "Test", () => Task.CompletedTask);

        Assert.Equal(first, shell.FirstName);
    }

    private sealed class FailingStore : IOfflineStore
    {
        private readonly MemoryOfflineStore _inner = new();

        public bool Fail { get; set; }

        public OfflineState Load() => _inner.Load();

        public void Save(OfflineState state)
        {
            if (Fail)
            {
                throw new IOException("offline.bin gesperrt");
            }

            _inner.Save(state);
        }

        public void Clear() => _inner.Clear();
    }

    [Fact]
    public async Task Abmelden_wartet_nicht_laenger_als_die_Grenze_wenn_der_Server_haengt()
    {
        var never = new TaskCompletionSource();
        var stub = Api().On(Route, new { }, HttpStatusCode.Created).Hold(Route, never.Task);
        var (shell, cache, signedOut) = Start(stub);
        shell.SignOutSyncLimit = TimeSpan.FromMilliseconds(200);

        await shell.SignOutCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(5), Ct);

        Assert.True(signedOut());
        Assert.Single(cache.Pending);
    }
}
