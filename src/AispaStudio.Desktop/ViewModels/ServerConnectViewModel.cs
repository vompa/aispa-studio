using System.Security.Authentication;
using System.Text.Json;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Verwalten von zu Hause (ADR 0084, Punkt 5): die Adresse des Servers eintragen, ohne Umgebungsvariable. Die App prüft die Verbindung mit dem
/// Zertifikat des Servers (Windows entscheidet wie bei jeder Webseite), merkt die Adresse und startet neu wie bei ADR 0049.
/// Erscheint, solange kein Server erreichbar ist.
/// </summary>
/// <param name="probe">Prüft die Adresse; gibt <c>null</c> zurück, wenn der Server antwortet, sonst die Meldung.</param>
/// <param name="restart">Startet die App neu, damit sie mit der neuen Adresse arbeitet.</param>
/// <param name="forgetSignIn">Widerruft den lokalen Zugang bei einem Wechsel des Verbindungsziels.</param>
public partial class ServerConnectViewModel(ISettingsStore settings, Action restart,
    Func<Uri, CancellationToken, Task<string?>>? probe = null, Action? forgetSignIn = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(SavedText))
{
    private readonly Func<Uri, CancellationToken, Task<string?>> _probe = probe ?? ((address, ct) => ProbeAsync(address, ct, translator: translator));
    internal ConnectionSettings Connection { get; init; } = new(settings, restart, forgetSignIn, translator);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Gemerkter Server; dann lässt er sich auch wieder vergessen (z. B. nach einem Tippfehler, der sich verbinden ließ).</summary>
    public string? SavedText => settings.Load() is { ServerAddress: { } address, ServerCode: null } ? T(TextKeys.Keys.Network.Saved, new { address }) : null;

    public bool HasSaved => SavedText is not null;

    private bool CanConnect => !IsBusy && Address.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        Error = null;
        if (Address.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            Error = T(TextKeys.Keys.Network.Server.Unencrypted);
            return;
        }

        if (ServerChoice.Normalize(Address) is not { } address)
        {
            Error = T(TextKeys.Keys.Network.Server.InvalidAddress);
            return;
        }

        IsBusy = true;
        try
        {
            Error = await _probe(address, CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }

        if (Error is null)
        {
            await SaveConnectionAsync(address).ConfigureAwait(true);
        }
    }

    /// <summary>Den gemerkten Server wieder austragen.</summary>
    [RelayCommand]
    private Task ForgetAsync() => SaveConnectionAsync(null);

    private Task SaveConnectionAsync(Uri? address) =>
        Connection.ChangeAsync(address, null, message => Error = message);

    /// <summary>Fragt den Status ab; das Zertifikat prüft Windows.</summary>
    public static async Task<string?> ProbeAsync(Uri address, CancellationToken ct, HttpMessageHandler? handler = null, ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        var api = new HttpApiClient(address, new MemorySessionStore(), handler);
        try
        {
            return await api.StatusAsync(ct).ConfigureAwait(false) is null ? NotAServer(text, address) : null;
        }
        catch (HttpRequestException ex) when (ex.InnerException is AuthenticationException)
        {
            return text.Translate(TextKeys.Keys.Network.Server.BadCertificate, new { host = address.Host });
        }
        catch (HttpRequestException ex) when (ex.StatusCode is not null)
        {
            return NotAServer(text, address);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return NotAServer(text, address);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return text.Translate(TextKeys.Keys.Network.Server.Unreachable, new { host = address.Host, detail = ex.Message });
        }
    }

    private static string NotAServer(ITranslator text, Uri address) =>
        text.Translate(TextKeys.Keys.Network.Server.NotAServer, new { host = address.Host });
}
