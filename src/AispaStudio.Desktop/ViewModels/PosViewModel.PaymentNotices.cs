using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

public sealed partial class PosViewModel
{
    private readonly OpenPayments _openPayments;

    /// <summary>Erfolge von Zahlungen, deren Beleg nicht zu sehen ist; nur das Schließen leert sie, denn sie nennen das Rückgeld.</summary>
    [ObservableProperty]
    public partial string? PaidNotice { get; private set; }

    /// <summary>Je Zahlung mit unbekanntem Ausgang eine Zeile.</summary>
    [ObservableProperty]
    public partial string? UnclearPayment { get; private set; }

    [ObservableProperty]
    public partial string? UnclearTitle { get; private set; }

    /// <summary>Nennt die Rechnung, zu der der Knopf führt; ohne eine andere als die gezeigte kein Knopf.</summary>
    [ObservableProperty]
    public partial string? UnclearAction { get; private set; }

    [RelayCommand]
    private void ClosePaidNotice() => _openPayments.ClosePaid();

    [RelayCommand]
    private void CloseUnclearPayment() => _openPayments.Hide();

    internal void ShowPayments()
    {
        var shown = _openPayments.Shown.ToList();
        PaidNotice = _openPayments.Paid.Count == 0 ? null : string.Join(Environment.NewLine, _openPayments.Paid);
        UnclearPayment = shown.Count == 0 ? null : string.Join(Environment.NewLine, shown.Select(Line));
        UnclearTitle = shown.Exists(p => p.State == OpenPaymentState.Unclear) ? T(TextKeys.Keys.Pos.View.PayUnclear.Title)
            : shown.Exists(p => p.State == OpenPaymentState.NotBooked) ? T(TextKeys.Keys.Pos.View.PayNotBooked.Title)
            : T(TextKeys.Keys.Pos.View.PayDiscarded.Title);
        UnclearAction = PaymentToOpen?.OpenLabel;
    }

    private OpenPayment? PaymentToOpen =>
        _openPayments.Shown.FirstOrDefault(p => p.State != OpenPaymentState.Discarded && (p.BillId != Bill?.Id || !IsCheckout));

    private string Line(OpenPayment payment)
    {
        var values = new { name = payment.Name, amount = payment.Amount };
        return payment.State switch
        {
            OpenPaymentState.NotBooked when payment.CardApproved => T(TextKeys.Keys.Pos.View.PayNotBooked.Card, values),
            OpenPaymentState.Unclear when payment.CardApproved => T(TextKeys.Keys.Pos.View.PayUnclear.Card, values),
            OpenPaymentState.NotBooked => T(TextKeys.Keys.Pos.View.PayNotBooked.Line, values),
            OpenPaymentState.Discarded => T(TextKeys.Keys.Pos.View.PayDiscarded.Line, values),
            _ => T(TextKeys.Keys.Pos.View.PayUnclear.Line, values),
        };
    }

    /// <summary>Vor dem Senden: der fällige Betrag samt Trinkgeld, bei reiner Barzahlung abzüglich Barzahlungsrabatt, in der Währung dieser Kassa.</summary>
    private OpenPayment StartPaymentRecord(BillDto bill, List<PaymentInput> payments, decimal tip)
    {
        var register = Registers.FirstOrDefault(r => r.Id == bill.RegisterId);
        var cashOnly = payments.Count > 0 && payments.All(p => p.Method == PaymentMethod.Cash);
        var due = bill.Open - (cashOnly ? bill.CashDiscount : 0) + tip;
        var name = T(TextKeys.Keys.Pos.View.PayUnclear.Bill, new { guest = bill.CustomerName ?? T(TextKeys.Keys.Pos.View.PayUnclear.NoGuest), register = register?.Code });
        var openLabel = bill.CustomerName is { } guest
            ? T(TextKeys.Keys.Pos.View.PayUnclear.OpenGuest, new { guest })
            : T(TextKeys.Keys.Pos.View.PayUnclear.OpenRegister, new { register = register?.Code });
        return _openPayments.Start(bill.Id, bill.RegisterId, name, openLabel, Money.Format(due, CurrencyOfRegister(bill.RegisterId)), bill.ReceiptIds,
            payments.Exists(p => p.CardPaymentId is not null));
    }

    private string CurrencyOfRegister(Guid registerId) =>
        Money.CurrencyOf(Registers.FirstOrDefault(r => r.Id == registerId)?.Country ?? FiscalCountry.AT);

