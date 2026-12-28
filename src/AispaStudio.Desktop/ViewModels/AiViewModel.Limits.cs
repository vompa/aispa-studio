using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Abschnitt „Kostenlimit“: Grenze je Tag, Stand von heute und Warnung ab 80 %. „Speichern“ gilt sofort.</summary>
public sealed partial class AiViewModel
{
    private const long WarnPercent = 80;
    private const string LimitsRoute = "api/system/ai/limits";

    private AiLimitStatus? _limits;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveLimitsCommand))]
    [NotifyPropertyChangedFor(nameof(SaveLimitsDisabledHint))]
    public partial string TokenLimitInput { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveLimitsCommand))]
    [NotifyPropertyChangedFor(nameof(SaveLimitsDisabledHint))]
    public partial string OnlineLimitInput { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLimitMessage))]
    public partial string? LimitMessage { get; private set; }

    public bool HasLimitMessage => LimitMessage is not null;

    [ObservableProperty]
    public partial InfoBarSeverity LimitMessageSeverity { get; private set; } = InfoBarSeverity.Info;

    public string? LimitTodayText => _limits is { } l
        ? T(TextKeys.Keys.Ai.Limit.Today, new
        {
            tokens = Count(l.TokensToday),
            tokenLimit = Count(l.DailyTokenLimit),
            questions = Count(l.OnlineQuestionsToday),
            questionLimit = Count(l.OnlineDailyQuestions),
        })
        : null;

    /// <summary>Ab 80 % eines Limits ein Hinweis, am Limit die Folge.</summary>
    public string? LimitWarning => _limits is not { } l ? null
        : Reached(l.TokensToday, l.DailyTokenLimit, 100) ? T(TextKeys.Keys.Ai.Limit.Reached)
        : Reached(l.OnlineQuestionsToday, l.OnlineDailyQuestions, 100) ? T(TextKeys.Keys.Ai.Limit.OnlineReached)
        : Reached(l.TokensToday, l.DailyTokenLimit, WarnPercent) || Reached(l.OnlineQuestionsToday, l.OnlineDailyQuestions, WarnPercent)
            ? T(TextKeys.Keys.Ai.Limit.Warning)
            : null;

    public bool HasLimitWarning => LimitWarning is not null;

    private static bool Reached(long used, long limit, long percent) => limit > 0 && used * 100 >= limit * percent;

    internal static string Count(long value) => value.ToString("#,##0", GermanNumbers.Format);

    /// <summary>Eine ganze Zahl ab 0, gelesen wie im Zahlenfeld: dieselben Tausenderzeichen, und „1.5“ ist keine 15.</summary>
    internal static bool TryNumber(string text, out long value)
    {
        var number = NumberInputParser.TryParse(text);
        value = (long)(number ?? 0);
        return number is not null;
    }

    private async Task LoadLimitsAsync()
    {
        var result = await _api.GetAsync<AiLimitStatus>(LimitsRoute).ConfigureAwait(true);
        if (result.Value is not { } limits)
        {
            ShowLimitMessage(result.Error ?? T(TextKeys.Keys.Ai.Limit.LoadError), InfoBarSeverity.Error);
            return;
        }

        ApplyLimits(limits);
    }

    /// <summary>Gültige Zahlen, die vom gespeicherten Stand abweichen; nach einem Fehler beim Speichern bleibt die Abweichung und damit „Speichern“.</summary>
    private bool CanSaveLimits() => _limits is { } saved && HasValidLimits(out var tokens, out var online)
        && (tokens != saved.DailyTokenLimit || online != saved.OnlineDailyQuestions);

    /// <summary>Warum „Limit speichern“ gesperrt ist: eine Eingabe ist keine ganze Zahl, oder es ist nichts geändert.</summary>
    public string SaveLimitsDisabledHint => HasValidLimits(out _, out _)
        ? T(TextKeys.Keys.Controls.SaveBar.SaveDisabled)
        : T(TextKeys.Keys.Ai.Limit.SaveInvalid);

    private bool HasValidLimits(out long tokens, out long online) =>
        TryNumber(TokenLimitInput, out tokens) & TryNumber(OnlineLimitInput, out online) && online <= int.MaxValue;

    [RelayCommand(CanExecute = nameof(CanSaveLimits))]
    private async Task SaveLimitsAsync()
    {
        _ = TryNumber(TokenLimitInput, out var tokens);
        _ = TryNumber(OnlineLimitInput, out var online);
        var result = await _api.PutAsync<AiLimitStatus>(LimitsRoute, new AiLimitInput(tokens, (int)online)).ConfigureAwait(true);
        if (result.Value is not { } limits)
        {
            ShowLimitMessage(result.Error ?? T(TextKeys.Keys.Ai.Limit.SaveError), InfoBarSeverity.Error);
            return;
        }

        ApplyLimits(limits);
        ShowLimitMessage(T(TextKeys.Keys.Ai.Limit.Saved), InfoBarSeverity.Success);
    }

    [RelayCommand]
    private void CloseLimitMessage() => LimitMessage = null;

    private void ShowLimitMessage(string message, InfoBarSeverity severity)
    {
        LimitMessage = message;
        LimitMessageSeverity = severity;
    }

    private void ApplyLimits(AiLimitStatus limits)
    {
        _limits = limits;
        TokenLimitInput = Count(limits.DailyTokenLimit);
        OnlineLimitInput = Count(limits.OnlineDailyQuestions);
        foreach (var name in new[] { nameof(LimitTodayText), nameof(LimitWarning), nameof(HasLimitWarning) })
        {
            OnPropertyChanged(name);
        }

        SaveLimitsCommand.NotifyCanExecuteChanged();
    }
}
