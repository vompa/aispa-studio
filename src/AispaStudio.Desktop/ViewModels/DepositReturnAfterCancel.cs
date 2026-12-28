using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Wie die Rückgabe einer Anzahlung ausging.</summary>
internal enum DepositReturnState
{
    Returned,
    AlreadyDone,
    NotReturned,
    Unclear,
}

/// <summary>
/// Eine Anzahlung nach der Absage: Zustand, Zeile für die Meldung und, wenn Geld zurückging, der Betrag, sein Baranteil und sein an der Kassa mit Karte bezahlter Teil
/// laut Storno-Beleg.
/// </summary>
internal sealed record DepositReturnOutcome(DepositReturnState State, string Line, decimal Amount = 0, decimal Cash = 0, bool Online = false, decimal Card = 0);

/// <summary>
/// Das Ergebnis aller gewählten Rückgaben; hier entstehen für jede Maske Titel, Text, Schwere und Toast. <paramref name="Rest"/> nennt, was bezahlt bleibt.
/// </summary>
internal sealed record DepositReturnReport(IReadOnlyList<DepositReturnOutcome> Outcomes, string? Rest, string Currency, ITranslator Translator)
{
    /// <summary>Etwas ging nicht zurück oder sein Stand ist unklar.</summary>
    public bool Failed => Outcomes.Any(o => o.State is DepositReturnState.NotReturned or DepositReturnState.Unclear);

    /// <summary>Geld ist vielleicht schon zurück: die Absage lässt sich nicht mehr mit „Rückgängig“ zurücknehmen.</summary>
    public bool MayHaveMovedMoney => Outcomes.Any(o => o.State != DepositReturnState.NotReturned);

    public string Title => Translator.Translate(Failed ? TextKeys.Keys.Appointment.DepositReturn.TitleOpen : TextKeys.Keys.Appointment.DepositReturn.Title);

    public string Text => string.Join('\n', Rest is null ? Outcomes.Select(o => o.Line) : Outcomes.Select(o => o.Line).Append(Rest));

    /// <summary>Nur wenn genau eine Anzahlung ganz zurückging und nichts mehr zu tun ist; sonst <c>null</c> und die Meldung bleibt stehen.</summary>
    public string? Toast => Rest is null && Outcomes is [{ State: DepositReturnState.Returned, Cash: 0, Card: 0 } one]
        ? Translator.Translate(one.Online ? TextKeys.Keys.Appointment.DepositReturn.ToastOnline : TextKeys.Keys.Appointment.DepositReturn.Toast,
            new { amount = Money.Format(one.Amount, Currency) })
        : null;
}

/// <summary>
/// Gibt nach einer Absage die in der Rückfrage gewählten Anzahlungen zurück (T-274), eine nach der anderen über „Anzahlung retournieren“; der Server prüft Recht und
/// Frist. Die Absage bleibt, auch wenn die Rückgabe scheitert. <paramref name="currency"/>: Währung des Standorts.
/// </summary>
internal sealed class DepositReturnAfterCancel(IWorkstationApi api, ITranslator text, string currency)
{
    /// <param name="cancelled">Die hier stornierten Termine; für andere wird nichts zurückgegeben.</param>
    /// <param name="rest">Bezahlt, aber nicht zur Wahl gestanden.</param>
    /// <param name="date">Datum je Zeile, wenn es mehrere Termine sind.</param>
    /// <param name="queued">Die Absage ist nur vorgemerkt.</param>
    public async Task<DepositReturnReport> RunAsync(IReadOnlyList<ReturnableDeposit> chosen, IReadOnlySet<Guid> cancelled, decimal rest = 0,
        Func<DateTimeOffset, string>? date = null, bool queued = false)
    {
        var outcomes = new List<DepositReturnOutcome>();
        foreach (var deposit in chosen)
        {
            var outcome = queued ? Not(TextKeys.Keys.Appointment.DepositReturn.Queued, deposit)
                : !cancelled.Contains(deposit.AppointmentId) ? Not(TextKeys.Keys.Appointment.DepositReturn.NotCancelled, deposit)
                : await ReturnAsync(deposit).ConfigureAwait(true);
            outcomes.Add(date is null ? outcome : outcome with { Line = $"{date(deposit.Start)}: {outcome.Line}" });
        }

        return Report(outcomes, rest);
    }

