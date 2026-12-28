using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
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
    public bool IsSidePanelOpen => IsRecipientPanelOpen || IsVoucherSearchOpen || IsArticleFormOpen;

    /// <summary>Öffnet die Suche für genau diese Zahlungszeile; hat die Rechnung einen Gast, stehen seine Gutscheine gleich da.</summary>
    [RelayCommand]
    private async Task OpenVoucherSearchAsync(PaymentEntry entry)
    {
        if (!await ConfirmDiscardArticleInputAsync().ConfigureAwait(true))
        {
            return;
        }

        VoucherSearchViewModel? search = null;
        search = new VoucherSearchViewModel(_api, Bill?.CustomerId, (voucher, people) => UsePickedVoucherAsync(search!, entry, voucher, people),
            () => VoucherSearch = null, Translator, customerName: Bill?.CustomerName);
        VoucherSearch = search;
        _ = search.LoadAsync();
    }

    private int _announcedVoucherIndex;

    /// <summary>Holt den beim Online-Buchen angegebenen Gutschein in die Zahlungszeile; bei mehreren je Aufruf den nächsten.</summary>
    [RelayCommand]
    private async Task UseAnnouncedVoucherAsync(PaymentEntry entry)
    {
        if (Bill is not { AnnouncedVoucherIds: { Count: > 0 } ids } bill)
        {
            return;
        }

        var id = ids[_announcedVoucherIndex++ % ids.Count];
        var result = await _api.PostAsync<VoucherDto>($"api/pos/vouchers/{id}/pick", null).ConfigureAwait(true);
        // Inzwischen andere Rechnung oder von Hand ein Code eingetragen: nichts überschreiben.
        if (Bill?.Id != bill.Id || entry.VoucherCode.Length > 0)
        {
            return;
        }

        if (result.Value is not { } voucher)
        {
            entry.VoucherError = result.Status == HttpStatusCode.NotFound ? T(TextKeys.Keys.Pos.VoucherSearch.Gone) : result.Error;
            return;
        }

        entry.VoucherCode = voucher.Code;
        await LookUpVoucherAsync(entry).ConfigureAwait(true);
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
