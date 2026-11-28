using System.Net;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using AispaStudio.Desktop.ViewModels;
using AispaStudio.Desktop.Views;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AispaStudio.Desktop.Tests;

public sealed partial class ViewTests
{
    [Theory]
    [InlineData(false, "eigen")]
    [InlineData(false, "fremd")]
    [InlineData(false, "antwort")]
    [InlineData(true, "eigen")]
    public Task Geraeteladen_beim_Widerruf_startet_keine_weiteren_Abfragen_und_meldet_nur_fremde_Abbrueche(bool displays, string outcome) => Session.Dispatch(async () =>
    {
        var second = TestData.Location with { Id = Guid.NewGuid() };
        var terminal = new PaymentTerminalDto(Guid.NewGuid(), TestData.LocationId, "Test", TerminalProvider.Local, "127.0.0.1:9", true, TerminalProtocol.Opi);
        var settings = new MemorySettingsStore();
        settings.Save(settings.Load() with { TerminalId = terminal.Id });
        string Path(Guid location) => displays ? $"/locations/{location}/displays" : $"/pos/terminals?locationId={location}";
        using var external = new CancellationTokenSource();
        external.Cancel();
        var error = new OperationCanceledException(external.Token);
        var user = displays ? TestData.Manager() : TestData.Reception();
        var stub = Api().On("GET /api/auth/me", user)
            .On("GET /api/locations", new[] { TestData.Location, second })
            .On($"GET /api/pos/terminals?locationId={TestData.LocationId}", new[] { terminal })
            .On("POST /api/auth/logout", null, HttpStatusCode.NoContent);
        using var handler = new HeldDeviceRequest(stub, "/api/v1" + Path(TestData.LocationId), outcome, error);
        var diagnostics = new List<Exception>();
        var session = new MemorySessionStore();
        session.Save("test-session");
        var api = new ApiClient(new Uri("http://localhost/"), session, handler);
        var main = new MainViewModel(api, theme: new ThemeController(settings)) { LogDeviceLoadFailure = diagnostics.Add };
        var ct = TestContext.Current.CancellationToken;
        await main.StartAsync();
        var shell = Assert.IsType<ShellViewModel>(main.Content);
        try
        {
            await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            var ending = shell.SignOutCommand.ExecuteAsync(null);
            if (outcome != "eigen")
            {
                Assert.False(ending.IsCompleted);
                Assert.Null(main.Content);
                Assert.Null(session.Load());
                Assert.True(handler.RequestToken.IsCancellationRequested);
                handler.Release.SetResult();
            }

            await ending.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Assert.True(handler.RequestToken.IsCancellationRequested);
        }
        finally
        {
            handler.Release.TrySetResult();
        }
        Assert.IsType<LoginViewModel>(main.Content);
        Assert.Null(shell.Devices.Agent);
        Assert.DoesNotContain(stub.Calls, call => call.Route == "GET /api" + Path(second.Id));
        Assert.DoesNotContain(stub.Calls, call => call.Route.EndsWith("/jobs", StringComparison.Ordinal));
        if (displays)
        {
            Assert.DoesNotContain(stub.Calls, call => call.Route.StartsWith("GET /api/pos/terminals", StringComparison.Ordinal));
        }
        if (outcome == "fremd")
        {
            Assert.Same(error, Assert.Single(diagnostics));
        }
        else
        {
            Assert.Empty(diagnostics);
        }
        return true;
    }, CancellationToken.None);

    private sealed class HeldDeviceRequest(StubApi stub, string path, string outcome, Exception foreignError) : DelegatingHandler(stub)
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken RequestToken { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.PathAndQuery == path)
            {
                RequestToken = cancellationToken;
                Started.SetResult();
                if (outcome == "eigen")
                {
                    await Release.Task.WaitAsync(cancellationToken);
                }
                else
                {
                    await Release.Task;
                    if (outcome == "fremd")
                    {
                        throw foreignError;
                    }
                }
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }

