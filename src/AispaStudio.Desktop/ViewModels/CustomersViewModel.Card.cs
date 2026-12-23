using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Chip unter „Gut zu wissen“, z. B. „Druck: sanft“; „Nicht behandeln: …“ ist ein Warn-Chip.</summary>
/// <summary>Ein Wunsch als Chip; <paramref name="Tip"/> trägt den vollen Wortlaut, wenn der Chip kürzt (Klammerzusatz bei „Nicht behandeln“).</summary>
public sealed record PreferenceChip(string Text, bool IsWarning = false, string? Tip = null);

/// <summary>Zeile im Verlauf der Kundenkarte, z. B. „Do. 6.11. 10:30“ und „Hot-Stone-Massage bei Lena Huber“; <c>Status</c> nur bei Abweichungen.</summary>
public sealed record TimelineEntry(string When, string Text, string? Status = null, bool IsProblem = false);

/// <summary>Der nächste Termin in der Kachel oben im Verlauf, z. B. „Fr. 13.11. · 10:30“, „in 3 Tagen“, „Hot-Stone-Massage bei Lena Huber“.</summary>
public sealed record NextVisitEntry(string When, string Relative, string Text);

/// <summary>Erkennt Wörter, die nach Gesundheitsdaten klingen; die gehören verschlüsselt in die Anamnese, nicht in Vermerke.</summary>
public static class HealthWords
{
    private static readonly string[] Words =
    [
        "allerg", "schwanger", "diabet", "medikament", "operation", "herz", "blutdruck", "krebs", "tumor", "epilep",
        "thrombose", "krampfader", "asthma", "migräne", "depress", "bandscheibe", "chemo", "krankheit", "erkrank", "diagnose",
    ];

