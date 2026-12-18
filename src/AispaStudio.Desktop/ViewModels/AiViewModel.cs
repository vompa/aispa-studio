using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// KI des Servers (R05 Slice 97, ADR 0057), native Maske nach <c>AiTab.tsx</c>: Stand von Claude und vom lokalen Modell, Fortschritt des Downloads und „Modell herunterladen“.
/// Den Claude-Schlüssel trägt die Inhaberin hier ein, prüft und entfernt ihn (T-111, ADR 0103); „Speichern“ speichert sofort, deshalb gibt es keine Leiste „Speichern / Verwerfen“.
/// Ist er in der Konfiguration des Servers gesetzt, gilt er, und das Feld ist gesperrt. Der Schlüssel kommt nie zurück, nur seine Maske. Solange das Modell lädt,
/// fragt die Maske alle zwei Sekunden nach (ihr Abstand ist ein Parameter, damit Tests ihn kurz halten); <see cref="Dispose"/> beendet die Nachfrage.
/// </summary>
public sealed partial class AiViewModel : LocalizedViewModel, INativeArea, IDisposable
{
    private readonly IWorkstationApi _api;
    private readonly TimeSpan _pollInterval;
    private readonly CancellationTokenSource _stop = new();
    private AiStatus? _status;
    private ClaudeKeyStatus? _key;
    private bool _polling;

    public AiViewModel(IWorkstationApi api, TimeSpan? pollInterval = null, ITranslator? translator = null)
        : base(translator, nameof(Title), nameof(ClaudeText), nameof(ClaudeModelsText), nameof(KeyDisabledHint), nameof(SaveKeyDisabledHint), nameof(KeyStatusText), nameof(LocalText), nameof(ModelText), nameof(LimitTodayText), nameof(LimitWarning), nameof(SaveLimitsDisabledHint))
    {
        _api = api;
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(2);
    }

    public string Title => T(TextKeys.Keys.Admin.Area.Ai);

    [ObservableProperty]
    public partial bool IsLoaded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    public string ClaudeText => _status is { Claude: true } ? T(TextKeys.Keys.Ai.View.ClaudeOn) : T(TextKeys.Keys.Ai.View.ClaudeText);

    /// <summary>Beide Claude-Modelle nur zur Ansicht (T-112b); ändern lassen sie sich in der Konfiguration des Servers.</summary>
    public string? ClaudeModelsText => _status is { ClaudeModel: { Length: > 0 } model, ClaudeModelExtract: { Length: > 0 } extract }
        ? T(TextKeys.Keys.Ai.View.ClaudeModelsText, new { model, extract })
        : null;

    public bool HasClaudeModelsText => ClaudeModelsText is not null;

    /// <summary>Anbieter des Schlüssels, in der Reihenfolge von <see cref="AiProvider"/> wie die Einträge der Auswahl.</summary>
    [ObservableProperty]
    public partial int ProviderIndex { get; set; }

