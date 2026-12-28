using System.Collections.ObjectModel;
using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Hilfe und Handbuch (ADR 0079): die Hilfe-Seite (<c>help/index.html</c>) in einem eingebetteten Browser, beim
/// gesuchten Thema und Abschnitt (<c>?thema=…&amp;abschnitt=…</c>). Suche, Themenliste und Bilder zeichnet die Seite selbst, wie im Browser.
/// </summary>
/// <param name="serverWeb">Wurzel der Web-Adresse des Servers (<see cref="ServerWeb"/>); ohne Angabe <c>AISPA_TEAM_WEB_URL</c> (setzt der Aspire-AppHost).</param>
/// <param name="webRoot">Ordner <c>web</c> neben der App (Windows-Paket); ohne Angabe der Ordner der laufenden App. Der Browser ordnet ihn dem
/// virtuellen Host <see cref="VirtualHost"/> zu, die Hilfe-Seite liegt dann unter <c>https://help.aispa.local/help/index.html</c>.</param>
/// <param name="questions">Ablage der offenen Fragen an die Hilfe (Slice 56); ohne Angabe <see cref="UnansweredQuestionLog.Current"/>.</param>
/// <param name="prepare">Läuft vor dem ersten Anzeigen (<see cref="ShowAsync"/>), z. B. die Frage nach der Web-Adresse des Servers (<see cref="ServerWeb.LookUpAsync"/>).</param>
/// <param name="typeScale">Schriftstufe der App; der eingebettete Browser zoomt die Seite mit (<see cref="ZoomFactor"/>, T-155).</param>
/// <param name="translator">Texte aus dem Katalog; ohne Angabe Deutsch.</param>
/// <param name="theme">Farbschema der App; der eingebettete Browser zeigt dasselbe, bei „Wie Windows“ das des Systems (<see cref="ColorScheme"/>, ADR 0079 Nachtrag).</param>
public sealed partial class HelpViewModel(Func<Uri?>? serverWeb = null, string? webRoot = null, IUnansweredQuestionStore? questions = null,
    TimeProvider? time = null, Func<Task>? prepare = null, ITypeScaleController? typeScale = null, ThemeController? theme = null,
    ITranslator? translator = null) : LocalizedViewModel(translator, nameof(QuestionsTitle))
{
    /// <summary>Virtueller Hostname, dem der eingebettete Browser den Ordner <see cref="LocalFolder"/> zuordnet.</summary>
    public const string VirtualHost = "help.aispa.local";

    private readonly Func<Uri?> _serverWeb = serverWeb ?? ConfiguredServer;
    private readonly string _webRoot = webRoot ?? LocalServerPaths.Default.WebRoot;
    private int _shown;

    /// <summary>Zoom der Hilfe-Seite im Browser: derselbe Faktor wie in der App (<see cref="TypeScale.LayoutFactor"/>), 1,0 ohne Stufe.</summary>
    [ObservableProperty]
    public partial double ZoomFactor { get; private set; } = typeScale is null ? 1.0 : TypeScale.LayoutFactor(typeScale.Effective);

    /// <summary>Farbschema der Hilfe-Seite im Browser: Hell und Dunkel der App, bei „Wie Windows“ <see cref="BrowserColorScheme.Auto"/> (folgt dem System).</summary>
    [ObservableProperty]
    public partial BrowserColorScheme ColorScheme { get; private set; } = theme is null ? BrowserColorScheme.Auto : SchemeOf(theme.Choice);

    private static BrowserColorScheme SchemeOf(ThemeChoice choice) => choice switch
    {
        ThemeChoice.Light => BrowserColorScheme.Light,
        ThemeChoice.Dark => BrowserColorScheme.Dark,
        _ => BrowserColorScheme.Auto,
    };

    private PropertyChangedEventHandler? _themeHandler;

    /// <summary>Beginnt, auf Wechsel des Farbschemas der App zu hören (wie <see cref="FollowTypeScale"/>).</summary>
    public void FollowTheme()
    {
        if (theme is null || _themeHandler is not null)
        {
            return;
        }

        _themeHandler = (_, e) =>
        {
            if (e.PropertyName == nameof(ThemeController.Choice))
            {
                ColorScheme = SchemeOf(theme.Choice);
            }
        };
        theme.PropertyChanged += _themeHandler;
    }

    /// <summary>Hört nicht mehr auf das Farbschema; der Besitzer ruft es beim Abmelden.</summary>
    public void UnfollowTheme()
    {
        if (theme is not null && _themeHandler is not null)
        {
            theme.PropertyChanged -= _themeHandler;
        }

        _themeHandler = null;
    }

    private ITypeScaleController? _typeScaleWatched;
    private PropertyChangedEventHandler? _typeScaleHandler;

    /// <summary>Beginnt, auf Wechsel der Schriftstufe zu hören; der Aufruf kommt vom Besitzer, solange die Seite lebt.</summary>
    public void FollowTypeScale()
    {
        if (typeScale is null || _typeScaleWatched is not null)
        {
            return;
        }

        _typeScaleWatched = typeScale;
        _typeScaleHandler = (_, e) =>
        {
            if (e.PropertyName == nameof(ITypeScaleController.Effective))
            {
                ZoomFactor = TypeScale.LayoutFactor(typeScale.Effective);
            }
        };
        typeScale.PropertyChanged += _typeScaleHandler;
    }

    /// <summary>Hört nicht mehr auf die Schriftstufe; der Besitzer ruft es beim Abmelden, denn der Regler lebt länger als die Seite.</summary>
    public void UnfollowTypeScale()
    {
        if (_typeScaleWatched is not null && _typeScaleHandler is not null)
        {
            _typeScaleWatched.PropertyChanged -= _typeScaleHandler;
        }

        _typeScaleWatched = null;
        _typeScaleHandler = null;
    }

    /// <summary>Rolle der angemeldeten Person; die Suche der Hilfe reiht passende Abläufe vor.</summary>
    public StaffRole? Role { get; set; }

    /// <summary>Einzelplatz (ADR 0041): die Hilfe blendet Themen mit <c>betrieb: server</c> aus (<c>betrieb=einzelplatz</c> in der Adresse, T-110).</summary>
    public bool Standalone { get; set; }

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private IUnansweredQuestionStore Questions => questions ?? UnansweredQuestionLog.Current;

    /// <summary>Inhaber, Manager und Standortleitung sehen über der Hilfe die offenen Fragen an die Hilfe (Slice 56); alle anderen nicht.</summary>
    public bool CanReviewQuestions => Role is StaffRole.Owner or StaffRole.GeneralManager or StaffRole.Manager;

    /// <summary>Fragen ohne Treffer der letzten 90 Tage auf diesem PC, die neueste zuerst.</summary>
    public ObservableCollection<OpenQuestionRow> OpenQuestions { get; } = [];

    /// <summary>Die Liste ist aufgeklappt; zu Beginn zu, damit die Hilfe die ganze Fläche hat.</summary>
    [ObservableProperty]
    public partial bool QuestionsExpanded { get; set; }

    // Beim Aufklappen neu lesen: die Leitung kann inzwischen den Assistenten gefragt haben, während die Hilfe offen war.
    partial void OnQuestionsExpandedChanged(bool value)
    {
        if (value)
        {
            RefreshQuestions();
        }
    }

    public string QuestionsTitle => T(TextKeys.Keys.Help.Questions.Title, new { total = OpenQuestions.Count });

    public bool HasNoQuestions => OpenQuestions.Count == 0;

    /// <summary>Liest die Ablage neu; beim Anzeigen der Seite und nach „Erledigt“.</summary>
    public void RefreshQuestions()
    {
        OpenQuestions.Clear();
        if (CanReviewQuestions)
        {
            foreach (var entry in Questions.List(_time.GetUtcNow()))
            {
                OpenQuestions.Add(new OpenQuestionRow(entry, Meta(entry), T(TextKeys.Keys.Help.Questions.DoneName, new { question = entry.Question })));
            }
        }

        OnPropertyChanged(nameof(QuestionsTitle));
        OnPropertyChanged(nameof(HasNoQuestions));
    }

    [RelayCommand]
    private void MarkDone(OpenQuestionRow row)
    {
        Questions.Remove(row.Entry);
        RefreshQuestions();
    }

    private string Meta(UnansweredQuestion entry)
    {
        var parts = new List<string>();
        if (entry.Page is { } page)
        {
            parts.Add(HelpContent.Find($"seite-{page}")?.Title ?? page);
        }

        parts.Add(DisplayFormats.Current.Date(DayLayout.Local(entry.At, _time.LocalTimeZone)));
        if (entry.Count > 1)
        {
            parts.Add(T(TextKeys.Keys.Help.Questions.Asked, new { count = entry.Count }));
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Adresse der Hilfe-Seite mit Ziel; <c>null</c>, solange nichts geöffnet ist oder die Seite fehlt (dann steht <see cref="Error"/> da).</summary>
    [ObservableProperty]
    public partial Uri? Address { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    /// <summary>Die Seite kommt aus dem Ordner neben der App (über den virtuellen Host) und geht ohne Server und ohne Internet.</summary>
    public bool IsLocal => Address?.Host == VirtualHost;

    /// <summary>Ordner <c>web</c> des Windows-Pakets; der Browser ordnet ihn <see cref="VirtualHost"/> zu, bevor er die Seite lädt.</summary>
    public string LocalFolder => _webRoot;

    private string LocalPage => Path.Combine(_webRoot, "help", "index.html");

    /// <summary>Öffnet die Hilfe beim Thema (Kennung der Datei) und Abschnitt (Anker); ohne Thema steht die Übersicht da.</summary>
    public void Show(string? topic, string? section)
    {
        var page = FindPage();
        if (page is null)
        {
            Address = null;
            Error = T(TextKeys.Keys.Help.Error.NotBuiltIn);
            return;
        }

        Error = null;
        // Die laufende Nummer macht jede Adresse neu, damit der Browser auch dann dorthin springt, wenn er schon einmal dort war und weitergeklickt wurde.
        var query = new List<string>();
        if (topic is not null)
        {
            query.Add($"thema={Uri.EscapeDataString(topic)}");
            if (section is not null)
            {
                query.Add($"abschnitt={Uri.EscapeDataString(section)}");
            }
        }

        // Nur eingebettet meldet die Seite Strg+Leertaste, F1 und in der Leiste Esc an die App (appShortcuts.ts).
        query.Add("eingebettet=1");
        if (InPanel)
        {
            query.Add("ansicht=leiste");
        }

        query.Add($"oberflaeche={HelpContent.Surface}");
        if (HelpContent.RoleKey(Role) is { } role)
        {
            query.Add($"rolle={role}");
        }

        if (Standalone)
        {
            query.Add("betrieb=einzelplatz");
        }

        // Die Seite stellt sich nach dem Farbschema der App um (web/src/help/helpScheme.ts); ohne Angabe folgt sie dem System.
        // Ein späterer Wechsel läuft über das Skript (HelpBrowser), die Adresse ändert sich dafür nicht; sie gilt für den nächsten Aufruf.
        if (SchemeParameter is { } scheme)
        {
            query.Add(scheme);
        }

        query.Add($"n={++_shown}");
        Address = new UriBuilder(page) { Query = string.Join('&', query) }.Uri;
    }

    private string? SchemeParameter => ColorScheme switch
    {
        BrowserColorScheme.Light => "schema=hell",
        BrowserColorScheme.Dark => "schema=dunkel",
        _ => null,
    };

    /// <summary>
    /// Die Adresse mit dem Farbschema von jetzt: Lädt der Browser eine offene Adresse neu (die Seite kommt wieder ins Bild),
    /// trägt sie sonst noch das Schema vom Öffnen.
    /// </summary>
    public Uri WithCurrentScheme(Uri address)
    {
        var query = address.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !part.StartsWith("schema=", StringComparison.Ordinal)).ToList();
        if (SchemeParameter is { } scheme)
        {
            query.Add(scheme);
        }

        return new UriBuilder(address) { Query = string.Join('&', query) }.Uri;
    }

    /// <summary>Wie <see cref="Show"/>, aber erst, wenn die Vorbereitung (Web-Adresse des Servers) fertig ist.</summary>
    public async Task ShowAsync(string? topic, string? section)
    {
        if (prepare is not null)
        {
            await prepare().ConfigureAwait(true);
        }

        Show(topic, section);
    }

    /// <summary>Beim ersten Anzeigen ohne Ziel die Übersicht öffnen; ein Thema, das inzwischen geöffnet wurde, bleibt.</summary>
    public void EnsureShown()
    {
        RefreshQuestions();
        _ = ShowOverviewAsync();
    }

    private async Task ShowOverviewAsync()
    {
        if (prepare is not null)
        {
            await prepare().ConfigureAwait(true);
        }

        if (Address is null && Error is null)
        {
            Show(null, null);
        }
    }

    /// <summary>Strg+Leertaste im eingebetteten Browser (Nachricht <c>{"type":"companion"}</c>, <c>appShortcuts.ts</c>): die Shell schaltet „KI und Hilfe“ wie beim Kurzbefehl.</summary>
    public event Action? CompanionRequested;

    /// <summary>Esc in der Hilfe der Leiste (Nachricht <c>{"type":"escape"}</c>): die Leiste schließt den Hilfe-Bereich.</summary>
    public event Action? CloseRequested;

    /// <summary>F1 im eingebetteten Browser (Nachricht <c>{"type":"f1"}</c>): die App zeigt die Hilfe zum Fokus wie bei F1 außerhalb des Browsers.</summary>
    public event Action? KeyHelpRequested;

    /// <summary>Klick, Taste oder Mausrad in der Hilfe-Seite (Nachricht <c>{"type":"activity"}</c>, <c>helpActivity.ts</c>): zählt wie eine Eingabe im Fenster, das sie selbst nicht sieht.</summary>
    public event Action? ActivityNoted;

    /// <summary>Die Hilfe steht in der Leiste „KI und Hilfe“: die Seite zeigt im Modus <c>ansicht=leiste</c> nur das Thema oder den Abschnitt, ohne Navigation.</summary>
    public bool InPanel { get; init; }

    /// <summary>Nachricht der Hilfe-Seite; alles außer „companion“, „escape“, „f1“ und „activity“ ignoriert die App.</summary>
    public void OnWebMessage(string? body)
    {
        switch (WebMessage.TypeOf(body))
        {
            case "companion":
                CompanionRequested?.Invoke();
                break;
            case "escape":
                CloseRequested?.Invoke();
                break;
            case "f1":
                KeyHelpRequested?.Invoke();
                break;
            case "activity":
                ActivityNoted?.Invoke();
                break;
        }
    }

    /// <summary>Der Ordner ließ sich dem virtuellen Host nicht zuordnen (kein WebView2): die Hilfe lässt sich nicht öffnen.</summary>
    public void ReportMappingFailed()
    {
        Address = null;
        Error = T(TextKeys.Keys.Help.Error.MappingFailed);
    }

    /// <summary>Der Browser konnte die Seite nicht laden; <paramref name="reason"/> ist der technische Grund.</summary>
    public void ReportOpenFailed(string reason)
    {
        Address = null;
        Error = T(TextKeys.Keys.Help.Error.OpenFailed, new { reason });
    }

    /// <summary>Der Server liefert die Hilfe-Seite nicht aus (<see cref="HelpPageCheck"/>): der Grund steht statt der Seite da.</summary>
    public void ReportServerProblem(string problem)
    {
        Address = null;
        Error = problem;
    }

    /// <summary>Nur die Hilfe-Seite selbst (oder die Seiten des eigenen Servers) bleibt in der App; alles andere öffnet im Standardbrowser.</summary>
    public bool IsOwnPage(Uri uri) => Address is { } own
        && Uri.Compare(uri, own, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    private Uri? FindPage() => File.Exists(LocalPage)
        ? new Uri($"https://{VirtualHost}/help/index.html")
        : _serverWeb() is { } web ? new Uri(web, "help/") : null;

    private static Uri? ConfiguredServer() =>
        Uri.TryCreate(Environment.GetEnvironmentVariable("AISPA_TEAM_WEB_URL"), UriKind.Absolute, out var url) ? new Uri(url, "/") : null;
}

/// <summary>Eine Zeile der Liste „Offene Fragen an die Hilfe“: Frage, darunter Seite, Datum und Anzahl; der Knopf „Erledigt“ nennt die Frage für den Screenreader.</summary>
public sealed record OpenQuestionRow(UnansweredQuestion Entry, string Meta, string DoneLabel)
{
    public string Question => Entry.Question;
}

/// <summary>Farbschema, das die App der Hilfe-Seite sagt: in der Adresse (<c>schema</c>) und beim Wechsel per Skript; <c>Auto</c> lässt die Seite dem System folgen.</summary>
public enum BrowserColorScheme
{
    Auto = 0,
    Light = 1,
    Dark = 2,
}