    /// <summary>Das erste gefundene Wort im Text (z. B. „Allergie“), sonst null.</summary>
    public static string? Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        foreach (var word in text.Split([' ', ',', '.', ';', ':', '!', '?', '(', ')', '/', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (Words.Any(w => word.Contains(w, StringComparison.OrdinalIgnoreCase)))
            {
                return word;
            }
        }

        return null;
    }

    public static string? Warning(string? text, ITranslator? translator = null) => Find(text) is { } word
        ? (translator ?? Translations.German).Translate(TextKeys.Keys.Customers.HealthWords.Warning, new { word })
        : null;
}

// ---------- Kundenkarte: Kennzahlen als eine Zeile, Sterne, „Gut zu wissen“ (Wünsche, Rezeptionsvermerk) und der Verlauf rechts (R07 Slice 141) ----------
public partial class CustomersViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StarsGlyph), nameof(StarsChipText), nameof(StarsName), nameof(HasStars), nameof(MaySeeReceptionNote), nameof(ReceptionNoteText), nameof(BirthdayInfo))]
    [NotifyPropertyChangedFor(nameof(StatsLine), nameof(StatsWarning), nameof(StatsWarningTip), nameof(HasAttention))]
    [NotifyPropertyChangedFor(nameof(AppointmentTotal), nameof(VisitsCutHint), nameof(BookingText))]
    public partial CustomerInsights? Insights { get; private set; }

    /// <summary>„★★“; berechnet aus Besuchen und Umsatz, keine Bewertung durch das Team.</summary>
    public string StarsGlyph => new('★', Insights?.Stars ?? 0);

    /// <summary>Chip im Kopf: „★ Stammgast“, bei mehr Sternen „★★ Stammgast“.</summary>
    public string StarsChipText => T(TextKeys.Keys.Customers.Card.StarsChip, new { stars = StarsGlyph });

    /// <summary>„Stammgast, 2 Sterne“: der Name des Chips „★ Stammgast“ für den Screenreader; den Grund nennt der Tooltip (<c>StarsText</c>).</summary>
    public string StarsName => T(TextKeys.Keys.Customers.Card.StarsName, new { count = Insights?.Stars ?? 0 });

    public bool HasStars => Insights?.Stars > 0;

    /// <summary>„45 Jahre · Nächster Geburtstag in 12 Tagen“ bzw. „Geburtstag heute · 46“ (Ä45); der Server rechnet, nicht die Oberfläche.</summary>
    public string? BirthdayInfo => BirthdayText.Card(Insights?.Birthday, Translator);

    public bool MaySeeReceptionNote => Insights?.MaySeeReceptionNote == true;

    public string ReceptionNoteText => Insights?.ReceptionNote ?? "";

    /// <summary>Kennzahlen in einer Zeile statt Kacheln, z. B. „4 Besuche in 12 Monaten · zuletzt am 15.10. · meist alle 16 Tage · nie gefehlt“.</summary>
    public string StatsLine => Insights is { } i ? Stats(i, DateOnly.FromDateTime(time.GetLocalNow().DateTime), Translator) : "";

    /// <summary>Was die Rezeption wissen muss, in warn mit Dreieck: „1× nicht erschienen · 1 späte Absage“; ohne beides null.</summary>
    public string? StatsWarning => Insights is { } i ? Warnings(i, Translator) : null;

    /// <summary>Die Daten zu <see cref="StatsWarning"/> für den Tooltip.</summary>
    public string? StatsWarningTip => Insights is { } i && Warnings(i, Translator) is not null
        ? string.Join('\n', new[]
        {
            i.NoShows.Count > 0 ? T(TextKeys.Keys.Customers.Card.NoShowDates, new { dates = Dates(i.NoShows, Translator) }) : null,
            i.LateCancellations.Count > 0 ? T(TextKeys.Keys.Customers.Card.LateDates, new { dates = Dates(i.LateCancellations, Translator) }) : null,
        }.OfType<string>())
        : null;

    /// <summary>Leere Angaben fallen weg; ohne jeden Besuch „Noch kein Besuch“. Den Umsatz sendet der Server nur mit dem Recht „Zahlen sehen“.</summary>
    public static string Stats(CustomerInsights i, DateOnly today, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        if (i.Visits == 0 && i.NoShows.Count == 0)
        {
            return texts.Translate(TextKeys.Keys.Customers.Stats.NoVisit);
        }

        var parts = new List<string> { texts.Translate(TextKeys.Keys.Customers.Stats.Visits, new { count = i.VisitsLastYear }) };
        if (i.LastVisit is { } last)
        {
            parts.Add(texts.Translate(TextKeys.Keys.Customers.Stats.LastVisit, new { date = last.ToString(last.Year == today.Year ? "d.M." : "d.M.yyyy", CultureInfo.InvariantCulture) }));
        }

        if (i.IntervalDays is { } days)
        {
            parts.Add(texts.Translate(TextKeys.Keys.Customers.Stats.Interval, new { interval = IntervalText(days, texts) }));
        }

        if (i.NoShows.Count == 0)
        {
            parts.Add(texts.Translate(TextKeys.Keys.Customers.Stats.NeverMissed));
        }

        parts.AddRange((i.Revenue ?? []).Select(r => texts.Translate(TextKeys.Keys.Customers.Stats.Revenue, new { lastYear = Money.Format(r.LastYear, r.Currency), total = Money.Format(r.Total, r.Currency) })));
        return string.Join(" · ", parts);
    }

    private static string? Warnings(CustomerInsights i, ITranslator texts)
    {
        var parts = new[]
        {
            i.NoShows.Count > 0 ? texts.Translate(TextKeys.Keys.Customers.Stats.NoShows, new { times = i.NoShows.Count }) : null,
            i.LateCancellations.Count > 0 ? texts.Translate(TextKeys.Keys.Customers.Stats.LateCancellations, new { count = i.LateCancellations.Count }) : null,
        }.OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private async Task LoadInsightsAsync(CustomerDto customer, int version)
    {
        var insights = (await api.GetAsync<CustomerInsights>($"api/customers/{customer.Id}/insights").ConfigureAwait(true)).Value;
        var preferences = (await api.GetAsync<CustomerPreferences>($"api/reports/customers/{customer.Id}/preferences").ConfigureAwait(true)).Value;
        if (version != _detailVersion)
        {
            return;
        }

        // Ein Ladefehler ersetzt nichts (T-365): der zuletzt geladene Stand und eine offene Eingabe bleiben, die Karte meldet den Fehler.
        CardLoadError = insights is null || preferences is null ? T(TextKeys.Keys.Customers.Card.LoadError) : null;
        if (preferences is not null)
        {
            Wishes = preferences;
        }

        if (insights is not null)
        {
            Insights = insights;
            ShowPackages(insights);
        }
    }

    /// <summary>Kennzahlen, Wünsche oder Rezeptionsvermerk ließen sich nicht laden.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCardLoadError))]
    public partial string? CardLoadError { get; private set; }

    public bool HasCardLoadError => CardLoadError is not null;

    [RelayCommand]
    private Task ReloadCardAsync() => ReloadVisitsAsync();

    /// <summary>„alle 5 Wochen“ ab drei Wochen, sonst in Tagen.</summary>
    public static string IntervalText(int days, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return days >= 21
            ? texts.Translate(TextKeys.Keys.Customers.Stats.EveryWeeks, new { weeks = Math.Round(days / 7.0).ToString(CultureInfo.InvariantCulture) })
            : texts.Translate(TextKeys.Keys.Customers.Stats.EveryDays, new { count = days });
    }

    private static string Dates(IReadOnlyList<DateOnly> dates, ITranslator texts)
    {
        var shown = string.Join(", ", dates.Take(5).Select(d => d.ToString("d.M.yyyy", CultureInfo.InvariantCulture)));
        return dates.Count > 5 ? texts.Translate(TextKeys.Keys.Customers.Card.MoreDates, new { dates = shown, more = dates.Count - 5 }) : shown;
    }

    // ---------- Rezeptionsvermerk ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsEditingReceptionNote { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReceptionNoteWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveReceptionNoteCommand))]
    public partial string ReceptionNoteDraft { get; set; } = "";

    /// <summary>Der Vermerk beim Öffnen; „Speichern“ erst, wenn der Entwurf davon abweicht.</summary>
    private string _savedReceptionNote = "";

    private bool HasReceptionNoteChanges => ReceptionNoteDraft.Trim() != _savedReceptionNote;

    public string? ReceptionNoteWarning => HealthWords.Warning(ReceptionNoteDraft, Translator);

    [RelayCommand]
    private void EditReceptionNote()
    {
        CloseEditors();
        ReceptionNoteDraft = Insights?.ReceptionNote ?? "";
        _savedReceptionNote = ReceptionNoteDraft.Trim();
        SaveReceptionNoteCommand.NotifyCanExecuteChanged();
        IsEditingReceptionNote = true;
    }

    [RelayCommand]
    private void CancelReceptionNote() => IsEditingReceptionNote = false;

    [RelayCommand(CanExecute = nameof(HasReceptionNoteChanges))]
    private async Task SaveReceptionNoteAsync()
    {
        if (Selected is not { } customer || Insights is not { } insights)
        {
            return;
        }

        var text = ReceptionNoteDraft.Trim();
        var result = await api.PutAsync<object>($"api/customers/{customer.Id}/reception-note", new CustomerReceptionNoteInput(text)).ConfigureAwait(true);
        if (result.Error is not null)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        IsEditingReceptionNote = false;
        Insights = insights with { ReceptionNote = text.Length == 0 ? null : text };
    }

    // ---------- Wünsche des Gastes: für das Team in „Mein Tag“ und in der Hover-Karte ----------

    [ObservableProperty]
    public partial CustomerPreferences? Wishes { get; private set; }

    /// <summary>Die Wünsche als Chips; „Nicht behandeln: …“ steht nicht hier, sondern im Warnstreifen unter dem Kopf (<see cref="AvoidWarning"/>).</summary>
    public ObservableCollection<PreferenceChip> WishChips { get; } = [];

    /// <summary>„Nicht behandeln: Füße“ im Warnstreifen über der oberen Drittellinie der Karte (masken.md R14); der Grund in Klammern steht im Tooltip.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttention))]
    public partial PreferenceChip? AvoidWarning { get; private set; }

    /// <summary>Ob der Warnstreifen erscheint: etwas, das nicht behandelt werden darf, oder Ausfälle (nicht erschienen, späte Absagen).</summary>
    public bool HasAttention => AvoidWarning is not null || StatsWarning is not null;

    partial void OnWishesChanged(CustomerPreferences? value)
    {
        WishChips.Clear();
        foreach (var chip in value is null ? [] : Chips(value, Translator))
        {
            WishChips.Add(chip);
        }

        AvoidWarning = value?.AvoidAreas is { } avoid ? AvoidChip(avoid, Translator) : null;
    }

    public static IEnumerable<PreferenceChip> Chips(CustomerPreferences p, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return new[]
        {
            p.Pressure is { } pressure ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Pressure, new { value = pressure })) : null,
            p.Scent is { } scent ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Scent, new { value = scent })) : null,
            p.RoomTemperature is { } temperature ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Room, new { value = temperature })) : null,
            p.Music is { } music ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Music, new { value = music })) : null,
            p.PrefersQuiet == true ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Quiet)) : null,
            p.FocusAreas is { } focus ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Focus, new { value = focus })) : null,
            p.Other is { } other ? new PreferenceChip(other) : null,
        }.OfType<PreferenceChip>();
    }

    /// <summary>„Füße (kitzlig)“ wird zum Chip „Nicht behandeln: Füße“; der Grund in Klammern steht im Tooltip.</summary>
    public static PreferenceChip AvoidChip(string avoid, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var full = texts.Translate(TextKeys.Keys.Customers.Chip.Avoid, new { areas = avoid });
        var cut = avoid.IndexOf(" (", StringComparison.Ordinal);
        return cut > 0 ? new PreferenceChip(texts.Translate(TextKeys.Keys.Customers.Chip.Avoid, new { areas = avoid[..cut] }), true, full) : new PreferenceChip(full, true);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditingAny))]
    public partial bool IsEditingWishes { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WishesWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishPressure { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WishesWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishScent { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishTemperature { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishMusic { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial bool WishQuiet { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WishesWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishFocus { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WishesWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishAvoid { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WishesWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveWishesCommand))]
    public partial string WishOther { get; set; } = "";

    public string? WishesWarning => HealthWords.Warning(string.Join(' ', WishPressure, WishScent, WishFocus, WishAvoid, WishOther), Translator);

    [RelayCommand]
    private void EditWishes()
    {
        // Ohne geladene Wünsche gibt es kein Formular: „Speichern“ würde sie mit leeren Feldern überschreiben.
        if (Wishes is null)
        {
            return;
        }

        CloseEditors();
        WishPressure = Wishes?.Pressure ?? "";
        WishScent = Wishes?.Scent ?? "";
        WishTemperature = Wishes?.RoomTemperature ?? "";
        WishMusic = Wishes?.Music ?? "";
        WishQuiet = Wishes?.PrefersQuiet == true;
        WishFocus = Wishes?.FocusAreas ?? "";
        WishAvoid = Wishes?.AvoidAreas ?? "";
        WishOther = Wishes?.Other ?? "";
        _savedWishes = EnteredWishes();
        SaveWishesCommand.NotifyCanExecuteChanged();
        IsEditingWishes = true;
    }

    [RelayCommand]
    private void CancelWishes() => IsEditingWishes = false;

    /// <summary>Die Wünsche beim Öffnen, so wie „Speichern“ sie schreibt; null, solange nichts geöffnet wurde.</summary>
    private CustomerPreferences? _savedWishes;

    private bool HasWishesChanges => _savedWishes is not null && EnteredWishes() != _savedWishes;

    /// <summary>Was „Speichern“ schreibt: leere Felder als „keine Angabe“.</summary>
    private CustomerPreferences EnteredWishes()
    {
        static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        return new CustomerPreferences(Blank(WishPressure), Blank(WishScent), Blank(WishTemperature), Blank(WishMusic), WishQuiet ? true : null,
            Blank(WishFocus), Blank(WishAvoid), Blank(WishOther));
    }

    [RelayCommand(CanExecute = nameof(HasWishesChanges))]
    private async Task SaveWishesAsync()
    {
        if (Selected is not { } customer)
        {
            return;
        }

        var result = await api.PutAsync<CustomerPreferences>($"api/reports/customers/{customer.Id}/preferences", EnteredWishes()).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            Error = result.Error;
            return;
        }

        Error = null;
        IsEditingWishes = false;
        Wishes = saved;
    }

    private void ResetCard()
    {
        Flags.Clear();
        CardLoadError = null;
        _savedWishes = null;
        Insights = null;
        Wishes = null;
        ShowPackages(null);
        RaiseSections();
    }
}
