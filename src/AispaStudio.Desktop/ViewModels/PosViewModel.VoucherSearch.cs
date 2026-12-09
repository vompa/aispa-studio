using AispaStudio.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Gutschein suchen (T-284) ----------
public partial class PosViewModel
{
    /// <summary>Seitenleiste „Gutschein suchen“; null, solange sie zu ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVoucherSearchOpen), nameof(IsSidePanelOpen))]
    public partial VoucherSearchViewModel? VoucherSearch { get; private set; }

    public bool IsVoucherSearchOpen
    {
        get => VoucherSearch is not null;
        set
        {
            if (!value)
            {
                VoucherSearch = null;
            }
        }
    }

    /// <summary>Rechnungsempfänger oder Gutscheinsuche ist offen; schmal weicht dann die Tagesliste, damit Beleg und „Bezahlen“ Platz haben.</summary>
    public bool IsSidePanelOpen => IsRecipientPanelOpen || IsVoucherSearchOpen;

    /// <summary>Öffnet die Suche für genau diese Zahlungszeile; hat die Rechnung einen Gast, stehen seine Gutscheine gleich da.</summary>
    [RelayCommand]
    private void OpenVoucherSearch(PaymentEntry entry)
    {
        VoucherSearchViewModel? search = null;
        search = new VoucherSearchViewModel(_api, Bill?.CustomerId, (voucher, people) => UsePickedVoucherAsync(search!, entry, voucher, people),
            () => VoucherSearch = null, Translator, customerName: Bill?.CustomerName);
        VoucherSearch = search;
        _ = search.LoadAsync();
    }

    private async Task UsePickedVoucherAsync(VoucherSearchViewModel search, PaymentEntry entry, VoucherDto voucher, string? people)
    {
        // Inzwischen geschlossen (Esc, andere Rechnung): die Zeile gehört dann schon zur nächsten Rechnung.
        if (VoucherSearch != search)
        {
            return;
        }

        entry.VoucherCode = voucher.Code;
        entry.PickedPeople = people is null ? null : (voucher.Code, people);
        await LookUpVoucherAsync(entry).ConfigureAwait(true);
        if (VoucherSearch == search)
        {
            VoucherSearch = null;
        }
    }
}
