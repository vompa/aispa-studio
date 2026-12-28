using AispaStudio.Contracts;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Der eben bezahlte Vorgang (T-477): Er beginnt mit dem Beleg der Kasse und endet mit dem nächsten Schritt. Die Kassa meldet nur; ob die App sich dann sperrt,
/// entscheidet der <see cref="MainViewModel"/>. Ein Ersatzbeleg ohne Verbindung zählt nicht.
/// </summary>
public partial class PosViewModel
{
    private Guid? _paidReceiptId;

    /// <summary>Bezahlt: Rückgeld und Beleg stehen da.</summary>
    internal event Action? SalePaid;

    /// <summary>Der bezahlte Vorgang ist zu Ende: Der Beleg ist zu oder die Kassa verlassen.</summary>
    internal event Action? PaidSaleEnded;

    /// <summary>„Nach dem Kassieren sperren“; ohne geladene Einstellungen gilt der Standard „an“.</summary>
    internal bool LocksAfterCheckout => Settings?.LockAfterCheckout != false;

    /// <summary>In der Verwaltung gespeichert: gilt gleich, ohne neue Anmeldung.</summary>
    internal void ApplySettings(PosSettingsDto settings) => Settings = settings;

    private void BeginPaidSale(Guid receiptId)
    {
        _paidReceiptId = receiptId;
        SalePaid?.Invoke();
    }

    /// <summary>Der eben bezahlte Beleg ist storniert und nicht mehr „Bezahlt“. Der Vorgang geht weiter: Stornobeleg und Rückzahlung stehen noch an.</summary>
    private void HideVoidedReceipt()
    {
        var paid = _paidReceiptId;
        _paidReceiptId = null;
        Receipt = null;
        _paidReceiptId = paid;
    }

    /// <summary>Beendet den bezahlten Vorgang, falls einer offen ist; der Beleg selbst bleibt, wie er ist.</summary>
    internal void EndPaidSale()
    {
        if (_paidReceiptId is not null)
        {
            _paidReceiptId = null;
            PaidSaleEnded?.Invoke();
        }
    }
}