    /// <summary>Neuer Schlüssel; nach dem Speichern wieder leer.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveKeyCommand))]
    public partial string ApiKeyInput { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditKey), nameof(CanRemoveKey))]
    [NotifyCanExecuteChangedFor(nameof(SaveKeyCommand), nameof(CheckKeyCommand), nameof(RemoveKeyCommand))]
    public partial bool IsKeyBusy { get; private set; }

    /// <summary>Der Schlüssel steht in der Konfiguration des Servers (<c>Ai:Claude:ApiKey</c>) und hat Vorrang.</summary>
    public bool KeyFromConfig => _key?.Source == ClaudeKeySource.Config;

    public bool CanEditKey => _key is not null && !KeyFromConfig && !IsKeyBusy;

    public string? KeyDisabledHint => KeyFromConfig
        ? T(TextKeys.Keys.Ai.View.KeyDisabledHint)
        : null;

    /// <summary>Warum „Speichern“ beim Schlüssel gesperrt ist: Schlüssel in der Konfiguration oder noch nichts eingetragen.</summary>
    public string SaveKeyDisabledHint => KeyDisabledHint ?? T(TextKeys.Keys.Ai.View.SaveKeyButton.UiDisabledHintText);

    public string KeyStatusText => _key switch
    {
        { Source: ClaudeKeySource.Config } key => T(TextKeys.Keys.Ai.View.KeyStatusText, new { mask = key.Mask }),
        { Source: ClaudeKeySource.App } key => T(TextKeys.Keys.Ai.View.KeyEntered, new { mask = key.Mask }),
        _ => T(TextKeys.Keys.Ai.View.KeyStatusText2),
    };

    public bool CanRemoveKey => _key?.Source == ClaudeKeySource.App && !IsKeyBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasKeyMessage))]
    public partial string? KeyMessage { get; private set; }

    public bool HasKeyMessage => KeyMessage is not null;

    [ObservableProperty]
    public partial InfoBarSeverity KeyMessageSeverity { get; private set; } = InfoBarSeverity.Info;

    public string LocalText => _status?.Local switch
    {
        LocalAiState.Unreachable => T(TextKeys.Keys.Ai.View.LocalText),
        LocalAiState.Missing => T(TextKeys.Keys.Ai.View.LocalText2),
        LocalAiState.Downloading => T(TextKeys.Keys.Ai.View.LocalText3),
        LocalAiState.Ready => T(TextKeys.Keys.Ai.View.LocalText4),
        _ => T(TextKeys.Keys.Ai.View.LocalText5),
    };

    /// <summary>„Modell: gemma3:4b · 40 %“, wenn ein Modell eingerichtet ist; die Prozent nur während des Downloads.</summary>
    public string? ModelText => _status is { LocalModel: { Length: > 0 } model }
        ? IsDownloading && _status.DownloadPercent is { } percent
            ? T(TextKeys.Keys.Ai.Usage.ModelDownloading, new { model, percent })
            : T(TextKeys.Keys.Ai.Usage.Model, new { model })
        : null;

    public bool HasModelText => ModelText is not null;

    public bool IsDownloading => _status?.Local == LocalAiState.Downloading;

    public double DownloadPercent => _status?.DownloadPercent ?? 0;

    public string? LocalError => string.IsNullOrEmpty(_status?.LocalError) ? null : _status.LocalError;

    public bool HasLocalError => LocalError is not null;

    public bool CanDownload => _status?.Local == LocalAiState.Missing;

    /// <summary>Verbrauch von Claude der letzten 30 Tage je Aufgabe und Modell (T-112a); leer, solange nichts gemessen ist.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsage), nameof(ShowNoUsage))]
    public partial IReadOnlyList<AiUsageLine> UsageLines { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsageError), nameof(ShowNoUsage))]
    public partial string? UsageError { get; private set; }

    public bool HasUsage => UsageLines.Count > 0;

    public bool HasUsageError => UsageError is not null;

    public bool ShowNoUsage => !HasUsage && !HasUsageError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    public bool HasMessage => Message is not null;

    [ObservableProperty]
    public partial InfoBarSeverity MessageSeverity { get; private set; } = InfoBarSeverity.Info;

    /// <summary>„Speichern“ speichert den Schlüssel sofort; ein getippter, nicht gespeicherter Schlüssel löst beim Verlassen keine Rückfrage aus.</summary>
    public bool HasUnsavedChanges => false;

    public Task<bool> SaveChangesAsync() => Task.FromResult(true);

    public void Discard()
    {
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        var result = await _api.GetAsync<AiStatus>("api/system/ai").ConfigureAwait(true);
        if (result.Value is not { } status)
        {
            LoadError = result.Error ?? T(TextKeys.Keys.Ai.View.LoadError);
            return;
        }

        LoadError = null;
        Apply(status);
        IsLoaded = true;
        // Ohne Stand des Schlüssels bleibt das Feld gesperrt; der Stand der KI ist trotzdem zu sehen.
        var key = await _api.GetAsync<ClaudeKeyStatus>("api/system/ai/claude-key").ConfigureAwait(true);
        if (key.Value is { } keyStatus)
        {
            ApplyKey(keyStatus);
        }
        else
        {
            ShowKeyMessage(key.Error ?? T(TextKeys.Keys.Ai.View.ShowKeyMessage), InfoBarSeverity.Error);
        }

        await LoadLimitsAsync().ConfigureAwait(true);
        await LoadUsageAsync().ConfigureAwait(true);

        if (IsDownloading && !_polling)
        {
            _ = PollWhileDownloadingAsync();
        }
    }

    /// <summary>Lädt beim ersten Öffnen; stand der letzte Stand auf „wird heruntergeladen“ und die Nachfrage läuft nicht mehr (sie ist ausgefallen), lädt es neu.</summary>
    public Task EnsureLoadedAsync() => IsLoaded && !(IsDownloading && !_polling) ? Task.CompletedTask : LoadAsync();

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task DownloadAsync()
    {
        var result = await _api.PostAsync<object>("api/system/ai/local/download", null).ConfigureAwait(true);
        if (result.Ok)
        {
            Message = T(TextKeys.Keys.Ai.View.Message);
            MessageSeverity = InfoBarSeverity.Success;
        }
        else
        {
            Message = result.Error ?? T(TextKeys.Keys.Ai.View.Message2);
            MessageSeverity = InfoBarSeverity.Error;
        }

        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void CloseMessage() => Message = null;

    [RelayCommand]
    private void CloseKeyMessage() => KeyMessage = null;

    // Wer nach einer Ablehnung den Schlüssel ändert oder löscht, braucht die rote Meldung nicht mehr; die Erfolgsmeldung bleibt stehen, wenn das Programm das Feld nach dem Speichern leert.
    partial void OnApiKeyInputChanged(string value)
    {
        if (KeyMessageSeverity == InfoBarSeverity.Error)
        {
            KeyMessage = null;
        }
    }

    private bool CanSaveKey() => CanEditKey && ApiKeyInput.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(CanSaveKey))]
    private async Task SaveKeyAsync()
    {
        IsKeyBusy = true;
        var result = await _api.PutAsync<ClaudeKeyStatus>("api/system/ai/claude-key", new ClaudeKeyInput(ApiKeyInput.Trim(), (AiProvider)ProviderIndex)).ConfigureAwait(true);
        IsKeyBusy = false;
        if (result.Value is not { } key)
        {
            ShowKeyMessage(result.Error ?? T(TextKeys.Keys.Ai.View.ShowKeyMessage2), InfoBarSeverity.Error);
            return;
        }

        ApiKeyInput = "";
        ApplyKey(key);
        ShowKeyMessage(T(TextKeys.Keys.Ai.View.ShowKeyMessage3), InfoBarSeverity.Success);
        await RefreshClaudeAsync().ConfigureAwait(true);
    }

    private bool CanCheckKey() => _key is { IsSet: true } && !IsKeyBusy;

    [RelayCommand(CanExecute = nameof(CanCheckKey))]
    private async Task CheckKeyAsync()
    {
        IsKeyBusy = true;
        var result = await _api.PostAsync<ClaudeKeyCheck>("api/system/ai/claude-key/check", null).ConfigureAwait(true);
        IsKeyBusy = false;
        if (result.Value is not { } check)
        {
            ShowKeyMessage(result.Error ?? T(TextKeys.Keys.Ai.View.ShowKeyMessage4), InfoBarSeverity.Error);
            return;
        }

        ShowKeyMessage(check.Message, check.Outcome switch
        {
            ClaudeKeyCheckOutcome.Valid => InfoBarSeverity.Success,
            ClaudeKeyCheckOutcome.Invalid => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Warning,
        });
    }

    [RelayCommand(CanExecute = nameof(CanRemoveKey))]
    private async Task RemoveKeyAsync()
    {
        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Ai.View.Text),
            T(TextKeys.Keys.Ai.View.Text2),
            T(TextKeys.Keys.Common.Action.Remove))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        IsKeyBusy = true;
        var result = await _api.DeleteAsync<ClaudeKeyStatus>("api/system/ai/claude-key").ConfigureAwait(true);
        IsKeyBusy = false;
        if (result.Value is not { } key)
        {
            ShowKeyMessage(result.Error ?? T(TextKeys.Keys.Ai.View.ShowKeyMessage5), InfoBarSeverity.Error);
            return;
        }

        ApplyKey(key);
        ShowKeyMessage(T(TextKeys.Keys.Ai.View.ShowKeyMessage6), InfoBarSeverity.Success);
        await RefreshClaudeAsync().ConfigureAwait(true);
    }

    /// <summary>Ohne Verbrauch bleibt der Rest der Maske nutzbar; ein Fehler steht nur im Abschnitt.</summary>
    private async Task LoadUsageAsync()
    {
        var usage = await _api.GetAsync<AiUsageReport>("api/system/ai/usage?days=30").ConfigureAwait(true);
        UsageError = usage.Value is null ? usage.Error ?? T(TextKeys.Keys.Ai.View.UsageError) : null;
        UsageLines = usage.Value is { } report ? [.. report.Rows.Select(row => AiUsageLine.From(row, Translator))] : [];
    }

    private void ShowKeyMessage(string message, InfoBarSeverity severity)
    {
        KeyMessage = message;
        KeyMessageSeverity = severity;
    }

    /// <summary>Nach Speichern oder Entfernen den Stand „Eingeschaltet / Aus“ neu holen; schlägt das fehl, bleibt der alte stehen.</summary>
    private async Task RefreshClaudeAsync()
    {
        if ((await _api.GetAsync<AiStatus>("api/system/ai").ConfigureAwait(true)).Value is { } status)
        {
            Apply(status);
        }
    }

    private void ApplyKey(ClaudeKeyStatus key)
    {
        _key = key;
        ProviderIndex = (int)key.Provider;
        foreach (var name in new[] { nameof(KeyFromConfig), nameof(CanEditKey), nameof(KeyDisabledHint), nameof(SaveKeyDisabledHint), nameof(KeyStatusText), nameof(CanRemoveKey) })
        {
            OnPropertyChanged(name);
        }

        SaveKeyCommand.NotifyCanExecuteChanged();
        CheckKeyCommand.NotifyCanExecuteChanged();
        RemoveKeyCommand.NotifyCanExecuteChanged();
    }

    public void Open(Guid? id, string? section, string? field)
    {
    }

    /// <summary>Fragt den Stand nach, bis das Modell nicht mehr lädt (oder die Maske beendet wird); schlägt eine Abfrage fehl, bleibt der letzte Stand stehen.</summary>
    private async Task PollWhileDownloadingAsync()
    {
        _polling = true;
        var stop = _stop.Token;
        try
        {
            while (IsDownloading)
            {
                await Task.Delay(_pollInterval, stop).ConfigureAwait(true);
                var result = await _api.GetAsync<AiStatus>("api/system/ai", stop).ConfigureAwait(true);
                if (result.Value is not { } status)
                {
                    return;
                }

                Apply(status);
            }
        }
        catch (OperationCanceledException)
        {
            // Die Maske wurde beendet.
        }
        finally
        {
            _polling = false;
        }
    }

    private void Apply(AiStatus status)
    {
        _status = status;
        foreach (var name in new[]
            {
                nameof(ClaudeText), nameof(ClaudeModelsText), nameof(HasClaudeModelsText), nameof(LocalText), nameof(ModelText), nameof(HasModelText), nameof(IsDownloading), nameof(DownloadPercent), nameof(LocalError),
                nameof(HasLocalError), nameof(CanDownload),
            })
        {
            OnPropertyChanged(name);
        }

        DownloadCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>Eine Zeile der Tabelle „Verbrauch“: Aufgabe in Worten, Zahlen mit Tausenderpunkt.</summary>
public sealed record AiUsageLine(string Task, string Model, string Calls, string InputTokens, string OutputTokens, string CacheReadTokens)
{
    public string SpokenName { get; init; } = Describe(Task, Model, Calls, InputTokens, OutputTokens, CacheReadTokens, Translations.German);

    public static AiUsageLine From(AiUsageRow row, ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        var (task, calls, input, output, cache) = (TaskName(row.Task, texts), Number(row.Calls), Number(row.InputTokens), Number(row.OutputTokens), Number(row.CacheReadTokens));
        return new(task, row.Model, calls, input, output, cache) { SpokenName = Describe(task, row.Model, calls, input, output, cache, texts) };
    }

    private static string Describe(string task, string model, string calls, string input, string output, string cache, ITranslator texts) =>
        texts.Translate(TextKeys.Keys.Ai.Usage.Line, new { task, model, calls, input, output, cache });

    private static string Number(long value) => value.ToString("#,##0", GermanNumbers.Format);

    private static string TaskName(AiUsageTask task, ITranslator texts) => task switch
    {
        AiUsageTask.OnlineQuestion => texts.Translate(TextKeys.Keys.Ai.Task.OnlineQuestion),
        AiUsageTask.BookingRequest => texts.Translate(TextKeys.Keys.Ai.Task.BookingRequest),
        AiUsageTask.ReplyDraft => texts.Translate(TextKeys.Keys.Ai.Task.ReplyDraft),
        AiUsageTask.ReplyRevision => texts.Translate(TextKeys.Keys.Ai.Task.ReplyRevision),
        AiUsageTask.Translation => texts.Translate(TextKeys.Keys.Ai.Task.Translation),
        AiUsageTask.GuestQuestion => texts.Translate(TextKeys.Keys.Ai.Task.GuestQuestion),
        AiUsageTask.Treatwell => texts.Translate(TextKeys.Keys.Ai.Task.Treatwell),
        AiUsageTask.DeliveryNote => texts.Translate(TextKeys.Keys.Ai.Task.DeliveryNote),
        AiUsageTask.Anamnesis => texts.Translate(TextKeys.Keys.Ai.Task.Anamnesis),
        AiUsageTask.AssistantIntent => texts.Translate(TextKeys.Keys.Ai.Task.AssistantIntent),
        AiUsageTask.AssistantAnswer => texts.Translate(TextKeys.Keys.Ai.Task.AssistantAnswer),
        AiUsageTask.BriefingSummary => texts.Translate(TextKeys.Keys.Ai.Task.BriefingSummary),
        AiUsageTask.ManagementSummary => texts.Translate(TextKeys.Keys.Ai.Task.ManagementSummary),
        AiUsageTask.ManagementAnalysis => texts.Translate(TextKeys.Keys.Ai.Task.ManagementAnalysis),
        AiUsageTask.RebookText => texts.Translate(TextKeys.Keys.Ai.Task.RebookText),
        _ => task.ToString(),
    };
}
