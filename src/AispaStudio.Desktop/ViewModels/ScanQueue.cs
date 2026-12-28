namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Reihe der Scans eines Suchfelds (Kassa und Lager, T-507): Ein Handscanner ist schneller als der Server. Jeder Scan wird mit seinem Enter angenommen und der Reihe nach verarbeitet.
/// Eine Meldung bleibt stehen, auch wenn der nächste Scan der Reihe gelingt, sonst fehlte ein Artikel, ohne dass es jemand merkt.
/// </summary>
/// <param name="handle">Verarbeitet einen Scan und gibt die Meldung zurück, falls er nicht gelungen ist.</param>
/// <param name="show">Zeigt die Meldungen der laufenden Reihe; <see langword="null"/>, wenn es keine gibt.</param>
internal sealed class ScanQueue<T>(Func<T, Task<string?>> handle, Action<string?> show)
{
    private readonly Queue<T> _waiting = new();
    private TaskCompletionSource? _running;

    /// <summary>Ein Scan wird verarbeitet oder wartet.</summary>
    public bool IsRunning => _running is not null;

    /// <summary>Fertig, sobald alle angenommenen Scans verarbeitet sind; ohne laufende Reihe sofort.</summary>
    public Task Drained => _running?.Task ?? Task.CompletedTask;

    /// <summary>Nimmt den Scan an. Läuft die Reihe schon, kehrt der Aufruf gleich zurück, und der laufende verarbeitet ihn mit.</summary>
    public async Task AddAsync(T scan)
    {
        _waiting.Enqueue(scan);
        if (IsRunning)
        {
            return;
        }

        var running = _running = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var problems = new List<string>();
        try
        {
            while (_waiting.TryDequeue(out var next))
            {
                if (await handle(next).ConfigureAwait(true) is { } problem && !problems.Contains(problem))
                {
                    problems.Add(problem);
                }

                show(problems.Count > 0 ? string.Join(" ", problems) : null);
            }
        }
        finally
        {
            _waiting.Clear();
            _running = null;
            running.SetResult();
        }
    }
}
