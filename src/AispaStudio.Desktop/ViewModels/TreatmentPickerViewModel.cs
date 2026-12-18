using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Auswahl einer Behandlung: nach Kategorie gruppiert, aufklappbar, mit Tippfilter. „Wunsch eintippen“ zeigt die Liste immer offen,
/// „Freie Zeit suchen“ klappt sie zu, sobald eine Behandlung gewählt ist (<see cref="Collapsible"/>).
/// </summary>
public sealed partial class TreatmentPickerViewModel : ViewModelBase
{
    private readonly LocationResources _resources;
    private readonly ITranslator _texts;
    private readonly Action<TreatmentCard> _choose;
    private readonly IReadOnlyList<TreatmentGroup> _all;

    public TreatmentPickerViewModel(LocationResources resources, Action<TreatmentCard> choose, bool collapsible = false, ITranslator? translator = null)
    {
        _resources = resources;
        _texts = translator ?? Translations.German;
        _choose = choose;
        Collapsible = collapsible;
        IsOpen = collapsible;
        var other = _texts.Translate(TextKeys.Keys.Calendar.Request.OtherTreatments);
        _all = [.. resources.Treatments.GroupBy(t => string.IsNullOrWhiteSpace(t.Category) ? other : t.Category!)
            .OrderBy(g => g.All(t => string.IsNullOrWhiteSpace(t.Category)) ? 1 : 0).ThenBy(g => g.Key, StringComparer.CurrentCulture)
            .Select(g => new TreatmentGroup(g.Key, [.. g.OrderBy(t => t.Name, StringComparer.CurrentCulture).Select(CardOf)]))];
        Groups = _all;
    }

    /// <summary>Mit Kopfzeile, die die Wahl zeigt und die Liste auf- und zuklappt.</summary>
    public bool Collapsible { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowList))]
    public partial bool IsOpen { get; set; }

    public bool ShowList => !Collapsible || IsOpen;

    /// <summary>Getippter Text: es bleiben die Behandlungen, deren Name oder Kategorie ihn enthält, in geöffneten Gruppen.</summary>
    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial IReadOnlyList<TreatmentGroup> Groups { get; private set; }

    public bool HasNoMatch => Groups.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderText), nameof(HeaderFacts), nameof(HeaderName))]
    public partial TreatmentCard? Selected { get; private set; }

    public string HeaderText => Selected?.Name ?? _texts.Translate(TextKeys.Keys.Controls.TreatmentPicker.Placeholder);

    public string? HeaderFacts => Selected?.Facts;

    /// <summary>Name der Kopfzeile für den Screenreader.</summary>
    public string HeaderName => Selected is { } card
        ? _texts.Translate(TextKeys.Keys.Controls.TreatmentPicker.HeaderName, new { name = card.AccessibleName })
        : HeaderText;

    /// <summary>Zeigt die Wahl des Besitzers: gewählt klappt die Liste zu, ohne Wahl bleibt sie offen.</summary>
    public void Select(Guid? treatmentId)
    {
        Selected = treatmentId is { } id && CardsFor([id]) is [var card] ? card : null;
        IsOpen = Collapsible && Selected is null;
        Filter = "";
    }

    public IReadOnlyList<TreatmentCard> CardsFor(IEnumerable<Guid> treatmentIds) =>
        [.. treatmentIds.Select(id => _resources.Treatments.FirstOrDefault(t => t.Id == id)).OfType<TreatmentDto>().Select(CardOf)];

    public void Choose(TreatmentCard card)
    {
        IsOpen = false;
        Filter = "";
        _choose(card);
    }

    /// <summary>Enter im Filterfeld: der erste Treffer. Ohne getippten Text passiert nichts.</summary>
    public bool ChooseFirstMatch()
    {
        if (string.IsNullOrWhiteSpace(Filter) || Groups.Count == 0)
        {
            return false;
        }

        Choose(Groups[0].Cards[0]);
        return true;
    }

    partial void OnFilterChanged(string value)
    {
        var text = value.Trim();
        Groups = text.Length == 0 ? _all : [.. _all
            .Select(g => new TreatmentGroup(g.Name, Matches(g.Name, text) ? g.Cards : [.. g.Cards.Where(c => Matches(c.Name, text))]) { IsOpen = true })
            .Where(g => g.Cards.Count > 0)];
    }

    private static bool Matches(string value, string text) => value.Contains(text, StringComparison.CurrentCultureIgnoreCase);

    private TreatmentCard CardOf(TreatmentDto treatment)
    {
        var rooms = _resources.Rooms.Where(r => !r.IsArea && treatment.RoomIds.Contains(r.Id)).ToList();
        var kind = _texts.Translate(!rooms.Any(r => r.Places >= 2) ? TextKeys.Keys.Calendar.Request.SingleRoom
            : rooms.Any(r => r.Places < 2) ? TextKeys.Keys.Calendar.Request.SingleAndCoupleRoom : TextKeys.Keys.Calendar.Request.CoupleRoom);
        return new TreatmentCard(treatment.Id, treatment.Name,
            _texts.Translate(TextKeys.Keys.Calendar.Request.DurationAndPrice, new { minutes = treatment.DurationMinutes, price = Money.Format(treatment.Price, _resources.Location.Currency) }), kind);
    }
}

/// <summary>Behandlung als Karte: Name, Dauer und Preis, Raumart.</summary>
public sealed record TreatmentCard(Guid Id, string Name, string Facts, string RoomKind)
{
    /// <summary>Name für den Screenreader: Behandlung, Dauer und Preis.</summary>
    public string AccessibleName => AccessibleNames.Join(Name, Facts);
}

/// <summary>Eine Gruppe von Behandlungen („Massagen“), aufklappbar.</summary>
public sealed partial class TreatmentGroup(string name, IReadOnlyList<TreatmentCard> cards) : ViewModelBase
{
    public string Name { get; } = name;

    public IReadOnlyList<TreatmentCard> Cards { get; } = cards;

    public string Header => $"{Name} ({Cards.Count})";

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;
}
