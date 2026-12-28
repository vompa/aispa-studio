using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Neulesen der Stammdaten (Standorte, Personen, Räume, Behandlungen): sie bleiben sonst zwischengespeichert, solange der Standort derselbe ist (T-436).</summary>
public partial class CalendarViewModel
{
    private bool _masterDataStale;
    private bool _keepingLocation;

    /// <summary>Zählt die Läufe: ein überholter übernimmt nichts, sonst ersetzte eine späte alte Antwort die neuere.</summary>
    private int _reading;

    /// <summary>Warum die Stammdaten veraltet sind; <see cref="LoadAsync"/> zeigt es weiter, bis das Neulesen gelingt.</summary>
    private string? _masterDataError;

    /// <summary>Das letzte Laden des Tages ist gescheitert; das nächste Anzeigen und der Takt der Shell holen es nach.</summary>
    private bool _dayFailed;

    /// <summary>Das laufende Neulesen bis zum gezeichneten Tag; Sprünge aus anderen Seiten warten darauf, bevor sie ein Formular öffnen.</summary>
    public Task Ready { get; private set; } = Task.CompletedTask;

    /// <summary>In der Verwaltung oder im Assistenten kann sich etwas geändert haben; gelesen wird beim nächsten Anzeigen des Kalenders.</summary>
    public void MarkMasterDataStale() => _masterDataStale = true;

    /// <summary>„Aktualisieren“, F5 und „Erneut versuchen“: Stammdaten und Tag neu lesen.</summary>
    [RelayCommand]
    public Task RefreshAsync()
    {
        _masterDataStale = true;
        return ReturnAsync(dayStale: true);
    }

    /// <summary>Der Kalender wird wieder gezeigt: liest vorgemerkte Stammdaten und lädt den Tag nur, wenn sich dort etwas geändert hat oder er selbst veraltet ist.</summary>
    public async Task ReturnAsync(bool dayStale)
    {
        dayStale |= _dayFailed;
        if (!_masterDataStale)
        {
            if (dayStale)
            {
                await LoadAsync().ConfigureAwait(true);
            }

            return;
        }

        var reading = ReadAsync(dayStale);
        Ready = reading;
        if (await reading.ConfigureAwait(true) is { } shown)
        {
            await LoadDetailsAsync(shown.Location, shown.Date).ConfigureAwait(true);
        }
    }

    private async Task<(LocationDto Location, DateOnly Date)?> ReadAsync(bool dayStale) =>
        await ReloadMasterDataAsync().ConfigureAwait(true) || dayStale ? await LoadDayAsync().ConfigureAwait(true) : null;

    /// <returns>Ob der Tag neu zu laden ist.</returns>
    private async Task<bool> ReloadMasterDataAsync()
    {
        var run = ++_reading;
        var before = Location?.Id;
        _masterDataStale = false;
        var locations = await _api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true);
        if (run != _reading)
        {
            return false;
        }

        // Ohne Verbindung kommt der lokale Stand: er ist nicht neuer als der gezeigte, das Neulesen steht also noch aus.
        if (locations.Value is not { } list || locations.CachedAt is not null)
        {
            _masterDataStale = true;
            SetMasterDataError(locations.Error);
            return _resources is null;
        }

        var chosenMeanwhile = Location?.Id != before;
        var switched = ApplyLocations(list);
        if (switched || _resources is null || Location is not { } location)
        {
            // Die Stammdaten liest LoadDayAsync; nach einer Wahl in der Zwischenzeit lädt schon die Wahl selbst.
            SetMasterDataError(null);
            return switched || !chosenMeanwhile;
        }

        var resources = await _api.GetAsync<LocationResources>($"api/locations/{location.Id}/resources").ConfigureAwait(true);
        if (run != _reading || location.Id != Location?.Id)
        {
            return false;
        }

        if (resources.Value is not { } read || resources.CachedAt is not null)
        {
            _masterDataStale = true;
            SetMasterDataError(resources.Error);
            return false;
        }

        SetMasterDataError(null);
        if (Same(read, _resources))
        {
            return false;
        }

        ApplyResources(read, Location);
        return true;
    }

    private void SetMasterDataError(string? error)
    {
        if (error is not null || Error == _masterDataError)
        {
            Error = error;
        }

        _masterDataError = error;
    }

    /// <summary>
    /// Übernimmt die Standortliste. Unveränderte Standorte behalten ihr Objekt, und der gewählte bleibt gewählt, ohne Warteliste, Lücken oder Tagesplan zu schließen.
    /// Gibt es ihn nicht mehr oder war noch keiner da, gilt der erste.
    /// </summary>
    /// <returns>Ob jetzt ein anderer Standort gewählt ist.</returns>
    private bool ApplyLocations(List<LocationDto> list)
    {
        List<LocationDto> merged = [.. list.Select(l => Locations.FirstOrDefault(old => old.Id == l.Id && Same(old, l)) ?? l)];
        if (merged.SequenceEqual(Locations, ReferenceEqualityComparer.Instance))
        {
            return false;
        }

        var kept = merged.Find(l => l.Id == Location?.Id);
        _keepingLocation = kept is not null;
        _showingDay = true;
        try
        {
            // Die Auswahlliste kann beim Tausch die Auswahl leeren; danach steht der Standort wieder da.
            Locations = merged;
            OnPropertyChanged(nameof(Locations));
            OnPropertyChanged(nameof(HasLocationChoice));
            // Der Name neben dem Datum erscheint erst ab dem zweiten Standort.
            OnPropertyChanged(nameof(LocationSuffix));
            Location = kept ?? merged.FirstOrDefault();
        }
        finally
        {
            _showingDay = false;
            _keepingLocation = false;
        }

        return kept is null;
    }

    private void ApplyResources(LocationResources resources, LocationDto location)
    {
        _resources = resources;
        _zone = TimeZoneInfo.FindSystemTimeZoneById(location.TimeZone);
        OnPropertyChanged(nameof(HasAreas));
    }

    /// <summary>Die Verträge enthalten Listen, die ein Record nur als Verweis vergleicht; verglichen wird deshalb der Inhalt.</summary>
    private static bool Same<T>(T a, T b) => JsonSerializer.Serialize(a, ApiClient.Json) == JsonSerializer.Serialize(b, ApiClient.Json);
}
