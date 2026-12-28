namespace AispaStudio.Desktop.ViewModels;

/// <summary>Stand einer Zahlung, zu deren Ausgang die Kassa noch nichts weiß.</summary>
public enum OpenPaymentState
{
    /// <summary>Die Anfrage läuft; der Stand wird nicht geprüft und nicht gezeigt.</summary>
    Sending,

    /// <summary>Es kam keine Antwort.</summary>
    Unclear,

    /// <summary>Die Rechnung war beim Prüfen noch offen; der Server kann trotzdem noch buchen.</summary>
    NotBooked,

    /// <summary>Klar abgelehnt, der Stand der Rechnung ist noch zu prüfen; wird nicht gezeigt.</summary>
    Rejected,

    /// <summary>Die Rechnung gibt es nicht mehr, ohne Beleg; steht da, bis die Meldung geschlossen wird.</summary>
    Discarded,
}

/// <summary>Eine Zahlung je Rechnung.</summary>
/// <param name="name">Gast und Kassa, so steht sie in der Leiste.</param>
/// <param name="openLabel">Beschriftung des Knopfs, der zu dieser Rechnung führt.</param>
/// <param name="amount">Der fällige Betrag, wie er beim Senden galt.</param>
/// <param name="receiptsBefore">Belege der Rechnung vor dem ersten Versuch; nur ein neuer Beleg heißt „gebucht“.</param>
public sealed class OpenPayment(Guid billId, Guid registerId, string name, string openLabel, string amount, IReadOnlyList<Guid> receiptsBefore)
{
    public Guid BillId => billId;

    public Guid RegisterId => registerId;

    public string Name => name;

    public string OpenLabel => openLabel;

    public string Amount { get; internal set; } = amount;

    public IReadOnlyList<Guid> ReceiptsBefore => receiptsBefore;

    public OpenPaymentState State { get; internal set; }

    /// <summary>Zählt die Bezahlversuche; nur der jüngste bestimmt den Stand aus seiner Antwort.</summary>
    public int Attempt { get; internal set; }

    /// <summary>Zählt jeden Anlass zur Prüfung; eine Antwort der Prüfung von davor gilt nicht.</summary>
    public int Version { get; internal set; }

    /// <summary>Zu dieser Rechnung ist eine Kartenzahlung am Terminal genehmigt, noch ohne Beleg.</summary>
    public bool CardApproved { get; internal set; }

    /// <summary>Ein früherer Versuch blieb ohne Antwort; eine Ablehnung des nächsten sagt dann nichts über ihn.</summary>
    internal bool WasUnclear { get; set; }

    /// <summary>Die Fehlermeldung des abgelehnten Versuchs.</summary>
    internal string? Rejection { get; set; }

    internal bool IsHidden { get; set; }

    internal bool IsChecking { get; set; }
}

/// <summary>
/// Offene Zahlungen und Erfolge ohne sichtbaren Beleg, je Arbeitsplatz (T-519): Sie überstehen den Personenwechsel, bei dem die Kassa neu entsteht,
/// aber keinen Neustart der App.
/// </summary>
public sealed class OpenPayments
{
    private readonly List<OpenPayment> _items = [];
    private readonly List<string> _paid = [];

    /// <summary>Die Kassa, die gerade anzeigt; die zuletzt angemeldete gewinnt, nur sie prüft.</summary>
    public PosViewModel? Desk { get; set; }

    public IEnumerable<OpenPayment> Shown => _items.Where(p => p.State is not (OpenPaymentState.Sending or OpenPaymentState.Rejected) && !p.IsHidden);

    public IReadOnlyList<string> Paid => _paid;

    /// <summary>Vor dem Senden; ein zweiter Versuch an derselben Rechnung behält die Belege von vor dem ersten.</summary>
    public OpenPayment Start(Guid billId, Guid registerId, string name, string openLabel, string amount, IReadOnlyList<Guid> receipts, bool cardApproved)
    {
        var payment = _items.Find(p => p.BillId == billId);
        if (payment is null)
        {
            payment = new(billId, registerId, name, openLabel, amount, receipts);
            _items.Add(payment);
        }

        payment.Amount = amount;
        payment.CardApproved = cardApproved;
        payment.Attempt++;
        payment.Version++;
        Set(payment, OpenPaymentState.Sending);
        return payment;
    }

    /// <summary>Zum Versuch <paramref name="attempt"/> blieb die Antwort aus; er kann noch buchen, auch wenn schon neu versucht wird.</summary>
    public void Unclear(OpenPayment payment, int attempt)
    {
        payment.WasUnclear = true;
        payment.IsHidden = false;
        payment.Version++;
        if (payment.Attempt == attempt)
        {
            Set(payment, OpenPaymentState.Unclear);
        }
    }

    /// <summary>Der Server hat klar abgelehnt; der Stand der Rechnung wird trotzdem geprüft.</summary>
    public void Rejected(OpenPayment payment) => Set(payment, payment.WasUnclear ? OpenPaymentState.Unclear : OpenPaymentState.Rejected);

    /// <summary>Ein anderer Aufruf zu dieser Rechnung wurde abgelehnt: neu prüfen. Liefert, ob es zu ihr eine Zahlung gibt.</summary>
    public bool Recheck(Guid billId, string? rejection)
    {
        if (_items.Find(p => p.BillId == billId) is not { } payment)
        {
            return false;
        }

        payment.Version++;
        payment.Rejection = rejection;
        return true;
    }

    /// <summary>Die Rechnung ist offen: Nach einer unklaren Zahlung bleibt der Vorgang stehen, nach einer bloß abgelehnten ist nichts offen.</summary>
    public void StillOpen(OpenPayment payment, bool cardApproved)
    {
        if (!payment.WasUnclear)
        {
            Remove(payment);
            return;
        }

        payment.CardApproved = cardApproved;
        Set(payment, OpenPaymentState.NotBooked);
    }

    public void Discarded(OpenPayment payment)
    {
        payment.IsHidden = false;
        Set(payment, OpenPaymentState.Discarded);
    }

    public void Remove(OpenPayment payment)
    {
        if (_items.Remove(payment))
        {
            Desk?.ShowPayments();
        }
    }

    public bool Contains(OpenPayment payment) => _items.Contains(payment);

    /// <summary>Zeigt Ausgeblendetes wieder und liefert, was zu prüfen ist.</summary>
    public IReadOnlyList<OpenPayment> ToCheck()
    {
        foreach (var payment in _items)
        {
            payment.IsHidden = false;
        }

        Desk?.ShowPayments();
        return [.. _items.Where(p => p.State is OpenPaymentState.Unclear or OpenPaymentState.NotBooked or OpenPaymentState.Rejected && !p.IsChecking)];
    }

    /// <summary>Das Kreuz blendet Offenes nur aus; was verworfen ist, ist damit zur Kenntnis genommen.</summary>
    public void Hide()
    {
        _items.RemoveAll(p => p.State == OpenPaymentState.Discarded);
        foreach (var payment in _items)
        {
            payment.IsHidden = true;
        }

        Desk?.ShowPayments();
    }

    public void AddPaid(string notice)
    {
        _paid.Add(notice);
        Desk?.ShowPayments();
    }

    public void ClosePaid()
    {
        _paid.Clear();
        Desk?.ShowPayments();
    }

    private void Set(OpenPayment payment, OpenPaymentState state)
    {
        payment.State = state;
        Desk?.ShowPayments();
    }
}