    [Theory]
    [InlineData("liste")]
    [InlineData("json")]
    [InlineData("abbruch")]
    public Task Geraeteladen_meldet_die_Originalursache_vor_der_Abmeldung(string response) => Session.Dispatch(async () =>
    {
        var session = new MemorySessionStore();
        session.Save("test-session");
        var route = $"GET /api/pos/terminals?locationId={TestData.LocationId}";
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var foreignStop = new CancellationTokenSource();
        foreignStop.Cancel();
        var stub = Api().On("GET /api/locations", new[] { TestData.Location }).Hold(route, gate.Task)
            .On("POST /api/auth/logout", null, HttpStatusCode.NoContent);
        if (response == "abbruch")
        {
            stub.OnJson(route, _ => throw new OperationCanceledException(foreignStop.Token));
        }
        else
        {
            stub.On(route, response == "json" ? "keine Liste" : Array.Empty<PaymentTerminalDto>());
        }

        var diagnostics = new List<Exception>();
        var main = new MainViewModel(stub.Client(session: session)) { LogDeviceLoadFailure = diagnostics.Add };
        var window = new MainWindow { DataContext = main };
        window.Show();
        try
        {
            await main.StartAsync();
            var shell = Assert.IsType<ShellViewModel>(main.Content);
            await PumpUntil(() => stub.Calls.Any(call => call.Route == route));
            gate.SetResult();
            var loadFailure = await Record.ExceptionAsync(shell.Devices.InitializeAsync);
            await Pump();
            if (response == "liste")
            {
                Assert.Null(loadFailure);
                Assert.Empty(diagnostics);
            }
            else
            {
                if (response == "json")
                {
                    Assert.IsType<JsonException>(loadFailure);
                }
                else
                {
                    Assert.IsAssignableFrom<OperationCanceledException>(loadFailure);
                }
                Assert.Same(loadFailure, Assert.Single(diagnostics));
                Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && t.Text == "Die Geräte konnten nicht geladen werden.");
            }

            await shell.SignOutCommand.ExecuteAsync(null);
            Assert.IsType<LoginViewModel>(main.Content);
            Assert.False(main.HasLocalSessionFailure);
            Assert.Null(session.Load());
            Assert.Equal(response == "liste" ? 0 : 1, diagnostics.Count);
        }
        finally
        {
            gate.TrySetResult();
            window.Close();
        }
        return true;
    }, CancellationToken.None);
}

public sealed class DeviceLifecycleTests
{
    private sealed class HeldPolls(StubApi stub) : DelegatingHandler(stub)
    {
        private int _inboxReads;
        public TaskCompletionSource TerminalStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource CheckInStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReturnErrors { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public InvalidDataException TerminalFailure { get; } = new("Terminalabfrage fehlgeschlagen.");
        public InvalidDataException CheckInFailure { get; } = new("Posteingangsabfrage fehlgeschlagen.");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/jobs", StringComparison.Ordinal))
            {
                TerminalStarted.TrySetResult();
                await ReturnErrors.Task;
                throw TerminalFailure;
            }
            if (path.EndsWith("/inbox", StringComparison.Ordinal) && Interlocked.Increment(ref _inboxReads) > 1)
            {
                CheckInStarted.TrySetResult();
                await ReturnErrors.Task;
                throw CheckInFailure;
            }
            return await base.SendAsync(request, cancellationToken);
        }
    }

    [Fact]
    public async Task Geraeteabbau_erhaelt_beide_waehrend_der_Abmeldung_eintreffenden_Fehler()
    {
        var terminal = new PaymentTerminalDto(Guid.NewGuid(), TestData.LocationId, "Test", TerminalProvider.Local, "127.0.0.1:9", true, TerminalProtocol.Opi);
        var settings = new MemorySettingsStore();
        settings.Save(settings.Load() with { TerminalId = terminal.Id });
        var stub = new StubApi().On("GET /api/locations", new[] { TestData.Location })
            .On($"GET /api/pos/terminals?locationId={TestData.LocationId}", new[] { terminal });
        using var handler = new HeldPolls(stub);
        var api = new ApiClient(new Uri("http://localhost/"), new MemorySessionStore(), handler);
        var logoutRequested = false;
        var shell = new ShellViewModel(api, TestData.Reception(), null, TimeProvider.System, new ThemeController(settings),
            "Test", () => { logoutRequested = true; return Task.CompletedTask; }, checkInterval: TimeSpan.FromMilliseconds(30));
        try
        {
            await shell.InitializeAsync();
            await Task.WhenAll(handler.TerminalStarted.Task, handler.CheckInStarted.Task).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var ending = shell.SignOutCommand.ExecuteAsync(null);
            Assert.True(logoutRequested);
            Assert.False(ending.IsCompleted);
            handler.ReturnErrors.SetResult();
            var error = await Assert.ThrowsAsync<AggregateException>(() => ending);
            var causes = error.Flatten().InnerExceptions;
            Assert.Contains(handler.TerminalFailure, causes);
            Assert.Contains(handler.CheckInFailure, causes);
            Assert.Null(shell.Devices.Agent);
        }
        finally
        {
            handler.ReturnErrors.TrySetResult();
        }
    }
}