    /// <summary>Die Antwort auf die Absage selbst ging verloren: Ob storniert wurde, ist unklar, zurückgegeben wurde nichts.</summary>
    public DepositReturnReport CancelUnclear(IReadOnlyList<ReturnableDeposit> chosen) => Report(
        [.. chosen.Select(d => new DepositReturnOutcome(DepositReturnState.Unclear, Line(TextKeys.Keys.Appointment.DepositReturn.CancelUnclear, d.Amount)))], 0);

    /// <summary>Ohne Antwort oder mit einem Fehler des Servers kann die Änderung trotzdem gespeichert sein.</summary>
    public static bool IsUnknown(HttpStatusCode status) => status is 0 or >= HttpStatusCode.InternalServerError;

    private DepositReturnReport Report(List<DepositReturnOutcome> outcomes, decimal rest) =>
        new(outcomes, rest > 0 ? Line(TextKeys.Keys.Appointment.DepositReturn.Rest, rest) : null, currency, text);

    private string Line(string key, decimal amount) => text.Translate(key, new { amount = Money.Format(amount, currency) });

    private DepositReturnOutcome Not(string key, ReturnableDeposit deposit) => new(DepositReturnState.NotReturned, Line(key, deposit.Amount));

    private async Task<DepositReturnOutcome> ReturnAsync(ReturnableDeposit deposit)
    {
        var result = await api.PostAsync<ReceiptDto>($"api/appointments/{deposit.AppointmentId}/deposit-return",
            new DepositReturnRequest(text.Translate(TextKeys.Keys.Appointment.DepositReturn.Reason), AfterTimelyCancellation: true, deposit.ReceiptId))
            .ConfigureAwait(true);
        if (result.Value is { } receipt)
        {
            return Returned(receipt, deposit.Online, deposit.Terminal);
        }

        return result.Status switch
        {
            HttpStatusCode.Gone => new(DepositReturnState.AlreadyDone, Line(TextKeys.Keys.Appointment.DepositReturn.AlreadyDone, deposit.Amount)),
            HttpStatusCode.NotFound => Not(TextKeys.Keys.Appointment.DepositReturn.NotFound, deposit),
            var status when IsUnknown(status) => new(DepositReturnState.Unclear, Line(TextKeys.Keys.Appointment.DepositReturn.Unclear, deposit.Amount)),
            _ => new(DepositReturnState.NotReturned, text.Translate(TextKeys.Keys.Appointment.DepositReturn.Failed,
                new { amount = Money.Format(deposit.Amount, currency), reason = result.Error ?? "" })),
        };
    }

    /// <summary>
    /// Was nach dem Storno-Beleg zu sagen ist. Bar ist auszuzahlen; eine Kartenzahlung an der Kassa (online erstattet der Zahlungsanbieter) ist erst am
    /// Kartenterminal gutzuschreiben, von Hand oder, angebunden (<paramref name="terminal"/>), mit der Karte des Gastes.
    /// </summary>
    public DepositReturnOutcome Returned(ReceiptDto receipt, bool online, bool terminal)
    {
        // Betrag und Baranteil wie auf dem Storno-Beleg (Bargeld wird z. B. in CHF gerundet).
        var total = -receipt.Payments.Sum(p => p.Amount);
        var cash = -receipt.Payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var card = online ? 0 : -receipt.Payments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount);
        var key = online ? TextKeys.Keys.Appointment.DepositReturn.LineOnline
            : card != 0 && terminal ? TextKeys.Keys.Appointment.DepositReturn.LineCardTerminal
            : card != 0 ? TextKeys.Keys.Appointment.DepositReturn.LineCard
            : cash == 0 ? TextKeys.Keys.Appointment.DepositReturn.Line
            : cash == total ? TextKeys.Keys.Appointment.DepositReturn.LineCash
            : TextKeys.Keys.Appointment.DepositReturn.LinePartCash;
        var line = text.Translate(key, new
        {
            amount = Money.Format(total, currency),
            cash = Money.Format(cash, currency),
            card = Money.Format(card, currency),
            receipt = $"{receipt.RegisterCode} Nr. {receipt.Number}",
        });
        if (card != 0 && cash != 0)
        {
            line = $"{line} {Line(TextKeys.Keys.Appointment.DepositReturn.AlsoCash, cash)}";
        }

        return new DepositReturnOutcome(DepositReturnState.Returned, line, total, cash, online, card);
    }
}
