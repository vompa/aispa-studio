using System.Collections.ObjectModel;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Zeile der Trefferliste, fertig zum Anzeigen. Der Code ist maskiert; den vollen liefert erst das Übernehmen.</summary>
public sealed record VoucherSearchRow(Guid VoucherId, string Code, string Kind, string Value, string? People, string? SoldOn, string? ValidUntil, bool IsExpired, bool IsGuest,
    string AccessibleName);

public enum VoucherSearchState
{
    Hint,
    Loading,
    Empty,

    /// <summary>Beim Öffnen: der Gast der Rechnung hat keinen Gutschein mit Restwert.</summary>
    GuestEmpty,
    Failed,
    Hits,
}

/// <summary>
/// Gutschein an der Kassa suchen, wenn der Gast den Code nicht dabei hat (T-284). Ohne Suchtext stehen die Gutscheine des Gastes der Rechnung da,
/// sonst sucht die API nach einer Tipp-Pause (ab wann, sagt <see cref="VoucherSearchTerm"/>). Antworten zu einer älteren Eingabe verfallen.
/// </summary>
public partial class VoucherSearchViewModel : LocalizedViewModel
{
    private readonly IWorkstationApi _api;
    private readonly Guid? _customerId;
    private readonly string? _customerName;
    private readonly Func<VoucherDto, string?, Task> _picked;
    private readonly Action _close;
    private readonly TimeSpan _typingPause;
    private int _version;
    private IReadOnlyList<VoucherSearchHit> _hits = [];

    /// <param name="picked">Bekommt den übernommenen Gutschein und die Zeile mit Käufer und Empfänger.</param>
    public VoucherSearchViewModel(IWorkstationApi api, Guid? customerId, Func<VoucherDto, string?, Task> picked, Action close, ITranslator? translator = null,
        TimeSpan? typingPause = null, string? customerName = null)
        : base(translator, nameof(CountText), nameof(Rows), nameof(GuestEmptyText), nameof(PickTip))
    {
        _api = api;
        _customerId = customerId;
        _customerName = customerName;
        _picked = picked;
        _close = close;
        _typingPause = typingPause ?? TimeSpan.FromMilliseconds(300);
    }

