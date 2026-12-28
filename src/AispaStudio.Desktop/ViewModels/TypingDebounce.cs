namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Tipp-Pause für Suchfelder (Design-Brief 5.16): Das Tippen muss <see cref="Pause"/> ruhen, bevor gesucht wird. Die Wartezeit läuft über die
/// injizierte Uhr, damit Tests sie ohne feste Wartezeit ablaufen lassen.
/// </summary>
public sealed class TypingDebounce(TimeProvider time)
{
    /// <summary>So lange muss das Tippen ruhen.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(250);

    private int _version;

    /// <summary>Wartet die Pause ab; <c>true</c>, wenn in der Zeit kein neuerer Aufruf kam und gesucht werden darf.</summary>
    public async Task<bool> SettledAsync()
    {
        var version = ++_version;
        await Task.Delay(Pause, time).ConfigureAwait(true);
        return version == _version;
    }
}
