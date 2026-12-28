using System.Net;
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
    private readonly Dictionary<(Guid Payment, CardPaymentStatus Job), (Guid Claim, CardTerminalResult Result)> _unreported = [];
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
        foreach (var (key, open) in _unreported.ToList())
        {
            if ((await ReportAsync(key, open.Claim, open.Result, ct).ConfigureAwait(true)).Value is { } caughtUp)
            {
                Status = Outcome(key.Job, caughtUp);
            }
        }

        var jobs = await api.GetAsync<List<CardPaymentDto>>($"api/pos/terminals/{terminalId}/jobs", ct).ConfigureAwait(true);
        foreach (var job in jobs.Value ?? [])
        {
            // Solange zu dieser Zahlung etwas nachzumelden ist, kein neuer Auftrag: sonst träfe die alte Meldung den neuen.
            if (_unreported.Keys.Any(k => k.Payment == job.Id) || await ClaimAsync(job, ct).ConfigureAwait(true) is not { } claim)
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

            var reported = await ReportAsync((job.Id, job.Status), claim, result, ct).ConfigureAwait(true);
            Status = reported.Value is { } booked
                ? Outcome(job.Status, booked)
                : T(TextKeys.Keys.Devices.Terminal.ReportFailed, new { error = reported.Error ?? "" });
        }
    }

    /// <summary>
    /// Der Server merkt „am Gerät“, bevor gesendet wird: jeder Auftrag geht höchstens einmal ans Gerät, auch nach einem Neustart der App; ein zweites Mal
    /// könnte doppelt abbuchen. Storno und Gutschrift tragen die Id ihrer Zahlung.
    /// </summary>
    private async Task<Guid?> ClaimAsync(CardPaymentDto job, CancellationToken ct)
    {
        var claim = Guid.NewGuid();
        var claimed = await api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{job.Id}/claim", new CardTerminalClaim(job.Status, claim), ct)
            .ConfigureAwait(true);
        if (claimed.Ok)
        {
            return claimed.Value?.Status is CardPaymentStatus.PaymentSent or CardPaymentStatus.ReversalSent or CardPaymentStatus.RefundSent ? claim : null;
        }

        // Ohne klares Ja nichts senden. Die Meldung mit der eigenen Kennung trifft nur die eigene Übernahme, falls sie angekommen ist.
        if (!IsFinal(claimed.Status))
        {
            _unreported[(job.Id, job.Status)] = (claim, new(false, "Nicht an das Gerät geschickt: die Verbindung war unterbrochen.", null, null, null, null));
        }

        return null;
    }

    /// <summary>Ergebnis melden und bei jedem Fehlschlag merken, außer der Server lehnt es endgültig ab.</summary>
    private async Task<ApiResult<CardPaymentDto>> ReportAsync((Guid Payment, CardPaymentStatus Job) key, Guid claim, CardTerminalResult result,
        CancellationToken ct)
    {
        var reported = await api.PostAsync<CardPaymentDto>($"api/pos/card-payments/{key.Payment}/result", new CardTerminalReport(key.Job, claim, result), ct)
            .ConfigureAwait(true);
        if (reported.Ok || IsFinal(reported.Status))
        {
            _unreported.Remove(key);
        }
        else
        {
            _unreported[key] = (claim, result);
        }

        return reported;
    }

    private static bool IsFinal(HttpStatusCode status) => status is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or HttpStatusCode.Conflict;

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

    /// <summary>Angezeigt wird, was der Server verzeichnet hat, nicht was dieses Gerät gemeldet hat.</summary>
    private string Outcome(CardPaymentStatus job, CardPaymentDto booked)
    {
        // Genehmigt, aber die Rechnung ist schon abgeschlossen: die Karte ist belastet, bis das Storno durch ist.
        if (job == CardPaymentStatus.Pending && booked is { Status: CardPaymentStatus.ReversalPending, Message: { } message })
        {
            return message;
        }

        // Die Meldung hat nichts bewirkt, der Auftrag steht noch oder schon wieder an.
        if (booked.Status is CardPaymentStatus.Pending or CardPaymentStatus.ReversalPending or CardPaymentStatus.RefundPending
            or CardPaymentStatus.PaymentSent or CardPaymentStatus.ReversalSent or CardPaymentStatus.RefundSent)
        {
            return T(TextKeys.Keys.Devices.Terminal.Waiting);
        }

        var done = (job, booked.Status) is (CardPaymentStatus.Pending, CardPaymentStatus.Approved)
            or (CardPaymentStatus.ReversalPending, CardPaymentStatus.Reversed)
            or (CardPaymentStatus.RefundPending, CardPaymentStatus.Refunded);
        var texts = TextsFor(job);
        return Text(done ? texts.Done : texts.NotDone, booked);
    }

    private string Text(string key, CardPaymentDto job) => T(key, new { amount = Money.Format(job.Amount, null) });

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
