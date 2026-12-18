using System.Collections.ObjectModel;
using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Eintrag im Feld „Standort“; <c>Location</c> ist leer bei „Alle Standorte“.</summary>
public sealed record ActivityLocationOption(LocationDto? Location, string Name)
{
    public override string ToString() => Name;
}

// ---------- Standort, Ausgabe, Uhrzeit, Trefferzahlen und Tagessummen (T-154) ----------
public sealed partial class ActivityViewModel
{
    private IReadOnlyDictionary<DateOnly, ActivityDaySum>? _daySums;
    private bool _sumsFiltered;
    private ExportViewModel? _export;
    private IFileSaver? _files;

    /// <summary>Die Standorte des Kalenders (setzt die Shell); das Feld „Standort“ zeigt sie nur bei mehr als einem.</summary>
    public Func<IReadOnlyList<LocationDto>>? LocationsSource { get; set; }

    /// <summary>Wechselt den Standort des Kalenders; der Sprung zu einem Beleg an einem anderen Standort braucht ihn (die Kassa folgt dem Kalender).</summary>
    public Action<Guid>? LocationSwitch { get; set; }

    /// <summary>Die Wahl im Feld „Standort“: die Standorte des Kalenders und für Zugänge zu allen Standorten „Alle Standorte“.</summary>
    public ObservableCollection<ActivityLocationOption> Locations { get; } = [];

    [ObservableProperty]
    public partial ActivityLocationOption? LocationChoice { get; set; }

    public bool HasLocationChoice => Locations.Count(o => o.Location is not null) > 1;

    /// <summary>Der Verlauf aller Standorte (<c>GET api/history</c>); jede Zeile nennt ihren Standort.</summary>
    public bool IsAllLocations => LocationChoice is { Location: null };

    /// <summary>Der gewählte Standort, sonst der des Kalenders; bei „Alle Standorte“ der des Kalenders als Bezug für Ortszeit und Währung.</summary>
    private LocationDto? CurrentLocation() => LocationChoice?.Location ?? LocationSource?.Invoke();

    /// <summary>
    /// Gleicht das Feld „Standort“ mit den Standorten des Kalenders ab. Mit <paramref name="followCalendar"/> (beim Öffnen der Seite) steht die Wahl auf dem Standort des Kalenders,
    /// sonst bleibt sie, solange es sie noch gibt. Ändert sich nichts, bleibt die Liste unberührt, damit das Auswahlfeld nicht flackert.
    /// </summary>
    private void SyncLocations(bool followCalendar)
    {
        var all = LocationsSource?.Invoke() ?? [];
        List<ActivityLocationOption> wanted = [.. all.Select(l => new ActivityLocationOption(l, l.Name))];
        if (all.Count > 1 && _user.Access?.AllLocations == true)
        {
            wanted.Insert(0, new ActivityLocationOption(null, T(TextKeys.Keys.Activity.Filter.AllLocations)));
        }

        var suspended = _suspended;
        _suspended = true;
        if (!Locations.SequenceEqual(wanted))
        {
            Locations.Clear();
            foreach (var option in wanted)
            {
                Locations.Add(option);
            }
        }

        var previous = LocationChoice;
        var calendar = LocationSource?.Invoke();
        LocationChoice = !followCalendar && previous is not null && wanted.Contains(previous)
            ? previous
            : wanted.FirstOrDefault(o => o.Location is not null && o.Location.Id == calendar?.Id) ?? wanted.FirstOrDefault(o => o.Location is not null);
        _suspended = suspended;
        OnPropertyChanged(nameof(HasLocationChoice));
        OnPropertyChanged(nameof(IsAllLocations));
    }

    /// <summary>Der Standort eines Eintrags nach seinem Namen (der Server nennt nur den Namen); <c>null</c> bei mandantenweiten Einträgen.</summary>
    private LocationDto? LocationOf(ActivityEntry entry) =>
        entry.LocationName is { } name ? Locations.Select(o => o.Location).FirstOrDefault(l => l is not null && l.Name == name) : null;

