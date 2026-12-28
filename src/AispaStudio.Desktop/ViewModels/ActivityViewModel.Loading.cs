using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

public sealed partial class ActivityViewModel
{
    /// <summary>Beim Öffnen der Seite: die Liste immer neu laden (es ist inzwischen etwas passiert).</summary>
    public Task RefreshAsync()
    {
        SyncLocations(followCalendar: false);
        return ReloadAsync();
    }

    /// <summary>
    /// Öffnen über die Navigation: Heute und keine Filter, dann laden. Nach „Storniert n“ im Kalender (<see cref="ShowDayAsync"/>) bleiben dessen Filter einmal stehen.
    /// </summary>
    public Task OpenAsync()
    {
        SyncLocations(followCalendar: true);
        if (_keepFiltersOnce)
        {
            _keepFiltersOnce = false;
        }
        else
        {
            ClearFilters(resetPeriod: true);
        }

        return ReloadAsync();
    }

    /// <summary>
    /// Die Personen im Zeitraum für das Feld „Person“, aus der Antwort des Servers (für jede Rolle gleich): fehlende kommen dazu, überzählige gehen, nach Namen sortiert.
    /// Bestehende Einträge bleiben dieselben Objekte, damit das Auswahlfeld seine Wahl behält; die gewählte Person bleibt auch dann, wenn die Antwort sie nicht nennt.
    /// </summary>
    private void SyncPeople(IReadOnlyList<ActivityActor>? actors)
    {
        // Index 0 ist „Alle Personen“, Index 1 „Ich (Name)“; danach folgen die Personen aus der Antwort (ohne die angemeldete, die schon als „Ich“ dasteht).
        var wanted = (actors ?? []).Where(a => a.Id != _user.Id).Select(a => new ActivityPersonOption(a.Id, a.Name)).ToList();
        if (Person.UserId is not null && Person.UserId != _user.Id && !wanted.Contains(Person))
        {
            wanted.Add(Person);
        }

        wanted.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name));
        for (var i = People.Count - 1; i >= FirstOtherPerson; i--)
        {
            if (!wanted.Contains(People[i]))
            {
                People.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (People.Count <= i + FirstOtherPerson || People[i + FirstOtherPerson] != wanted[i])
            {
                People.Insert(i + FirstOtherPerson, wanted[i]);
            }
        }

        OnPropertyChanged(nameof(HasPersonChoice));
    }

    /// <summary>
    /// „Storniert n“ im Kalender: der Verlauf zeigt die Einträge der Termine dieses Tages (egal, wann sie entstanden) und nur die Art <paramref name="kind"/>; alle anderen Filter sind aus.
    /// Die Filter stehen sofort, auch bevor die Antwort da ist.
    /// </summary>
    public async Task ShowDayAsync(DateOnly day, ActivityKind kind)
    {
        _keepFiltersOnce = true;
        _searchVersion++;
        SyncLocations(followCalendar: true);
        _suspended = true;
        Query = "";
        Person = People[0];
        Channel = Channels[0];
        AppointmentFilter = null;
        TimeFrom = TimeUntil = null;
        foreach (var chip in KindChips)
        {
            chip.IsOn = chip.Kinds.Contains(kind);
        }

        AppointmentDay = day;
        Period = ActivityPeriod.None;
        _suspended = false;
        RaiseFilterState();
        await ReloadAsync().ConfigureAwait(true);
    }

    /// <summary>Lädt die erste Seite mit den gesetzten Filtern; eine ältere, langsamere Antwort überschreibt keine neuere.</summary>
    public async Task ReloadAsync()
    {
        if (CurrentLocation() is not { } location)
        {
            return;
        }

        var (from, until) = Range();
        if (until < from)
        {
            Error = T(TextKeys.Keys.Activity.View.Error);
            return;
        }

        var version = ++_version;
        var (filtered, narrowed) = (HasFilter, NarrowsList);
        _loaded = true;
        IsLoading = true;
        Error = null;
        var result = await _api.GetAsync<ActivityPage>(HistoryPath(location, from, until, before: null)).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        IsLoading = false;
        DropPanel();
        Rows.Clear();
        Selected = null;
        _count = result.Value is { Matching: { } matching, All: { } all } ? (matching, all, narrowed) : null;
        if (result.Value is not { } page)
        {
            Error = result.Error ?? T(TextKeys.Keys.Activity.View.Error2);
            HasMore = false;
            Refreshed();
            return;
        }

        ApplyDaySums(page.DaySums, filtered);
        ApplyCounts(page.KindCounts);
        Append(page, location);
        SyncPeople(page.Actors);
        Refreshed();
    }

    /// <summary>Hängt die nächste Seite an (beim Scrollen ans Ende und über „Weitere laden“); Einträge desselben Tages kommen in die bestehende Gruppe.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public async Task LoadMoreAsync()
    {
        if (!HasMore || IsLoading || _nextBefore is not { } before || CurrentLocation() is not { } location)
        {
            return;
        }

        var (from, until) = Range();
        var version = _version;
        IsLoading = true;
        var result = await _api.GetAsync<ActivityPage>(HistoryPath(location, from, until, before)).ConfigureAwait(true);
        if (version != _version)
        {
            return;
        }

        IsLoading = false;
        if (result.Value is not { } page)
        {
            Error = result.Error ?? T(TextKeys.Keys.Activity.View.Error3);
            Refreshed();
            return;
        }

        Append(page, location);
        Refreshed();
    }

    private void Refreshed()
    {
        OnPropertyChanged(nameof(ShowLoading));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(ShowMore));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasCount));
        OnPropertyChanged(nameof(PillSizes));
    }

    /// <summary>Die Filter der Liste als Anfrageteile; der Export nimmt dieselben.</summary>
    private List<string> FilterParts(DateOnly from, DateOnly until)
    {
        // Der Termintag ersetzt den Zeitraum (Änderungszeit): beide zusammen zeigten nur Einträge, die am Termintag entstanden.
        var query = AppointmentDay is { } appointmentDay
            ? new List<string> { $"appointmentDay={WireFormat.Date(appointmentDay)}" }
            : [$"from={WireFormat.Date(from)}", $"until={WireFormat.Date(until)}"];
        if (TimeFrom is { } timeFrom)
        {
            query.Add($"timeFrom={Hhmm(timeFrom)}");
        }

        if (TimeUntil is { } timeUntil)
        {
            query.Add($"timeUntil={Hhmm(timeUntil)}");
        }

        query.AddRange(KindChips.Where(c => c.IsOn).SelectMany(c => c.Kinds).Select(k => $"kinds={k}"));
        if (Person.UserId is { } actor)
        {
            query.Add($"actor={Uri.EscapeDataString(actor)}");
        }

        if (Channel.Channel is { } channel)
        {
            query.Add($"channel={channel}");
        }

        if (AppointmentFilter is { } appointment)
        {
            query.Add($"appointmentId={appointment.Id}");
        }

        if (Query.Trim() is { Length: > 0 } search)
        {
            query.Add($"search={Uri.EscapeDataString(search)}");
        }

        return query;
    }

    private string HistoryPath(LocationDto location, DateOnly from, DateOnly until, long? before)
    {
        var query = FilterParts(from, until);
        if (before is { } cursor)
        {
            query.Add($"before={cursor.ToString(CultureInfo.InvariantCulture)}");
        }

        return $"{(IsAllLocations ? "api/history" : $"api/locations/{location.Id}/history")}?{string.Join('&', query)}";
    }

    private void Append(ActivityPage page, LocationDto location)
    {
        var today = Today();
        var lastDay = Rows.OfType<ActivityDayHeader>().LastOrDefault()?.Day;
        foreach (var entry in page.Items)
        {
            // Bei „Alle Standorte“ gilt die Ortszeit und Währung des Standorts der Zeile; Einträge ohne Standort folgen dem Bezug.
            var place = LocationOf(entry) ?? location;
            var zone = TimeZoneInfo.FindSystemTimeZoneById(place.TimeZone);
            var local = DayLayout.Local(entry.At, zone);
            var day = DateOnly.FromDateTime(local);
            if (lastDay != day)
            {
                Rows.Add(new ActivityDayHeader(day, DayTitle(day, today), SumText(day, location.Currency)));
                lastDay = day;
            }

            Rows.Add(new ActivityRow(entry, local.ToString("HH:mm", CultureInfo.InvariantCulture),
                entry.AppointmentStart is { } start ? ActivityRow.StartText(DayLayout.Local(start, zone), Translator) : null, place.Currency, RowActions, IsAllLocations ? entry.LocationName : null, Translator));
        }

        _nextBefore = page.NextBefore;
        HasMore = page.NextBefore is not null;
        MarkRelated(Selected);
    }

    /// <summary>„Heute, Montag, 9. November“, „Gestern, Sonntag, 8. November“, sonst „Freitag, 6. November“; in einem anderen Jahr mit Jahreszahl.</summary>
    private string DayTitle(DateOnly day, DateOnly today)
    {
        var text = day.ToString(day.Year == today.Year ? "dddd, d. MMMM" : "dddd, d. MMMM yyyy", DisplayFormats.Names);
        return day == today ? T(TextKeys.Keys.Activity.DayHeader.Today, new { date = text })
            : day == today.AddDays(-1) ? T(TextKeys.Keys.Activity.DayHeader.Yesterday, new { date = text }) : text;
    }
}