    public ObservableCollection<VoucherSearchRow> Rows => field ??= [];

    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsHint), nameof(IsLoading), nameof(IsEmpty), nameof(IsGuestEmpty), nameof(HasFailed), nameof(HasHits), nameof(PickTip))]
    [NotifyCanExecuteChangedFor(nameof(PickCommand))]
    public partial VoucherSearchState State { get; private set; }

    public bool ShowsHint => State is VoucherSearchState.Hint or VoucherSearchState.GuestEmpty;

    public bool IsGuestEmpty => State == VoucherSearchState.GuestEmpty;

    public string GuestEmptyText => T(TextKeys.Keys.Pos.VoucherSearch.EmptyGuest, new { name = _customerName });

    public bool IsLoading => State == VoucherSearchState.Loading;

    public bool IsEmpty => State == VoucherSearchState.Empty;

    public bool HasFailed => State == VoucherSearchState.Failed;

    public bool HasHits => State == VoucherSearchState.Hits;

    /// <summary>Alle passenden Gutscheine; die API liefert davon höchstens 25.</summary>
    private int _total;

    public string CountText => T(IsTruncated ? TextKeys.Keys.Pos.VoucherSearch.CountShown : TextKeys.Keys.Pos.VoucherSearch.Count,
        new { shown = _hits.Count, count = _total });

    public bool IsTruncated => _hits.Count < _total;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PickTip))]
    [NotifyCanExecuteChangedFor(nameof(PickCommand))]
    public partial VoucherSearchRow? Selected { get; set; }

    /// <summary>Warum die Suche nicht ging, z. B. ohne Verbindung.</summary>
    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Warum das Übernehmen nicht ging.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPickError))]
    public partial string? PickError { get; private set; }

    public bool HasPickError => PickError is not null;

    /// <summary>Die zuletzt durch Tippen gestartete Suche.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    partial void OnQueryChanged(string value) => Pending = SearchAsync(_typingPause);

    /// <summary>Sucht sofort mit dem Text im Feld: beim Öffnen der Leiste und bei „Erneut versuchen“.</summary>
    [RelayCommand]
    public Task LoadAsync() => SearchAsync(TimeSpan.Zero);

    private async Task SearchAsync(TimeSpan pause)
    {
        var version = ++_version;
        var term = Query.Trim();
        var guestOnly = term.Length == 0 && _customerId is not null;
        // Alte Treffer sofort weg: Enter darf keinen Gutschein einer früheren Eingabe übernehmen.
        Show([], 0);
        if (!VoucherSearchTerm.IsSearchable(term) && !guestOnly)
        {
            State = VoucherSearchState.Hint;
            return;
        }

        State = VoucherSearchState.Loading;
        if (pause > TimeSpan.Zero)
        {
            await Task.Delay(pause).ConfigureAwait(true);
            if (version != _version)
            {
                return;
            }
        }

        var path = $"api/pos/vouchers/search?q={Uri.EscapeDataString(term)}" + (_customerId is { } id ? $"&customerId={id}" : "");
        var result = await _api.GetAsync<VoucherSearchResult>(path).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        if (result.Value is not { } found)
        {
            Error = result.Error ?? T(TextKeys.Keys.Pos.VoucherSearch.Failed);
            State = VoucherSearchState.Failed;
            return;
        }

        Show(found.Hits, found.Total);
        State = found.Hits.Count > 0 ? VoucherSearchState.Hits
            : guestOnly && _customerName is not null ? VoucherSearchState.GuestEmpty
            : VoucherSearchState.Empty;
    }

    private void Show(IReadOnlyList<VoucherSearchHit> hits, int total)
    {
        _hits = hits;
        _total = total;
        Selected = null;
        Error = PickError = null;
        Rows.Clear();
        foreach (var hit in hits)
        {
            Rows.Add(ToRow(hit));
        }

        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsTruncated));
    }

    private VoucherSearchRow ToRow(VoucherSearchHit hit)
    {
        var kind = hit.TreatmentName
            ?? T(hit.Kind == VoucherKind.SinglePurpose ? TextKeys.Keys.Pos.VoucherSearch.TreatmentVoucher : TextKeys.Keys.Pos.VoucherSearch.ValueVoucher);
        var value = hit.UnitsLeft is { } units
            ? T(TextKeys.Keys.Pos.VoucherSearch.Units, new { count = units })
            : T(TextKeys.Keys.Pos.VoucherSearch.Balance, new { amount = Money.Format(hit.Balance, hit.Currency) });
        var names = new List<string>();
        if (hit.BuyerName is { } buyer)
        {
            names.Add(T(TextKeys.Keys.Pos.VoucherSearch.Buyer, new { name = buyer }));
        }

        if (hit.RecipientName is { } recipient)
        {
            names.Add(T(TextKeys.Keys.Pos.VoucherSearch.Recipient, new { name = recipient }));
        }

        var people = names.Count > 0 ? string.Join(" · ", names) : null;
        var soldOn = hit.SoldOn is { } sold ? T(TextKeys.Keys.Pos.VoucherSearch.SoldOn, new { date = DisplayFormats.Current.Date(sold) }) : null;
        var validUntil = hit.ValidUntil is { } until ? T(TextKeys.Keys.Pos.VoucherSearch.ValidUntil, new { date = DisplayFormats.Current.Date(until) }) : null;
        var spoken = string.Join(", ", new[]
        {
            hit.CodeMasked, kind, value, people, soldOn, validUntil,
            hit.Expired ? T(TextKeys.Keys.Pos.VoucherSearch.Expired) : null,
            hit.BelongsToCustomer ? T(TextKeys.Keys.Pos.VoucherSearch.Guest) : null,
        }.OfType<string>());
        return new(hit.Id, hit.CodeMasked, kind, value, people, soldOn, validUntil, hit.Expired, hit.BelongsToCustomer, spoken);
    }

    private bool CanPick => Selected is not null && HasHits;

    /// <summary>Warum „Übernehmen“ gesperrt ist; null, wenn der Knopf geht.</summary>
    public string? PickTip => CanPick ? null : T(TextKeys.Keys.Pos.VoucherSearch.PickDisabled);

    /// <summary>Holt den vollen Code des gewählten Treffers und gibt ihn an die Kassa.</summary>
    [RelayCommand(CanExecute = nameof(CanPick))]
    private async Task PickAsync()
    {
        if (Selected is not { } row)
        {
            return;
        }

        PickError = null;
        var result = await _api.PostAsync<VoucherDto>($"api/pos/vouchers/{row.VoucherId}/pick", null).ConfigureAwait(true);
        if (result.Value is not { } voucher)
        {
            PickError = result.Status == HttpStatusCode.NotFound ? T(TextKeys.Keys.Pos.VoucherSearch.Gone) : result.Error ?? T(TextKeys.Keys.Pos.VoucherSearch.PickFailed);
            return;
        }

        await _picked(voucher, row.People).ConfigureAwait(true);
    }

    [RelayCommand]
    private void Close() => _close();
}
