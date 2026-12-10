using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Anzahlung auf einen Termin kassieren (T-265) ----------
public partial class PosViewModel
{
    /// <summary>
    /// „Anzahlung kassieren …“ aus dem Termin: fragt den Betrag ab (vorbelegt mit dem Vorschlag des Servers) und legt eine eigene Rechnung mit genau der
    /// Anzahlungszeile an. Nur mit Verbindung; ein Ersatzbeleg ist dafür nicht vorgesehen.
    /// </summary>
    public async Task AddDepositAsync(AppointmentDto appointment)
    {
        if (Register is null)
        {
            return;
        }

        // Vor dem Kassenwechsel: Er verwirft die gezeigte Rechnung samt Sperre und lokaler Ersatzrechnung.
        if (CardBlocks())
        {
            return;
        }

        if (IsSubstitute)
        {
            Error = T(TextKeys.Keys.Pos.RegisterDeposit.SubstituteOpen);
            return;
        }

        if (_api.IsOffline)
        {
            Error = T(TextKeys.Keys.Pos.RegisterDeposit.NeedsConnection);
            return;
        }

        if (Register.LocationId != appointment.LocationId && Registers.FirstOrDefault(r => r.LocationId == appointment.LocationId) is { } other)
        {
            Register = other;
        }

        if (!await ConfirmDiscardInvoiceInputAsync().ConfigureAwait(true))
        {
            return;
        }

        var offer = await _api.GetAsync<RegisterDepositDto>($"api/appointments/{appointment.Id}/deposit/register").ConfigureAwait(true);
        if (offer.Value is not { CanCollect: true } deposit)
        {
            Error = offer.Error ?? T(TextKeys.Keys.Pos.RegisterDeposit.NotPossible);
            return;
        }

        if (await AskDepositAmountAsync(appointment, deposit).ConfigureAwait(true) is not { } amount)
        {
            return;
        }

        var created = await _api.PostAsync<BillDto>("api/pos/bills", new BillInput(Register.Id, appointment.CustomerId, [])).ConfigureAwait(true);
        if (created.Value is not { } bill)
        {
            Error = created.Error;
            return;
        }

        var result = await _api.PostAsync<BillDto>($"api/pos/bills/{bill.Id}/lines",
            new BillLineInput(BillLineKind.Deposit, appointment.Id, null, 1, amount, 0, null, null, null, null, null)).ConfigureAwait(true);
        if (result.Value is not null)
        {
            Receipt = null;
            await ShowBillAsync(result).ConfigureAwait(true);
            return;
        }

        // Ohne Zeile bliebe eine leere Rechnung unter den offenen stehen.
        var removed = await _api.DeleteAsync<object>($"api/pos/bills/{bill.Id}").ConfigureAwait(true);
        if (removed.Error is null)
        {
            await ShowBillAsync(result).ConfigureAwait(true);
            return;
        }

        // Scheitert auch das Entfernen, zeigt die Kassa die leere Rechnung, damit sie sich verwerfen lässt.
        Receipt = null;
        await ShowBillAsync(created).ConfigureAwait(true);
        Error = T(TextKeys.Keys.Pos.RegisterDeposit.EmptyBillRemains, new { reason = result.Error ?? removed.Error });
    }

    /// <summary>Der Betrag aus der Rückfrage, über 0 und höchstens der Preis; <c>null</c> bei Abbruch.</summary>
    private async Task<decimal?> AskDepositAmountAsync(AppointmentDto appointment, RegisterDepositDto deposit)
    {
        var price = Money.Format(deposit.Price, deposit.Currency);
        var message = T(TextKeys.Keys.Pos.RegisterDeposit.Message, new { guest = appointment.CustomerName, price });
        var input = deposit.SuggestedAmount is { } suggested ? Money.Input(suggested, deposit.Currency) : "";
        while (true)
        {
            var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Pos.RegisterDeposit.Title), message, T(TextKeys.Keys.Pos.RegisterDeposit.Confirm),
                IsDestructive: false, InputLabel: T(TextKeys.Keys.Pos.RegisterDeposit.AmountLabel), InputText: input)).ConfigureAwait(true);
            if (!answer.IsConfirmed)
            {
                return null;
            }

            input = answer.Input?.Trim() ?? "";
            if (Money.Parse(input) is { } amount && amount > 0 && amount <= deposit.Price)
            {
                return amount;
            }

            message = T(TextKeys.Keys.Pos.RegisterDeposit.AmountInvalid, new { price });
        }
    }
}
