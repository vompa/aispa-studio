using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.Services;

/// <summary>
/// Steuert ein Kartenterminal im Netz am Empfang (Anbieter „Local“, ADR 0034): holt Zahlungen, Stornos und Gutschriften beim Server ab,
/// führt sie am Gerät aus und meldet das Ergebnis. Läuft nur auf dem PC, der in den Geräte-Einstellungen dafür gewählt ist,
/// damit nie zwei PCs denselben Auftrag ans Gerät schicken.
/// </summary>
public sealed partial class TerminalAgent(IWorkstationApi api, Guid terminalId, ICardTerminalDriver driver, TimeSpan? interval = null,
    ITranslator? translator = null) : LocalizedViewModel(translator, nameof(Status)), IAsyncDisposable
{
    private readonly HashSet<Guid> _done = [];
    private readonly Dictionary<Guid, CardTerminalResult> _unreported = [];
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;
    private string? _status;

    public Guid TerminalId => terminalId;

    /// <summary>Zuletzt Erlebtes für die Anzeige, z. B. „Zahlung 89,00 € genehmigt“.</summary>
    public string Status
    {
        get => _status ?? T(TextKeys.Keys.Devices.Terminal.Waiting);
        private set => SetProperty(ref _status, value);
    }

    /// <summary>Ausgang ungewiss (Verbindung während der Zahlung abgebrochen): an der Kasse prüfen, nicht automatisch melden.</summary>
    [ObservableProperty]
    public partial bool NeedsAttention { get; private set; }

    /// <summary>Auf dem Oberflächen-Thread starten; gewartet wird asynchron, damit Status und Hinweis direkt angezeigt werden können.</summary>
    public void Start() => _loop ??= RunAsync(_stop.Token);

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await PollOnceAsync(ct).ConfigureAwait(true);
                await Task.Delay(interval ?? TimeSpan.FromSeconds(2), ct).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>Ein Durchgang: alle offenen Aufträge nacheinander (ein Gerät kann nur eine Zahlung zugleich).</summary>
    public async Task PollOnceAsync(CancellationToken ct)
    {
        // Ergebnisse, die der Server noch nicht bekommen hat (z. B. Netz weg), zuerst nachmelden.
        foreach (var (id, open) in _unreported.ToList())
        {
            if ((await api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{id}/result", open, ct).ConfigureAwait(true)).Ok)
            {
                _unreported.Remove(id);
            }
        }

        var jobs = await api.GetAsync<List<CardPaymentDto>>($"api/pos/terminals/{terminalId}/jobs", ct).ConfigureAwait(true);
        foreach (var job in jobs.Value ?? [])
        {
            // Jeder Auftrag geht höchstens einmal ans Gerät; ein zweites Mal könnte doppelt abbuchen.
            if (!_done.Add(job.Id))
            {
                continue;
            }

            var texts = TextsFor(job.Status);
            CardTerminalResult result;
            try
            {
                Status = Text(texts.Running, job);
                result = job.Status switch
                {
                    CardPaymentStatus.ReversalPending => await driver.ReverseAsync(job.Reference, ct).ConfigureAwait(true),
                    CardPaymentStatus.RefundPending => await driver.RefundAsync(job.Amount, ct).ConfigureAwait(true),
                    _ => await driver.PayAsync(job.Amount, ct).ConfigureAwait(true),
                };
            }
            catch (TerminalUnreachableException ex)
            {
                // Nichts ans Gerät geschickt: sicher als nicht genehmigt melden.
                result = new(false, ex.Message, null, null, null, null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                NeedsAttention = true;
                Status = Text(texts.Interrupted, job);
                continue;
            }

            var reported = await api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{job.Id}/result", result, ct).ConfigureAwait(true);
            if (!reported.Ok && reported.Status == 0)
            {
                _unreported[job.Id] = result;
            }

            Status = reported.Ok
                ? Text(result.Approved ? texts.Done : texts.NotDone, job)
                : T(TextKeys.Keys.Devices.Terminal.ReportFailed, new { error = reported.Error ?? "" });
        }
    }

    /// <summary>Ganze Sätze je Art des Auftrags (Zahlung, Storno, Gutschrift).</summary>
    private static (string Running, string Done, string NotDone, string Interrupted) TextsFor(CardPaymentStatus status) => status switch
    {
        CardPaymentStatus.ReversalPending => (TextKeys.Keys.Devices.Terminal.Reversal.Running, TextKeys.Keys.Devices.Terminal.Reversal.Done,
            TextKeys.Keys.Devices.Terminal.Reversal.NotDone, TextKeys.Keys.Devices.Terminal.Reversal.Interrupted),
        CardPaymentStatus.RefundPending => (TextKeys.Keys.Devices.Terminal.Refund.Running, TextKeys.Keys.Devices.Terminal.Refund.Done,
            TextKeys.Keys.Devices.Terminal.Refund.NotDone, TextKeys.Keys.Devices.Terminal.Refund.Interrupted),
        _ => (TextKeys.Keys.Devices.Terminal.Payment.Running, TextKeys.Keys.Devices.Terminal.Payment.Done,
            TextKeys.Keys.Devices.Terminal.Payment.NotDone, TextKeys.Keys.Devices.Terminal.Payment.Interrupted),
    };

    private string Text(string key, CardPaymentDto job) => T(key, new { amount = Money.Format(job.Amount) });

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(true);
        if (_loop is not null)
        {
            try
            {
                await _loop.ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _stop.Dispose();
    }
}