    // ---------- Uhrzeit ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter), nameof(HasTimeFilter), nameof(TimeFilterText))]
    public partial TimeOnly? TimeFrom { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilter), nameof(HasTimeFilter), nameof(TimeFilterText))]
    public partial TimeOnly? TimeUntil { get; set; }

    public bool HasTimeFilter => TimeFrom is not null || TimeUntil is not null;

    /// <summary>Der Knopf neben dem Zeitraum: „Uhrzeit“, mit gesetzter Uhrzeit „08:00–12:00“, „ab 08:00“ oder „bis 12:00“.</summary>
    public string TimeFilterText => (TimeFrom, TimeUntil) switch
    {
        ({ } from, { } until) => $"{Hhmm(from)}–{Hhmm(until)}",
        ({ } from, null) => T(TextKeys.Keys.Activity.TimeFilter.From, new { time = Hhmm(from) }),
        (null, { } until) => T(TextKeys.Keys.Activity.TimeFilter.Until, new { time = Hhmm(until) }),
        _ => T(TextKeys.Keys.Activity.TimeFilter.None),
    };

    private static string Hhmm(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    [RelayCommand]
    private void ClearTime() => (TimeFrom, TimeUntil) = (null, null);

    // ---------- „Filter zurücksetzen“ nach Breite ----------

    /// <summary>Ab dieser Breite der Seite steht neben dem Symbol der Text; darunter bräche die zweite Zeile der Leiste um (bei 1100 Fensterbreite).</summary>
    public const double WideBarWidth = 1250;

    private double _barWidth;

    public bool ShowResetText => _barWidth >= WideBarWidth;

    public double ResetWidth => ShowResetText ? double.NaN : 40;

    public Avalonia.Thickness ResetPadding => ShowResetText ? new Avalonia.Thickness(12, 0) : new Avalonia.Thickness(0);

    /// <summary>Die Ansicht meldet ihre Breite bei jeder Größenänderung.</summary>
    public void SetBarWidth(double width)
    {
        var was = ShowResetText;
        _barWidth = width;
        if (was != ShowResetText)
        {
            OnPropertyChanged(nameof(ShowResetText));
            OnPropertyChanged(nameof(ResetWidth));
            OnPropertyChanged(nameof(ResetPadding));
        }
    }

    // ---------- Trefferzahlen und Tagessummen (nur mit der ersten Seite) ----------

    /// <summary>Die Zahl hinter jeder Art; <c>null</c> löscht sie (der Server nannte keine). Beim Nachladen bleiben sie stehen.</summary>
    private void ApplyCounts(IReadOnlyDictionary<ActivityKind, int>? counts)
    {
        foreach (var chip in KindChips)
        {
            chip.Count = counts is null ? null : chip.Kinds.Sum(kind => counts.GetValueOrDefault(kind));
        }
    }

    private void ApplyDaySums(IReadOnlyList<ActivityDaySum>? sums, bool filtered)
    {
        _daySums = sums?.ToDictionary(s => s.Day);
        _sumsFiltered = filtered;
    }

    /// <summary>Bei „Alle Standorte“ mit verschiedenen Währungen (EUR und CHF) wäre eine Tagessumme falsch; dann zeigt der Tageskopf keine.</summary>
    private bool HasMixedCurrencies => IsAllLocations && LocationsSource?.Invoke().Select(l => l.Currency).Distinct().Count() > 1;

    /// <summary>„Zahlungen 1.250,00 € · Stornos -85,00 €“ (mit „(gefiltert)“ unter einem Filter); <c>null</c>, wenn der Tag keine Summe hat.</summary>
    private string? SumText(DateOnly day, string? currency)
    {
        if (_daySums?.GetValueOrDefault(day) is not { } sum || (sum.Payments == 0 && sum.Voids == 0) || HasMixedCurrencies)
        {
            return null;
        }

        var text = T(TextKeys.Keys.Activity.DaySum.Payments, new { amount = ActivityRow.Eur(sum.Payments, currency) }) + (sum.Voids != 0 ? $" · {T(TextKeys.Keys.Activity.DaySum.Voids, new { amount = ActivityRow.Eur(sum.Voids, currency) })}" : "");
        return _sumsFiltered ? text + " (gefiltert)" : text;
    }

    // ---------- Ausgabe (Excel und CSV) für die Leitung ----------

    /// <summary>Der Speicherdialog des Fensters; die Ansicht setzt ihn beim Einhängen.</summary>
    public IFileSaver? Files
    {
        get => _files;
        set
        {
            _files = value;
            if (_export is not null)
            {
                _export.Files = value;
            }
        }
    }

    /// <summary>Nur Inhaberin und Geschäftsführung; der Server prüft es ebenso.</summary>
    public bool CanExport => _user.Access?.Role is StaffRole.Owner or StaffRole.GeneralManager;

    /// <summary>Die Ausgabe des Verlaufs mit den Filtern der Liste; fehlt für alle anderen Rollen.</summary>
    public ExportViewModel? Export => CanExport
        ? _export ??= new ExportViewModel(_api, [.. ListExportOptions.Pair(T(TextKeys.Keys.Activity.Export.List), ExportPath, Translator)], translator: Translator)
        {
            Saved = text => Toast.Show(text),
            Failed = text => Error = text,
            Files = _files,
        }
        : null;

    private string ExportPath(string format)
    {
        var (from, until) = Range();
        var location = CurrentLocation();
        var scope = IsAllLocations || location is null ? "api/history/export" : $"api/locations/{location.Id}/history/export";
        return $"{scope}?format={format}&{string.Join('&', FilterParts(from, until))}";
    }
}
