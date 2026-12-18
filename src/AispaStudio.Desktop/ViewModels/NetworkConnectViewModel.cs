using System.Security.Authentication;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Mehrplatz im Netz, an einem weiteren PC (ADR 0041): Adresse und Verbindungscode des Haupt-PCs eintragen, wie sie dort unter
/// „Im Netz“ stehen. Die App prüft die Verbindung, merkt sich beides und startet neu. Erscheint, solange kein Server erreichbar ist.
/// </summary>
/// <param name="probe">Prüft Adresse und Code; gibt <c>null</c> zurück, wenn der Haupt-PC antwortet, sonst die Meldung.</param>
/// <param name="restart">Startet die App neu, damit sie mit der neuen Adresse arbeitet.</param>
/// <param name="forgetSignIn">Widerruft den lokalen Zugang bei einem Wechsel des Verbindungsziels.</param>
public partial class NetworkConnectViewModel(ISettingsStore settings, Action restart,
    Func<Uri, string, CancellationToken, Task<string?>>? probe = null, Action? forgetSignIn = null, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(SavedText))
{
    private readonly Func<Uri, string, CancellationToken, Task<string?>> _probe = probe ?? ((address, code, ct) => ProbeAsync(address, code, ct, translator));
    internal ConnectionSettings Connection { get; init; } = new(settings, restart, forgetSignIn, translator);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial string Code { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Gemerkter Haupt-PC; dann lässt er sich auch wieder vergessen.</summary>
    public string? SavedText => settings.Load() is { ServerAddress: { } address, ServerCode: not null } ? T(TextKeys.Keys.Network.Saved, new { address }) : null;

    public bool HasSaved => SavedText is not null;

    private bool CanConnect => !IsBusy && Address.Trim().Length > 0 && Code.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanConnect))]
    private async Task ConnectAsync()
    {
        Error = null;
        if (NetworkShare.NormalizeAddress(Address) is not { } address)
        {
            Error = T(TextKeys.Keys.Network.MainPc.BadAddress);
            return;
        }

        if (NetworkShare.NormalizeCode(Code) is not { } code)
        {
            Error = T(TextKeys.Keys.Network.MainPc.BadCode);
            return;
        }

        IsBusy = true;
        try
        {
            Error = await _probe(address, code, CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }

        if (Error is null)
        {
            await SaveConnectionAsync(address, code).ConfigureAwait(true);
        }
    }

    /// <summary>Zurück zum Server aus der Voreinstellung (z. B. nach einem Umzug auf einen echten Server).</summary>
    [RelayCommand]
    private Task ForgetAsync() => SaveConnectionAsync(null, null);

    private Task SaveConnectionAsync(Uri? address, string? code) =>
        Connection.ChangeAsync(address, code, message => Error = message);

    /// <summary>Fragt den Status ab, nur mit dem Zertifikat zum Code.</summary>
    public static async Task<string?> ProbeAsync(Uri address, string code, CancellationToken ct, ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        var api = new HttpApiClient(address, new MemorySessionStore(), serverCertificate: certificate => NetworkShare.Matches(certificate, code));
        try
        {
            return await api.StatusAsync(ct).ConfigureAwait(false) is null ? text.Translate(TextKeys.Keys.Network.MainPc.EmptyAnswer) : null;
        }
        catch (HttpRequestException ex) when (ex.InnerException is AuthenticationException)
        {
            return text.Translate(TextKeys.Keys.Network.MainPc.WrongCode, new { host = address.Host });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return text.Translate(TextKeys.Keys.Network.MainPc.Unreachable, new { host = address.Host, detail = ex.Message });
        }
    }
}
