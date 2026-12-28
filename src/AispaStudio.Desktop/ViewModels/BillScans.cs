using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein gescannter Code oder ein gewählter Artikel mit der Kasse, an der er erfasst wurde. Bei einem Klick fehlt <paramref name="Code"/>.</summary>
internal sealed record ScanItem(Guid RegisterId, string? Code, Guid? ArticleId)
{
    /// <summary>Was beim Erfassen schon fehlte; nur das holt dieser Eintrag nach.</summary>
    public int Seen { get; init; }

    /// <summary>Barcode am Ende von <see cref="Code"/> hinter getipptem Text; er zählt erst, wenn der Server den ganzen Text nicht kennt.</summary>
    public string? Tail { get; init; }

    /// <summary>Stellt den getippten Text vor <see cref="Tail"/> wieder ins Suchfeld.</summary>
    public Action? RestoreTyped { get; init; }
}

/// <summary>Ein Artikel, der auf der Rechnung fehlt; derselbe ist er bei gleicher Id oder gleichem Barcode.</summary>
internal sealed record MissedArticle(Guid? ArticleId, string? Code, string Name)
{
    /// <summary>Ein Termin, ein Eintritt oder eine Anzahlung fehlt höchstens einmal; alles andere zählt nach Stück.</summary>
    public bool IsSingle { get; init; }

    public bool IsSame(MissedArticle other) => (ArticleId is not null && ArticleId == other.ArticleId) || (Code is not null && Code == other.Code);
}

/// <summary>
/// Das Ergebnis einer laufenden Zahlung, sobald es feststeht; Tagesliste, Bondruck und Bestand danach zählen nicht. Ohne <see cref="Paid"/> gilt sie beim
/// Verlassen als gescheitert, auch bei Ausnahme und Abbruch, damit kein wartender Scan hängen bleibt.
/// </summary>
internal sealed class PaymentSignal(Func<string?> failure, Action<Task<(bool Paid, string? Error)>, bool, string?> ended) : IDisposable
{
    private readonly TaskCompletionSource<(bool Paid, string? Error)> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<(bool Paid, string? Error)> Outcome => _result.Task;

    public bool IsEnded => _result.Task.IsCompleted;

    public void Paid() => End(true, null);

    public void Dispose() => End(false, IsEnded ? null : failure());

    private void End(bool paid, string? error)
    {
        if (_result.TrySetResult((paid, error)))
        {
            ended(_result.Task, paid, error);
        }
    }
}

/// <summary>Ein Schritt der Reihe.</summary>
/// <param name="Book">Bucht; liefert, ob es gelungen ist.</param>
/// <param name="AtRegister">Gilt noch die Kassa vom Klick (oder die, zu der der Eintrag selbst wechselt)?</param>
/// <param name="Miss">Nennt den Eintrag, wenn er nicht gebucht wird.</param>
internal sealed record BillStep(Func<Task<bool>> Book, Func<bool> AtRegister, Action Miss)
{
    /// <summary>Ein Artikel fehlt auch nach einer Ausnahme im Hinweis und hält Parken und Öffnen an.</summary>
    public bool IsArticle { get; init; }

    /// <summary>Bucht etwas anderes als einen gescannten Artikel auf die Rechnung (Termin, Eintritt, Gutschein).</summary>
    public bool Books { get; init; }

    /// <summary>Wartet auf jede Zahlung an der Kassa, nicht nur auf die der gezeigten Rechnung.</summary>
    public bool AnyBill { get; init; }

    /// <summary>Meldung nach einer Ausnahme, wenn kein Artikel erfasst wurde.</summary>
    public Action? Failed { get; init; }

    /// <summary><see cref="BillScans.PaidCount"/> beim Klick; wurde seither an der Kassa bezahlt, gilt der Schritt als während der Zahlung gekommen.</summary>
    public int? Since { get; init; }
}

/// <summary>
/// Reihe der Kassa für alles, was eine Rechnung anlegt, füllt oder öffnet (T-508): der Reihe nach, damit nie zwei Rechnungen nebeneinander entstehen. Was während
/// einer Zahlung an derselben Kasse und Rechnung kommt, wartet auf ihr Ergebnis.
/// </summary>
internal sealed class BillScans
{
    private sealed class Entry(BillStep step)
    {
        public BillStep Step => step;

        public Task<(bool Paid, string? Error)>? Payment { get; init; }

        public bool Done { get; set; }
    }

    private sealed class Run
    {
        public bool Failed;
        public bool Halted;
        public string? PaymentError;
    }

    private readonly ScanQueue<Entry> _queue;
    private readonly Func<Task> _prepare;
    private readonly Func<string?> _problem;
    private readonly Action<string?> _show;
    private readonly string _failed;
    private readonly Dictionary<Guid, int> _paidAt = [];
    private Run _run = new();
    private ((Guid Register, Guid? Bill) Target, Task<(bool Paid, string? Error)> Outcome)? _payment;

