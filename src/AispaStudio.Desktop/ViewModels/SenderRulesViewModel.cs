using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Plattform einer Absenderregel in der Auswahl (<c>PLATFORM</c> in <c>SenderRulesSection.tsx</c>).</summary>
public sealed record PlatformOption(SenderPlatform Value, string Label)
{
    public static IReadOnlyList<PlatformOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(SenderPlatform.Treatwell, "Treatwell"),
            new(SenderPlatform.Other, text.Translate(TextKeys.Keys.Sender.Platform.Other)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Verarbeitung einer Absenderregel in der Auswahl (<c>HANDLING</c> in <c>SenderRulesSection.tsx</c>).</summary>
public sealed record HandlingOption(SenderHandling Value, string Label)
{
    public static IReadOnlyList<HandlingOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(SenderHandling.Automatic, text.Translate(TextKeys.Keys.Sender.Handling.Automatic)),
            new(SenderHandling.Hold, text.Translate(TextKeys.Keys.Sender.Handling.Hold)),
            new(SenderHandling.Suggest, text.Translate(TextKeys.Keys.Sender.Handling.Suggest)),
            new(SenderHandling.Ignore, text.Translate(TextKeys.Keys.Sender.Handling.Ignore)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Eine Absenderregel in der Tabelle; jede Änderung an Plattform, Verarbeitung, Aktiv oder Notiz speichert die Zeile sofort.</summary>
public sealed partial class SenderRuleRow : LocalizedViewModel
{
    private readonly Func<SenderRuleRow, SenderRuleInput, Task> _changed;
    private bool _applying;
    private int _waiting;
    private SenderRuleDto _saved;

    public SenderRuleRow(SenderRuleDto rule, IReadOnlyList<PlatformOption> platforms, IReadOnlyList<HandlingOption> handlings, Func<SenderRuleRow, SenderRuleInput, Task> changed,
        Func<SenderRuleRow, Task> delete, ITranslator? translator = null)
        : base(translator, nameof(PlatformName), nameof(HandlingName), nameof(ActiveName), nameof(NoteName), nameof(DeleteName))
    {
        _applying = true;
        _changed = changed;
        Platforms = platforms;
        Handlings = handlings;
        Platform = platforms[0];
        Handling = handlings[0];
        Id = rule.Id;
        Pattern = rule.Pattern;
        _saved = rule;
        Show(rule);
        DeleteCommand = new AsyncRelayCommand(() => delete(this));
    }

    public Guid Id { get; }

    public string Pattern { get; }

    /// <summary>Die Auswahllisten der Maske; <see cref="Platform"/> und <see cref="Handling"/> stammen daraus.</summary>
    public IReadOnlyList<PlatformOption> Platforms { get; }

    public IReadOnlyList<HandlingOption> Handlings { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    /// <summary>Die Regel ist gelöscht; ein noch laufender oder wartender Speichervorgang meldet nichts mehr.</summary>
    public bool IsRemoved { get; set; }

    /// <summary>Name für Screenreader zu Plattform und Verarbeitung (die Zeile nennt sonst nur den Typnamen).</summary>
    public string PlatformName => T(TextKeys.Keys.Sender.RuleRow.PlatformName, new { pattern = Pattern });

    public string HandlingName => T(TextKeys.Keys.Sender.RuleRow.HandlingName, new { pattern = Pattern });

    public string ActiveName => T(TextKeys.Keys.Sender.RuleRow.ActiveName, new { pattern = Pattern });

    public string NoteName => T(TextKeys.Keys.Sender.RuleRow.NoteName, new { pattern = Pattern });

    public string DeleteName => T(TextKeys.Keys.Sender.RuleRow.DeleteName, new { pattern = Pattern });

    [ObservableProperty]
    public partial PlatformOption Platform { get; set; }

    [ObservableProperty]
    public partial HandlingOption Handling { get; set; }

    [ObservableProperty]
    public partial bool Active { get; set; }

    /// <summary>Vom Server abgelehnte Verarbeitung (masken.md, R8); verschwindet mit der nächsten Änderung der Zeile.</summary>
    [ObservableProperty]
    public partial string? HandlingError { get; private set; }

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    /// <summary>Was gespeichert würde; die Notiz leer ist „keine Angabe“.</summary>
    public SenderRuleInput Input() => new(Pattern, Platform.Value, Handling.Value, Active, NoteValue());

    /// <summary>Die Notiz wird beim Verlassen des Feldes gespeichert, wenn sie sich geändert hat (wie <c>onBlur</c> im Web).</summary>
    public Task CommitNoteAsync() => NoteValue() == _saved.Note ? Task.CompletedTask : Enqueue();

    /// <summary>Der Server hat die Zeile angenommen: der Stand wird gemerkt und nur angezeigt, wenn keine weitere Änderung dieser Zeile wartet.</summary>
    public void Saved(SenderRuleDto rule)
    {
        _saved = rule;
        HandlingError = null;
        if (--_waiting == 0)
        {
            Show(rule);
        }
    }

    /// <summary>Zeigt den Fehler des Servers unter „Verarbeitung“.</summary>
    public void RejectHandling(string error) => HandlingError = error;

    /// <summary>Der Server hat die Zeile abgelehnt: sie zeigt wieder den gespeicherten Stand, wenn keine weitere Änderung dieser Zeile wartet.</summary>
    public void Failed()
    {
        if (--_waiting == 0)
        {
            Show(_saved);
        }
    }

    private void Show(SenderRuleDto rule)
    {
        _applying = true;
        Platform = Platforms.First(p => p.Value == rule.Platform);
        Handling = Handlings.First(h => h.Value == rule.Handling);
        Active = rule.Active;
        Note = rule.Note ?? "";
        _applying = false;
    }

    private Task Enqueue()
    {
        _waiting++;
        return _changed(this, Input());
    }

    private string? NoteValue() => Note.Trim().Length == 0 ? null : Note.Trim();

    partial void OnPlatformChanged(PlatformOption value) => Changed();

    partial void OnHandlingChanged(HandlingOption value) => Changed();

    partial void OnActiveChanged(bool value) => Changed();

    private void Changed()
    {
        if (!_applying)
        {
            HandlingError = null;
            _ = Enqueue();
        }
    }
}

/// <summary>
/// Absenderregeln des Spas (ADR 0062), Teil der Maske „Postfach &amp; Nummern“ (R05 Slice 97) nach <c>SenderRulesSection.tsx</c>: welche Absender Buchungsplattformen sind und was mit
/// ihren Mails geschieht. Die Tabelle ist eine eigene Speicherebene: Änderungen an einer Zeile gehen sofort an die API (PUT), unabhängig vom Formular des Postfachs.
/// </summary>
public sealed partial class SenderRulesViewModel : LocalizedViewModel, IFocusTarget
{
    private readonly IWorkstationApi _api;
    private readonly Func<ConfirmRequest, Task<ConfirmResult>> _ask;
    private Task _pending = Task.CompletedTask;

    public SenderRulesViewModel(IWorkstationApi api, Func<ConfirmRequest, Task<ConfirmResult>> ask, ITranslator? translator = null)
        : base(translator)
    {
        _api = api;
        _ask = ask;
        Platforms = PlatformOption.For(Translator);
        Handlings = HandlingOption.For(Translator);
        NewPlatform = Platforms[0];
        NewHandling = Handlings[0];
    }

    public IReadOnlyList<PlatformOption> Platforms { get; }

    public IReadOnlyList<HandlingOption> Handlings { get; }

    public ObservableCollection<SenderRuleRow> Rules { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty), nameof(HasRules))]
    public partial bool IsLoaded { get; private set; }

    public bool HasRules => Rules.Count > 0;

    public bool ShowEmpty => IsLoaded && Rules.Count == 0;

    [ObservableProperty]
    public partial string NewPattern { get; set; } = "";

    /// <summary>Name des Felds (<c>x:Name</c>) für <see cref="FocusTarget"/>.</summary>
    public const string PatternField = "RulePatternField";

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    /// <summary>Fehler am Feld (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? PatternError { get; private set; }

    partial void OnNewPatternChanged(string value)
    {
        PatternError = null;
        // Ob eine Verarbeitung geht, hängt auch am Muster.
        HandlingError = null;
        ClearAddError();
    }

    public const string HandlingField = "RuleHandlingField";

    [ObservableProperty]
    public partial string? HandlingError { get; private set; }

    partial void OnNewHandlingChanged(HandlingOption value)
    {
        HandlingError = null;
        ClearAddError();
    }

    partial void OnNewPlatformChanged(PlatformOption value) => ClearAddError();

    partial void OnNewNoteChanged(string value) => ClearAddError();

    // Die Leiste zeigt gerade, warum das Anlegen gescheitert ist.
    private bool _addFailed;

    /// <summary>Die Fehlerleiste des Formulars gilt der alten Eingabe und geht mit der nächsten Änderung.</summary>
    private void ClearAddError()
    {
        if (_addFailed)
        {
            Message = null;
            _addFailed = false;
        }
    }

    [ObservableProperty]
    public partial PlatformOption NewPlatform { get; set; }

    [ObservableProperty]
    public partial HandlingOption NewHandling { get; set; }

    [ObservableProperty]
    public partial string NewNote { get; set; } = "";

    /// <summary>Rückmeldung zu Anlegen, Ändern und Löschen oder der Fehler dabei.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial InfoBarSeverity MessageSeverity { get; private set; } = InfoBarSeverity.Success;

    public bool HasMessage => Message is not null;

    /// <summary>Wartet, bis alle gestarteten Speichervorgänge der Zeilen fertig sind.</summary>
    public Task IdleAsync() => _pending;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [RelayCommand]
    public async Task LoadAsync()
    {
        var result = await _api.GetAsync<List<SenderRuleDto>>("api/intake/sender-rules").ConfigureAwait(true);
        if (result.Value is not { } rules)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Sender.Rules.Error.NotLoaded);
            return;
        }

        LoadError = null;
        Rules.Clear();
        foreach (var rule in rules)
        {
            Rules.Add(NewRow(rule));
        }

        IsLoaded = true;
        Refresh();
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (NewPattern.Trim().Length == 0)
        {
            PatternError = T(TextKeys.Keys.Sender.Rules.Error.PatternMissing);
            FocusTarget = PatternField;
            return;
        }

        var input = new SenderRuleInput(NewPattern.Trim(), NewPlatform.Value, NewHandling.Value, true, Trimmed(NewNote));
        var result = await _api.PostAsync<SenderRuleDto>("api/intake/sender-rules", input).ConfigureAwait(true);
        if (result.Value is not { } created)
        {
            PatternError = result.FieldErrors?.GetValueOrDefault("pattern");
            HandlingError = result.FieldErrors?.GetValueOrDefault("handling");
            if (PatternError is not null || HandlingError is not null)
            {
                Message = null;
                FocusTarget = PatternError is not null ? PatternField : HandlingField;
                return;
            }

            Notify(result.Error ?? T(TextKeys.Keys.Sender.Rules.Error.NotCreated), InfoBarSeverity.Error);
            _addFailed = true;
            return;
        }

        var rows = Rules.Append(NewRow(created)).OrderBy(r => r.Platform.Value.ToString(), StringComparer.Ordinal).ThenBy(r => r.Pattern, StringComparer.Ordinal).ToList();
        Rules.Clear();
        foreach (var row in rows)
        {
            Rules.Add(row);
        }

        NewPattern = "";
        NewNote = "";
        Notify(T(TextKeys.Keys.Sender.Rules.Message.Created, new { pattern = created.Pattern }), InfoBarSeverity.Success);
        Refresh();
    }

    private SenderRuleRow NewRow(SenderRuleDto rule) => new(rule, Platforms, Handlings, (row, input) => Enqueue(() => SaveRowAsync(row, input)), DeleteAsync, Translator);

    /// <summary>Die PUT-Aufrufe der Zeilen laufen nacheinander; jeder schickt den Stand der Zeile zu seiner Zeit.</summary>
    private Task Enqueue(Func<Task> work)
    {
        async Task Run(Task previous)
        {
            await previous.ConfigureAwait(true);
            await work().ConfigureAwait(true);
        }

        _pending = Run(_pending);
        return _pending;
    }

    private async Task SaveRowAsync(SenderRuleRow row, SenderRuleInput input)
    {
        if (row.IsRemoved)
        {
            row.Failed();
            return;
        }

        var result = await _api.PutAsync<SenderRuleDto>($"api/intake/sender-rules/{row.Id}", input).ConfigureAwait(true);
        if (result.Value is { } saved)
        {
            row.Saved(saved);
            Message = null;
            return;
        }

        row.Failed();
        if (row.IsRemoved)
        {
            return;
        }

        if (result.FieldErrors?.GetValueOrDefault("handling") is { } rejected)
        {
            row.RejectHandling(rejected);
            Message = null;
            return;
        }

        Notify(result.Error ?? T(TextKeys.Keys.Sender.Rules.Error.NotSaved), InfoBarSeverity.Error);
    }

    private async Task DeleteAsync(SenderRuleRow row)
    {
        var answer = await _ask(new ConfirmRequest(T(TextKeys.Keys.Sender.Rules.Delete.Title),
            T(TextKeys.Keys.Sender.Rules.Delete.Message, new { pattern = row.Pattern }), T(TextKeys.Keys.Common.Action.Delete))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _api.DeleteAsync<object>($"api/intake/sender-rules/{row.Id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            Notify(result.Error ?? T(TextKeys.Keys.Sender.Rules.Error.NotDeleted), InfoBarSeverity.Error);
            return;
        }

        row.IsRemoved = true;
        Rules.Remove(row);
        Notify(T(TextKeys.Keys.Sender.Rules.Message.Deleted, new { pattern = row.Pattern }), InfoBarSeverity.Success);
        Refresh();
    }

    private void Notify(string text, InfoBarSeverity severity)
    {
        _addFailed = false;
        Message = text;
        MessageSeverity = severity;
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(HasRules));
        OnPropertyChanged(nameof(ShowEmpty));
    }

    private static string? Trimmed(string text) => text.Trim().Length == 0 ? null : text.Trim();

    [RelayCommand]
    private void CloseMessage() => Message = null;
}
