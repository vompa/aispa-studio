using AispaStudio.Contracts;
using Serilog.Events;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Protokoll für Fehler, die niemand abgefangen hat oder deren Ursache die Oberfläche nicht nennt: Eintrag der Stufe Error in
/// <c>app-&lt;Datum&gt;.json</c> und <c>errors-app-&lt;Datum&gt;.json</c>. Das Schreiben wirft nie: ein Fehler beim Protokollieren darf den
/// Fehler, um den es geht, nicht noch verdecken.
/// </summary>
public sealed class CrashLog(AppLogFiles files)
{
    public static CrashLog Default { get; } = new(AppLogFiles.Default);

    /// <summary>
    /// Schreibt Herkunft und den ganzen Fehler (mit inneren Fehlern und Stapel); gehört er zu einer Anfrage, auch deren Kennung.
    /// </summary>
    public void Write(string source, Exception? error)
    {
        if (error?.Data[LogFields.CorrelationId] is string correlationId)
        {
            files.Write(LogEventLevel.Error, error, "{Origin:l} ({CorrelationId:l})", source, correlationId);
            return;
        }

        files.Write(LogEventLevel.Error, error, "{Origin:l}", source);
    }

    /// <summary>Der Server hat mit einem Fehler ab 500 geantwortet; unter der Kennung stehen seine Einträge zu dieser Anfrage.</summary>
    public void ServerError(int status, string correlationId) =>
        files.Write(LogEventLevel.Error, null, "Serverfehler {Status} ({CorrelationId:l})", status, correlationId);
}