    /// <param name="prepare">Läuft vor jedem Schritt; danach erst wird die Kassa verglichen.</param>
    /// <param name="problem">Die Meldung, die der eben gelaufene Schritt hinterlassen hat.</param>
    /// <param name="show">Zeigt die Meldungen der Reihe; <see langword="null"/>, wenn es nichts zu melden gibt.</param>
    /// <param name="failed">Meldung zu einem Code, dessen Schritt mit einer Ausnahme scheitert.</param>
    public BillScans(Func<Task> prepare, Func<string?> problem, Action<string?> show, string failed)
    {
        _prepare = prepare;
        _problem = problem;
        _show = show;
        _failed = failed;
        _queue = new(HandleAsync, problems => show(string.Join(" ", new[] { _run.PaymentError, problems }.Where(p => !string.IsNullOrEmpty(p))) is { Length: > 0 } all ? all : null));
    }

    public bool IsRunning => _queue.IsRunning;

    /// <summary>In der laufenden Reihe kam ein Artikel nicht auf die Rechnung.</summary>
    public bool HasFailed => _run.Failed;

    /// <summary>Die Rechnung sollte wechseln und blieb stehen: Die danach eingereihten Artikel werden nicht gebucht, sondern als fehlend genannt.</summary>
    public void Halt() => _run.Halted = true;

    /// <summary>Zahl der gelungenen Zahlungen; wer vor dem Einreihen noch auf den Server wartet, merkt sie sich beim Klick.</summary>
    public int PaidCount { get; private set; }

    /// <summary>Reiht den Schritt ein und wartet, bis die Reihe abgearbeitet ist; liefert, ob er gelungen ist.</summary>
    public async Task<bool> AddAsync(Guid register, Guid? bill, BillStep step)
    {
        if (!_queue.IsRunning)
        {
            _run = new();
        }

        var entry = new Entry(step)
        {
            Payment = step.Since < _paidAt.GetValueOrDefault(register) ? Task.FromResult((Paid: true, Error: (string?)null))
                : _payment is { } payment && payment.Target.Register == register && (step.AnyBill || payment.Target.Bill == bill) ? payment.Outcome : null,
        };
        await _queue.AddAsync(entry).ConfigureAwait(true);
        await _queue.Drained.ConfigureAwait(true);
        return entry.Done;
    }

    /// <param name="target">Kasse und Rechnung, die bezahlt werden.</param>
    /// <param name="failure">Grund, falls die Zahlung ohne Erfolg endet.</param>
    public PaymentSignal StartPayment((Guid Register, Guid? Bill) target, Func<string?> failure)
    {
        var signal = new PaymentSignal(failure, (ended, paid, message) =>
        {
            if (paid)
            {
                _paidAt[target.Register] = ++PaidCount;
            }

            // Sonst überschriebe eine laufende Reihe die Meldung, auch wenn keiner ihrer Schritte auf die Zahlung wartet.
            if (message is not null && IsRunning)
            {
                _run.PaymentError = message;
            }

            if (_payment?.Outcome == ended)
            {
                _payment = null;
            }
        });
        _payment = (target, signal.Outcome);
        return signal;
    }

    private async Task<string?> HandleAsync(Entry entry)
    {
        var step = entry.Step;
        if (entry.Payment is { } payment)
        {
            var (paid, error) = await payment.ConfigureAwait(true);
            _run.PaymentError = error ?? _run.PaymentError;
            // Die Rechnung ist bezahlt: Beleg und Rückgeld bleiben stehen, nichts Wartendes beginnt die nächste.
            if (paid)
            {
                _run.Failed |= step.IsArticle;
                _show(null);
                step.Miss();
                return _problem();
            }
        }

        _show(null);
        if (_run.Halted && (step.IsArticle || step.Books))
        {
            _run.Failed = true;
            step.Miss();
            return _problem();
        }

        try
        {
            await _prepare().ConfigureAwait(true);
            if (!step.AtRegister())
            {
                _run.Failed |= step.IsArticle;
                step.Miss();
                return _problem();
            }

            entry.Done = await step.Book().ConfigureAwait(true);
        }
        catch (Exception error)
        {
            // Sonst verwürfe die Reihe alle wartenden Schritte ohne Meldung.
            AppLog.Current.BillStepFailed(error);
            if (step.IsArticle)
            {
                _run.Failed = true;
                _show(_failed);
                step.Miss();
            }
            else
            {
                step.Failed?.Invoke();
            }

            return _problem();
        }

        _run.Failed |= !entry.Done && step.IsArticle;
        // Ein Artikel nennt sich selbst; alles andere, wenn die Kassa während des Buchens gewechselt hat.
        if (!entry.Done && !step.IsArticle && !step.AtRegister())
        {
            step.Miss();
        }

        return _problem();
    }
}
