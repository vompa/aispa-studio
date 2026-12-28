using System.Globalization;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Eine Zeile der Öffnungszeiten eines Standorts (Standorte &amp; Räume, R05 Slice 95): Wochentag mit Häkchen „geöffnet“ und Beginn und Ende als Uhrzeit.
/// Hat ein Tag mehrere Zeiträume (die API erlaubt es, das Web zeigt nur einen), bleiben die weiteren unverändert erhalten.
/// </summary>
public sealed partial class OpeningDayViewModel(DayOfWeek day, ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(Label), nameof(OpensName), nameof(ClosesName))
{
    /// <summary>Die Wochentage in der Reihenfolge der Maske, Montag zuerst; die eine Liste für Standorte und den Assistenten „Betrieb einrichten“.</summary>
    public static readonly DayOfWeek[] Weekdays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private static readonly TimeOnly DefaultOpens = new(9, 0);
    private static readonly TimeOnly DefaultCloses = new(18, 0);

    private IReadOnlyList<OpeningHours> _rest = [];

    public DayOfWeek Day { get; } = day;

    /// <summary>„Montag“ …; auch der Name des Häkchens für den Screenreader.</summary>
    public string Label => T(Keys.Name);

    public string OpensName => T(Keys.Opens);

    public string ClosesName => T(Keys.Closes);

    private (string Name, string Opens, string Closes) Keys => Day switch
    {
        DayOfWeek.Monday => (TextKeys.Keys.Common.Weekday.Monday.Name, TextKeys.Keys.Common.Weekday.Monday.Opens, TextKeys.Keys.Common.Weekday.Monday.Closes),
        DayOfWeek.Tuesday => (TextKeys.Keys.Common.Weekday.Tuesday.Name, TextKeys.Keys.Common.Weekday.Tuesday.Opens, TextKeys.Keys.Common.Weekday.Tuesday.Closes),
        DayOfWeek.Wednesday => (TextKeys.Keys.Common.Weekday.Wednesday.Name, TextKeys.Keys.Common.Weekday.Wednesday.Opens, TextKeys.Keys.Common.Weekday.Wednesday.Closes),
        DayOfWeek.Thursday => (TextKeys.Keys.Common.Weekday.Thursday.Name, TextKeys.Keys.Common.Weekday.Thursday.Opens, TextKeys.Keys.Common.Weekday.Thursday.Closes),
        DayOfWeek.Friday => (TextKeys.Keys.Common.Weekday.Friday.Name, TextKeys.Keys.Common.Weekday.Friday.Opens, TextKeys.Keys.Common.Weekday.Friday.Closes),
        DayOfWeek.Saturday => (TextKeys.Keys.Common.Weekday.Saturday.Name, TextKeys.Keys.Common.Weekday.Saturday.Opens, TextKeys.Keys.Common.Weekday.Saturday.Closes),
        _ => (TextKeys.Keys.Common.Weekday.Sunday.Name, TextKeys.Keys.Common.Weekday.Sunday.Opens, TextKeys.Keys.Common.Weekday.Sunday.Closes),
    };

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>Beginn als <c>HH:mm</c>, wie ihn das Uhrzeitfeld bestätigt; leer, wenn die Eingabe gelöscht wurde.</summary>
    [ObservableProperty]
    public partial string OpensText { get; set; } = "";

    [ObservableProperty]
    public partial string ClosesText { get; set; } = "";

    /// <summary>Am Tag hat die Eingabe noch nichts Lesbares: Beginn oder Ende fehlt.</summary>
    public bool IsIncomplete => IsOpen && (!TryTime(OpensText, out _) || !TryTime(ClosesText, out _));

    /// <summary>Stellt die Zeile aus den Zeiträumen des Tages her; keiner heißt geschlossen.</summary>
    public void Apply(IEnumerable<OpeningHours> hours)
    {
        var list = hours.Where(h => h.Day == Day).ToList();
        IsOpen = list.Count > 0;
        OpensText = Format(list.Count > 0 ? list[0].Opens : DefaultOpens);
        ClosesText = Format(list.Count > 0 ? list[0].Closes : DefaultCloses);
        _rest = [.. list.Skip(1)];
    }

    /// <summary>Was an die API geht: der Zeitraum der Zeile und die unveränderten weiteren; geschlossen heißt kein Eintrag.</summary>
    public IEnumerable<OpeningHours> Hours()
    {
        if (!IsOpen)
        {
            yield break;
        }

        if (TryTime(OpensText, out var opens) && TryTime(ClosesText, out var closes))
        {
            yield return new OpeningHours(Day, opens, closes);
        }

        foreach (var more in _rest)
        {
            yield return more;
        }
    }

    /// <summary>Gleich, wenn Zustand und Zeiten gleich sind (für die Frage „geändert?“).</summary>
    public string Signature => IsOpen ? $"{Day}:{OpensText}-{ClosesText}" : $"{Day}:zu";

    private static string Format(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static bool TryTime(string text, out TimeOnly time) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}
