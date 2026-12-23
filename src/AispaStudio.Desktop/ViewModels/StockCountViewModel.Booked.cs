using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

// ---------- Eigene Buchungen während der Zählung (T-420) ----------
public sealed partial class StockCountViewModel
{
    private readonly Dictionary<Guid, decimal> _booked = [];

    /// <summary>
    /// „Während der Zählung gebucht und eingerechnet: Massageöl +5 Flasche“; null ohne eigene Buchung am gezählten Lagerort. Wer den Eingang schon mitgezählt hat, sieht hier, was zu berichtigen ist.
    /// </summary>
    public string? BookedText
    {
        get
        {
            if (_adopted is { } session)
            {
                return AdoptedText(session);
            }

            var list = Rows.Where(r => _booked.GetValueOrDefault(r.Item.Id) != 0)
                .Select(r => $"{r.Name} {Signed(_booked[r.Item.Id], r.Unit)}").ToList();
            return list.Count == 0 ? null : T(TextKeys.Keys.Stock.Count.BookedMeanwhile, new { list = string.Join(", ", list) });
        }
    }

    public bool HasBooked => BookedText is not null;

    /// <summary>Zählung vom Handy (T-421): Was seit dem Zählen gebucht wurde und erhalten bleibt, und welche Materialien seither schon neu gezählt sind und deshalb nicht gebucht werden.</summary>
    private string? AdoptedText(StockCountSessionDto session)
    {
        var kept = session.Lines.Where(l => !l.RecountedSince).Select(SinceText).OfType<string>().ToList();
        var recounted = session.Lines.Where(l => l.RecountedSince).Select(l => l.Name).ToList();
        string[] parts =
        [
            .. kept.Count == 0 ? [] : new[] { T(TextKeys.Keys.Stock.Count.BookedSinceCount, new { list = string.Join(", ", kept) }) },
            .. recounted.Count == 0 ? [] : new[] { T(TextKeys.Keys.Stock.Count.RecountedSince, new { list = string.Join(", ", recounted) }) },
        ];
        return parts.Length == 0 ? null : string.Join(" ", parts);
    }

    /// <summary>„Massageöl +50 ml / −20 ml“: Zugang und Abgang getrennt, denn auch was sich aufhebt, kann beim Zählen schon im Regal gelegen haben.</summary>
    private static string? SinceText(StockCountLineDto line)
    {
        var parts = new[] { line.BookedIn ?? 0, -(line.BookedOut ?? 0) }.Where(q => q != 0).Select(q => Signed(q, line.Unit)).ToList();
        return parts.Count == 0 ? null : $"{line.Name} {string.Join(" / ", parts)}";
    }

    private static string Signed(decimal quantity, string unit) => $"{(quantity > 0 ? "+" : "−")}{StockFormat.Quantity(Math.Abs(quantity), unit)}";

    /// <summary>Eine eigene Buchung blieb ohne Antwort. Ob ihre Menge im Bestand ist, weiß die App nicht; „Inventur buchen“ höbe sie vielleicht auf, deshalb warnt die Zählung bis zu ihrem Ende.</summary>
    [ObservableProperty]
    public partial bool IsBookingUnclear { get; private set; }

    internal void MarkUnclear() => IsBookingUnclear = IsCounting && !IsAdopted;

    /// <summary>
    /// Rechnet eigene Bewegungen in die laufende Zählung ein: Soll und Gezählt ändern sich um dieselbe Menge, die Differenz bleibt. „Inventur buchen“ gleicht auf die gezählte Menge ab und höbe
    /// die Bewegung sonst wieder auf. Buchungen anderer zählen nicht mit: Ob sie vor oder nach dem Zählen lagen, weiß die App nicht.
    /// </summary>
    internal void Include(IEnumerable<StockMovementDto> movements) => Include(movements.Select(m => (m.ItemId, m.StoragePlaceId, m.Quantity)));

    internal void Include(IEnumerable<(Guid ItemId, Guid PlaceId, decimal Quantity)> movements)
    {
        if (!IsCounting || IsAdopted)
        {
            return;
        }

        foreach (var (itemId, _, quantity) in movements.Where(m => m.PlaceId == SelectedPlace?.Id))
        {
            // Ohne Zeile (Material erst während der Zählung angelegt) gibt es nichts einzurechnen.
            if (Rows.FirstOrDefault(r => r.Item.Id == itemId) is { } row)
            {
                row.Include(quantity);
                _booked[itemId] = _booked.GetValueOrDefault(itemId) + quantity;
            }
        }

        NotifyBookedChanged();
    }

    private void NotifyBookedChanged()
    {
        OnPropertyChanged(nameof(BookedText));
        OnPropertyChanged(nameof(HasBooked));
    }
}
