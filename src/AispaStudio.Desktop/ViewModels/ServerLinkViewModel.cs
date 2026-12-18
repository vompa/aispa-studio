using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Seite „Netz“ im Server-Betrieb (ADR 0084, Punkt 5): zeigt, womit die App verbunden ist, und löst einen eingetragenen Server oder Haupt-PC
/// wieder. Die Umgebungsvariable <c>AISPA_API_URL</c> hat Vorrang und lässt sich hier nicht lösen.
/// </summary>
/// <param name="current">Die beim Start gewählte Verbindung.</param>
/// <param name="restart">Startet die App neu, damit sie ohne den Eintrag arbeitet.</param>
/// <param name="forgetSignIn">Widerruft den lokalen Zugang zum bisherigen Server.</param>
public partial class ServerLinkViewModel(ISettingsStore settings, ServerChoice.Choice current, Action restart, Action? forgetSignIn = null,
    ITranslator? translator = null) : LocalizedViewModel(translator, nameof(Text))
{
    internal ConnectionSettings Connection { get; init; } = new(settings, restart, forgetSignIn, translator);

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public string Text => T(current.Source switch
    {
        ServerSource.Server => TextKeys.Keys.Network.Link.Server,
        ServerSource.MainPc => TextKeys.Keys.Network.Link.MainPc,
        ServerSource.Environment => TextKeys.Keys.Network.Link.Environment,
        _ => TextKeys.Keys.Network.Link.None,
    }, new { address = $"{current.Address}" });

    private bool CanRelease => current.Source is ServerSource.Server or ServerSource.MainPc;

    [RelayCommand(CanExecute = nameof(CanRelease))]
    private Task ReleaseAsync() => Connection.ChangeAsync(null, null, message => Error = message);
}

internal sealed class ConnectionSettings(ISettingsStore settings, Action restart, string? environmentUrl, Func<Task> endContext,
    Action<string, string>? showClosedError, Action<Exception>? log, ITranslator? translator = null)
{
    private readonly ITranslator _text = translator ?? Translations.German;

    public ConnectionSettings(ISettingsStore settings, Action restart, Action? forgetSignIn, ITranslator? translator = null)
        : this(settings, restart, null, () => { forgetSignIn?.Invoke(); return Task.CompletedTask; }, null, null, translator)
    {
    }

    private int _changing;

    public async Task ChangeAsync(Uri? address, string? code, Action<string?> showError)
    {
        if (Interlocked.Exchange(ref _changing, 1) != 0)
        {
            showError(_text.Translate(TextKeys.Keys.Network.Change.Running));
            return;
        }

        try
        {
            showError(null);
            var changed = false;
            var closing = false;
            var publishing = false;
            try
            {
                var store = settings as IPreparedSettingsStore ?? throw new IOException("Dieser Speicher kann eine Änderung der Verbindung nicht bestätigen.");
                using var write = store.Prepare(previous =>
                {
                    var updated = previous with { ServerAddress = address?.ToString(), ServerCode = code };
                    var before = ServerChoice.Resolve(previous, environmentUrl);
                    var after = ServerChoice.Resolve(updated, environmentUrl);
                    changed = before.Address != after.Address || !SamePin(before.Code, after.Code);
                    return changed ? updated with { AssistantHistory = null } : updated;
                });
                if (changed)
                {
                    closing = true;
                    await endContext().ConfigureAwait(true);
                }

                publishing = true;
                write.CommitAndVerify();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or NotSupportedException
                || closing && error is AggregateException)
            {
                var message = _text.Translate(publishing ? TextKeys.Keys.Network.Change.NotConfirmed
                    : closing ? TextKeys.Keys.Network.Change.SignOutIncomplete
                    : TextKeys.Keys.Network.Change.NotPrepared);
                log?.Invoke(error);
                if (closing && showClosedError is not null)
                {
                    showClosedError(_text.Translate(TextKeys.Keys.Network.Change.InterruptedTitle), message);
                }
                else
                {
                    showError(message);
                }

                return;
            }

            restart();
        }
        finally
        {
            Volatile.Write(ref _changing, 0);
        }
    }

    private static bool SamePin(string? first, string? second) => first == second ||
        first is not null && second is not null && NetworkShare.NormalizeCode(first) is { } normalized && normalized == NetworkShare.NormalizeCode(second);
}