    /// <summary>
    /// Den Stand aller offenen Zahlungen laden: nach jedem gelungenen Laden der Tagesliste, bei Rückkehr der Verbindung und nach einer Ablehnung. Bewusst
    /// kein Schritt der Reihe: Der entfiele, wenn währenddessen eine andere Zahlung gelingt. Nur die angezeigte Kassa prüft.
    /// </summary>
    internal async Task CheckPaymentsAsync()
    {
        if (_openPayments.Desk != this)
        {
            return;
        }

        foreach (var payment in _openPayments.ToCheck())
        {
            // Zwei Anstöße zugleich prüfen dieselbe Zahlung nur einmal; kam währenddessen ein neuer Anlass, lädt die laufende Prüfung noch einmal.
            if (payment.IsChecking)
            {
                continue;
            }

            payment.IsChecking = true;
            try
            {
                int version;
                do
                {
                    version = payment.Version;
                    await CheckPaymentAsync(payment, version).ConfigureAwait(true);
                }
                while (payment.Version != version && _openPayments.Contains(payment) && payment.State != OpenPaymentState.Sending);
            }
            finally
            {
                payment.IsChecking = false;
            }
        }
    }

    private Task CheckAtDeskAsync() => _openPayments.Desk?.CheckPaymentsAsync() ?? Task.CompletedTask;

    /// <summary>Gebucht heißt: ein neuer Beleg. Eine offene Rechnung ist kein Ergebnis, der Server kann noch buchen.</summary>
    private async Task CheckPaymentAsync(OpenPayment payment, int version)
    {
        bool Outdated() => !_openPayments.Contains(payment) || payment.State == OpenPaymentState.Sending || payment.Version != version;

        var result = await _api.GetAsync<BillDto>($"api/pos/bills/{payment.BillId}").ConfigureAwait(true);
        if (Outdated())
        {
            return;
        }

        var receiptId = result.Value?.ReceiptIds.Except(payment.ReceiptsBefore).FirstOrDefault() ?? Guid.Empty;
        if (receiptId != Guid.Empty)
        {
            var receipt = await _api.GetAsync<ReceiptDto>($"api/pos/receipts/{receiptId}").ConfigureAwait(true);
            if (Outdated() || receipt.Value is not { } booked)
            {
                return;
            }

            var currency = CurrencyOfRegister(payment.RegisterId);
            _openPayments.Remove(payment);
            _openPayments.AddPaid(T(TextKeys.Keys.Pos.View.PayBooked,
                new { name = payment.Name, amount = Money.Format(booked.Total + booked.Tip, currency), number = booked.Number, change = Money.Format(booked.Change, currency) }));
        }
        else if (result.Status == System.Net.HttpStatusCode.NotFound || result.Value is { Status: BillStatus.Settled, Lines.Count: 0 })
        {
            _openPayments.Discarded(payment);
        }
        else
        {
            if (result.Value is { Status: BillStatus.Open } open)
            {
                _openPayments.StillOpen(payment, open.Cards?.Any(c => c.Status == CardPaymentStatus.Approved) == true);
                if (Bill?.Id == open.Id)
                {
                    AttachCard(open);
                }
            }

            return;
        }

        // Die Ablehnung eines weiteren Versuchs („schon bezahlt“) ist damit beantwortet.
        if (payment.Rejection is not null && Error == payment.Rejection)
        {
            Error = null;
        }

        if (Bill?.Id == payment.BillId)
        {
            await CloseSettledBillAsync(result.Value).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Die gezeigte Rechnung ist bezahlt oder weg: Sie bleibt nicht zum Kassieren stehen. Nur eine Karte, die der Server noch ohne Beleg führt, oder eine
    /// am Terminal wartende hält sie fest (ADR 0034).
    /// </summary>
    private async Task CloseSettledBillAsync(BillDto? bill)
    {
        foreach (var entry in Payments.Where(p => p.IsApproved && bill?.Cards?.Any(c => c.Id == p.CardPayment!.Id) != true))
        {
            entry.CardPayment = null;
        }

        if (Payments.Any(p => p.IsLocked))
        {
            return;
        }

        SetBill(null);
        await LoadDayAsync().ConfigureAwait(true);
    }

    /// <summary>Eine wartende oder genehmigte Kartenzahlung der Rechnung steht an ihrer Kartenzeile, auch nach Personen- oder Kassenwechsel.</summary>
    private void AttachCard(BillDto? bill)
    {
        if (bill?.Cards is not [var card, ..] || Payments.FirstOrDefault(p => p.IsCard) is not { IsLocked: false } entry)
        {
            return;
        }

        entry.Amount = Money.Input(card.Amount, Currency);
        entry.CardPayment = card;
        UpdateCover();
        if (entry.IsWaiting)
        {
            _ = FollowCardPaymentAsync(entry);
        }
    }

    /// <summary>Zurück zur Rechnung einer offenen Zahlung, auch nach Parken oder Kassenwechsel.</summary>
    [RelayCommand]
    private async Task OpenPaymentBillAsync()
    {
        if (PaymentToOpen is not { } payment)
        {
            return;
        }

        await CheckPaymentsAsync().ConfigureAwait(true);
        if (!_openPayments.Contains(payment) || payment.State == OpenPaymentState.Discarded)
        {
            return;
        }

        Mode = PosMode.Checkout;
        await OpenBillByIdAsync(payment.BillId).ConfigureAwait(true);
    }
}
