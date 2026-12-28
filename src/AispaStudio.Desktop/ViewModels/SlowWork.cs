namespace AispaStudio.Desktop.ViewModels;

/// <summary>Meldet eine Arbeit erst, wenn sie spürbar dauert, damit eine schnelle Antwort keine Anzeige aufblitzen lässt.</summary>
internal static class SlowWork
{
    /// <summary>Ruft <paramref name="note"/>, falls <paramref name="work"/> nach <paramref name="after"/> noch läuft. Ergebnis und Fehler der Arbeit wartet der Aufrufer danach selbst ab.</summary>
    public static async Task NoteAsync(Task work, TimeSpan after, TimeProvider time, Action note)
    {
        using var finished = new CancellationTokenSource();
        if (await Task.WhenAny(work, Task.Delay(after, time, finished.Token)).ConfigureAwait(true) != work)
        {
            note();
        }

        await finished.CancelAsync().ConfigureAwait(true);
    }
}
