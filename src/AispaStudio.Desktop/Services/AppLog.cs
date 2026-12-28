using Serilog.Events;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Ereignisse der App im Protokoll (Stufe Information): Programmstart, Anmeldung, Abmeldung und Druckfehler, nur mit Kennungen.
/// Ohne <paramref name="files"/> schreibt es nichts; erst <c>Program.Main</c> setzt <see cref="Current"/> auf die echten Dateien,
/// damit Tests nie in das Profil dieses PCs schreiben.
/// </summary>
public sealed class AppLog(AppLogFiles? files)
{
    private string? _userId;

    public static AppLog Current { get; set; } = new(null);

    public void Started() => Write("App gestartet");

    /// <summary>Die angemeldete Person hat vielleicht gewechselt; <c>null</c> heißt niemand.</summary>
    public void UserIs(string? userId)
    {
        if (userId == _userId)
        {
            return;
        }

        if (_userId is not null)
        {
            Write("Abmeldung {UserId:l}", _userId);
        }

        _userId = userId;
        if (userId is not null)
        {
            Write("Anmeldung {UserId:l}", userId);
        }
    }

    /// <summary>
    /// Wartet den Druck ab und vermerkt, wenn er scheitert. Die Meldung selbst bleibt draußen: sie nennt die Adresse des Druckers.
    /// </summary>
    public async Task<string?> WatchPrintAsync(string printer, Task<string?> printing)
    {
        var problem = await printing.ConfigureAwait(false);
        if (problem is not null)
        {
            Write("Druckfehler ({Printer:l})", printer);
        }

        return problem;
    }

    /// <summary>Ein Schritt an der Rechnung (Buchen oder Bezahlen) ist mit einer Ausnahme gescheitert. Nur die Art des Fehlers, keine Meldung.</summary>
    public void BillStepFailed(Exception error) => Write("Schritt an der Kassa gescheitert ({Error:l})", error.GetType().Name);

    /// <summary>Der Abgleich vor dem Abmelden ist gescheitert; abgemeldet wird trotzdem, das Vorgemerkte bleibt. Nur die Art des Fehlers, keine Meldung.</summary>
    public void SignOutSyncFailed(Exception error) => Write("Abgleich vor der Abmeldung gescheitert ({Error:l})", error.GetType().Name);

    private void Write(string messageTemplate, params object[] values) => files?.Write(LogEventLevel.Information, null, messageTemplate, values);
}
