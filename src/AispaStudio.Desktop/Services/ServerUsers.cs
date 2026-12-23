namespace AispaStudio.Desktop.Services;

/// <summary>
/// Wer Datenbank und API dieses Datenordners gerade braucht: jedes Fenster und die abendliche Sicherung halten eine eigene Datei exklusiv
/// offen. Endet ein Prozess, auch durch einen Absturz, gibt das Betriebssystem sie frei. Prozesse zu zählen genügt nicht: Zwei, die
/// gleichzeitig enden, sähen einander noch, und beide ließen den Server an.
/// </summary>
/// <remarks><see cref="SignOn"/> und <see cref="AnyOther"/> nur unter <c>server.lock</c> aufrufen, sonst entscheiden zwei zugleich.</remarks>
internal sealed class ServerUsers(string directory) : IDisposable
{
    private FileStream? _own;

    /// <summary>Höchstens eine Anmeldung, auch wenn dasselbe Fenster mehrmals startet.</summary>
    public void SignOn()
    {
        if (_own is not null)
        {
            return;
        }

        Directory.CreateDirectory(directory);
        // Reste eines Absturzes jetzt löschen, damit beim Schließen z. B. kein Virenscanner einen davon offen hält.
        _ = AnyOther();
        _own = new FileStream(Path.Combine(directory, $"{Guid.NewGuid():N}.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
            bufferSize: 1, FileOptions.DeleteOnClose);
    }

    public void SignOff()
    {
        _own?.Dispose();
        _own = null;
    }

    public void Dispose() => SignOff();

    /// <summary>Braucht noch jemand den Server, abgesehen von der eigenen Anmeldung? Deshalb nur ohne eigene aufrufen. Liegen gebliebene Dateien werden dabei gelöscht.</summary>
    public bool AnyOther()
    {
        if (!Directory.Exists(directory))
        {
            return false;
        }

        var found = false;
        foreach (var file in Directory.EnumerateFiles(directory, "*.lock"))
        {
            try
            {
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                }

                File.Delete(file);
            }
            catch (IOException ex) when (LocalServer.IsInUse(ex))
            {
                found = true;
            }
            catch (Exception ex) when (ex is FileNotFoundException or UnauthorizedAccessException)
            {
                // Gerade abgemeldet: Die Datei ist weg, oder Windows löscht sie noch.
            }
        }

        return found;
    }
}
