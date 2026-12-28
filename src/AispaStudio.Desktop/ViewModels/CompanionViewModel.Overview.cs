using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Tagesüberblick beim Öffnen (Handlungsbedarf, Tag in Zahlen, nächste Gäste) statt Beispielfragen, und der Stand „KI eingerichtet“. Ohne KI bleiben Namenssuche,
/// Überblick und Hilfe; dann heißt das Feld „Suche“. Lässt sich der Überblick nicht laden, entfällt er ohne Meldung.
/// </summary>
public sealed partial class CompanionViewModel
{
    private int _overviewRequest;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsOverview), nameof(ActionRows), nameof(HasActionRows), nameof(DayFigures), nameof(HasDayFigures), nameof(NextRows), nameof(HasNextRows))]
    [NotifyPropertyChangedFor(nameof(AiConfigured), nameof(SearchTitle), nameof(QuestionPlaceholder), nameof(AskText), nameof(ScopeText))]
    public partial AssistantOverview? Overview { get; private set; }

    /// <summary>Der Überblick steht, solange keine Antwort und keine laufende Frage seinen Platz braucht.</summary>
    public bool ShowsOverview => Overview is not null && !HasAnswer && !IsAsking;

    public IReadOnlyList<CompanionRow> ActionRows => [.. (Overview?.Action ?? []).Select(i => new CompanionRow(i))];

    public bool HasActionRows => ActionRows.Count > 0;

    public IReadOnlyList<AssistantFigure> DayFigures => Overview?.Day ?? [];

    public bool HasDayFigures => DayFigures.Count > 0;

    public IReadOnlyList<CompanionRow> NextRows => [.. (Overview?.NextGuests ?? []).Select(i => new CompanionRow(i))];

    public bool HasNextRows => NextRows.Count > 0;

    /// <summary>
    /// Freie Fragen an die KI sind möglich (eingerichtet, nicht: erreichbar). Solange der Server es noch nicht gesagt hat (nichts geladen, keine Verbindung),
    /// behauptet die Leiste nicht, die KI fehle.
    /// </summary>
    public bool AiConfigured => Answer?.AiConfigured ?? Overview?.AiConfigured ?? true;

    public string SearchTitle => T(AiConfigured ? TextKeys.Keys.Companion.Search.AssistantTitle : TextKeys.Keys.Companion.Search.Title);

    public string QuestionPlaceholder => T(AiConfigured ? TextKeys.Keys.Ai.Label.QuestionPlaceholder : TextKeys.Keys.Companion.Search.Placeholder);

    public string AskText => T(AiConfigured ? TextKeys.Keys.Companion.Search.Ask : TextKeys.Keys.Companion.Search.Find);

    public string ScopeText => T(AiConfigured ? TextKeys.Keys.Ai.Label.AssistantScope : TextKeys.Keys.Companion.Search.Scope);

    /// <summary>Sprung zu „Meldungen“ (Shell: Seitenleiste im Kalender); der Überblick baut sie nicht nach.</summary>
    public Action? MessagesRequested { get; set; }

    public bool CanOpenMessages => CanBook && MessagesRequested is not null;

    [RelayCommand]
    private void OpenMessages() => MessagesRequested?.Invoke();

    /// <summary>Lädt den Überblick des gewählten Standorts neu; eine überholte Antwort wird verworfen.</summary>
    public async Task LoadOverviewAsync()
    {
        if (!CanAsk)
        {
            return;
        }

        var request = ++_overviewRequest;
        var location = _location();
        var result = await _api.GetAsync<AssistantOverview>(location is null ? "api/assistant/overview" : $"api/assistant/overview?locationId={location}");
        if (request == _overviewRequest)
        {
            Overview = result.Ok ? result.Value : null;
        }
    }
}
