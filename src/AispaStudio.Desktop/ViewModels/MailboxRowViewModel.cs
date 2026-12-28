using System.Text.RegularExpressions;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Ein Schritt der letzten Prüfung in der Seitenleiste.</summary>
public sealed record MailboxStepRow(string Label, string State, string? Message, bool IsOk, bool IsFailed, bool IsOpen)
{
    public bool IsSkipped => !IsOk && !IsFailed && !IsOpen;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public string Name => string.Join(", ", new[] { Label, State, Message }.Where(part => !string.IsNullOrEmpty(part)));
}

/// <summary>Aktion an einem Postfach, deren Ergebnis unter ihrem Knopf steht.</summary>
public enum MailboxAction
{
    Switch,
    Check,
    TestMail,
}

/// <summary>Meldung zu einer Aktion.</summary>
public sealed record MailboxNotice(string Text, InfoBarSeverity Severity);

/// <summary>
/// Ein Postfach in der Übersicht (T-445, Paket 5g): Stand, Zähler und Prüfergebnis, wie sie die API nennt. Die Zeile ändert nie Eingaben des Formulars;
/// Schalter, „Postfach prüfen“, „Testmail senden“ und „Bearbeiten“ reicht sie an die Seite weiter.
/// </summary>
public sealed partial class MailboxRowViewModel : LocalizedViewModel
{
    private static readonly Regex SoftSendNotice = new("^(Gesendet,|Senden klappt,)", RegexOptions.CultureInvariant);

    private readonly TimeZoneInfo _zone;
    private readonly bool _standalone;
    private readonly Func<MailboxRowViewModel, bool, Task> _setEnabled;
    private bool _applying;
    private string _location = "";
    private string? _alert;
    private readonly Dictionary<MailboxAction, MailboxNotice> _notices = [];

    public MailboxRowViewModel(SpaMailboxDto box, TimeZoneInfo zone, Func<MailboxRowViewModel, bool, Task> setEnabled, Func<MailboxRowViewModel, Task> check,
        Func<MailboxRowViewModel, Task> testMail, Func<MailboxRowViewModel, Task> edit, Func<MailboxRowViewModel, Task> showReview, ITranslator? translator = null,
        bool standalone = false)
        : base(translator, AllTexts)
    {
        _zone = zone;
        _standalone = standalone;
        _setEnabled = setEnabled;
        Dto = box;
        CheckCommand = new AsyncRelayCommand(() => check(this), () => !IsChecking);
        TestMailCommand = new AsyncRelayCommand(() => testMail(this), () => !IsTesting);
        EditCommand = new AsyncRelayCommand(() => edit(this));
        ShowReviewCommand = new AsyncRelayCommand(() => showReview(this));
        CloseNoticeCommand = new RelayCommand(ClearNotices);
        _applying = true;
        IsOn = box.Enabled;
        _applying = false;
    }

    private static readonly string[] AllTexts =
    [
        nameof(StateText), nameof(KindLine), nameof(SuccessLine), nameof(SendLine), nameof(ReceivedLine), nameof(ReviewLine), nameof(Problem), nameof(CheckText), nameof(TestText),
        nameof(CheckedLine), nameof(Steps), nameof(TestLine), nameof(SenderText), nameof(SetupTitle), nameof(SetupCheckText), nameof(SenderPillHint), nameof(SwitchName), nameof(CheckName), nameof(EditName), nameof(Summary), nameof(ShowReviewName),
    ];

    public SpaMailboxDto Dto { get; private set; }

    public Guid Id => Dto.Id;

    public string Name => Dto.Name;

    public string Address => Dto.Address;

    public IAsyncRelayCommand CheckCommand { get; }

    public IAsyncRelayCommand TestMailCommand { get; }

    public IAsyncRelayCommand EditCommand { get; }

    public IAsyncRelayCommand ShowReviewCommand { get; }

    public IRelayCommand CloseNoticeCommand { get; }

    /// <summary>Diese Zeile ist die, deren Formular in der Seitenleiste steht.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    /// <summary>Schalter „Abrufen und senden“: eine Änderung der Person wirkt sofort.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckText))]
    public partial bool IsChecking { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TestText), nameof(TestLine))]
    public partial bool IsTesting { get; set; }

    public bool IsStateOk => Dto.State == MailboxState.Ok;

    public bool IsStateOff => Dto.State == MailboxState.Off;

    public bool IsStateFailed => Dto.State is MailboxState.ReceiveFailed or MailboxState.SendFailed;

    public bool IsStateQuiet => Dto.State == MailboxState.Quiet;

    public string StateText => T(Dto.State switch
    {
        MailboxState.Ok => TextKeys.Keys.Intake.State.Ok,
        MailboxState.ReceiveFailed => TextKeys.Keys.Intake.State.ReceiveFailed,
        MailboxState.SendFailed => TextKeys.Keys.Intake.State.SendFailed,
        MailboxState.Quiet => TextKeys.Keys.Intake.State.Quiet,
        _ => TextKeys.Keys.Intake.State.Off,
    });

    public string KindLine => $"{T(Dto.Kind == MailboxKind.Imap ? TextKeys.Keys.Intake.Kind.Imap : TextKeys.Keys.Intake.Kind.Graph)} · {_location}";

    public string SuccessLine => Dto.LastSuccessAt is { } at
        ? T(TextKeys.Keys.Intake.Overview.LastSuccess, new { time = Time(at) })
        : T(TextKeys.Keys.Intake.View.StatusLine2);

    public string SendLine => T(Dto.SendReplies ? TextKeys.Keys.Intake.Overview.SendsItself
        : _standalone ? TextKeys.Keys.Intake.Standalone.SendLine
        : TextKeys.Keys.Intake.Overview.SendsShared);

    public string ReceivedLine => T(TextKeys.Keys.Intake.Overview.Received, new { received = Dto.Today?.Received ?? 0, booked = Dto.Today?.Booked ?? 0 });

    public bool HasReview => Dto.Today is { ToReview: > 0 };

    public string ReviewLine => T(TextKeys.Keys.Intake.Overview.Review, new { total = Dto.Today?.ToReview ?? 0 });

    /// <summary>Der volle Satz bei Fehler oder Stille; sonst nichts.</summary>
    public string? Problem => Dto.State switch
    {
        MailboxState.ReceiveFailed => _alert ?? (Dto.LastError is { Length: > 0 } error ? T(TextKeys.Keys.Intake.View.StatusLine, new { error = error.TrimEnd('.') }) : null),
        MailboxState.SendFailed => _alert ?? SendProblem(),
        MailboxState.Quiet => _alert ?? T(TextKeys.Keys.Intake.State.Quiet),
        _ => null,
    };

    public bool HasProblem => Problem is not null;

    public InfoBarSeverity ProblemSeverity => IsStateFailed ? InfoBarSeverity.Error : InfoBarSeverity.Warning;

    public string? Warning => Dto.Warning;

    public bool HasWarning => !string.IsNullOrEmpty(Dto.Warning);

    public bool IsSenderUnverified => !Dto.SenderCheckReady;

    public bool IsSenderVerified => !IsSenderUnverified;

    /// <summary>
    /// Karte „Noch zwei Schritte“: bis eine Testmail angekommen ist. Eine gelernte Serverkennung zählt mit, damit ein eingerichtetes Postfach
    /// beim erneuten Senden einer Testmail nicht wieder als neu gilt.
    /// </summary>
    public bool ShowSetup => Dto.LastTestMail?.ReceivedAt is null && Dto.AuthServerId is null;

    /// <summary>Server, Anmeldung, Ordner und Versand stimmen; die Absenderprüfung gehört zum Schritt Testmail.</summary>
    public bool IsCheckDone => Dto.LastCheck is { } last && last.Steps.All(s => s is { Step: MailboxCheckStep.SenderCheck } or { Result: not MailboxStepResult.Failed });

    public string SetupTitle => T(IsCheckDone ? TextKeys.Keys.Intake.Setup.TitleOne : TextKeys.Keys.Intake.Setup.TitleTwo);

    public string SetupCheckText => T(IsCheckDone ? TextKeys.Keys.Intake.Setup.CheckDone : TextKeys.Keys.Intake.Setup.Check);

    /// <summary>Bei einem Fehler trägt die Fehlerleiste den Knopf „Postfach prüfen“.</summary>
    public bool ShowSetupCheckButton => !IsCheckDone && !HasProblem;

    /// <summary>„Postfach prüfen“ im Stand: nicht, solange die Karte oder die Fehlerleiste den Knopf trägt.</summary>
    public bool ShowStatusCheckButton => !HasProblem && !(ShowSetup && ShowSetupCheckButton);

    /// <summary>„Testmail senden“ steht nur an einer Stelle: in der Karte, sonst im Stand bzw. unter „Erkennung“.</summary>
    public bool ShowStatusTestMail => !ShowSetup && IsSenderVerified;

    public bool ShowSenderTestMail => !ShowSetup && IsSenderUnverified;

    public string SenderPillHint => T(Dto.LastTestMail?.ReceivedAt is null ? TextKeys.Keys.Intake.Sender.PillHint : TextKeys.Keys.Intake.Sender.PillHintUnconfirmed);

    /// <summary>Solange der Abruf gestört oder aus ist, sagt die Marke zum Absender nichts Nützliches.</summary>
    public bool ShowSenderPill => IsSenderUnverified && Dto.State is not (MailboxState.ReceiveFailed or MailboxState.Off);

    /// <summary>Meldung zu Schalter oder Prüfung, unter den Knöpfen der Zeile.</summary>
    public MailboxNotice? RowNotice => _notices.GetValueOrDefault(MailboxAction.Switch) ?? CheckNotice;

    public MailboxNotice? CheckNotice => _notices.GetValueOrDefault(MailboxAction.Check);

    /// <summary>Meldung unter „Testmail senden“: die der Aktion, sonst der Fehler der letzten Testmail.</summary>
    public MailboxNotice? TestProblem => _notices.GetValueOrDefault(MailboxAction.TestMail)
        ?? (Dto.LastTestMail?.Error is { Length: > 0 } error ? new(error, InfoBarSeverity.Error) : null);

    public bool HasRowNotice => RowNotice is not null;

    public string? RowNoticeText => RowNotice?.Text;

    public InfoBarSeverity RowNoticeSeverity => RowNotice?.Severity ?? InfoBarSeverity.Info;

    public bool HasCheckNotice => CheckNotice is not null;

    public string? CheckNoticeText => CheckNotice?.Text;

    public InfoBarSeverity CheckNoticeSeverity => CheckNotice?.Severity ?? InfoBarSeverity.Info;

    public string? TestProblemText => TestProblem?.Text;

    public InfoBarSeverity TestProblemSeverity => TestProblem?.Severity ?? InfoBarSeverity.Info;

    public string SenderText => IsSenderUnverified
        ? T(TextKeys.Keys.Intake.Sender.Unverified)
        // Hat nur der Betreiber den Server hinterlegt, gibt es keinen Namen zu nennen.
        : Dto.AuthServerId is { } server ? T(TextKeys.Keys.Intake.Sender.Verified, new { server })
        : T(TextKeys.Keys.Intake.Sender.VerifiedByOperator);

    public string CheckText => IsChecking ? T(TextKeys.Keys.Intake.View.CheckText) : T(TextKeys.Keys.Intake.View.CheckText2);

    public string TestText => T(IsTesting ? TextKeys.Keys.Intake.Test.Running : TextKeys.Keys.Intake.Test.Send);

    public bool HasCheck => Dto.LastCheck is not null;

    public string? CheckedLine => Dto.LastCheck is { } last ? T(TextKeys.Keys.Intake.Check.CheckedAt, new { time = Time(last.CheckedAt) }) : null;

    public IReadOnlyList<MailboxStepRow> Steps => [.. (Dto.LastCheck?.Steps ?? []).OrderBy(s => s.Step).Select(Step)];

    public string? TestLine => Dto.LastTestMail switch
    {
        { Error: { Length: > 0 } error } => error,
        { SentAt: { } sent, ReceivedAt: { } received } => T(TextKeys.Keys.Intake.Test.Arrived, new { sent = Time(sent), received = Time(received) }),
        { SentAt: { } sent } => T(TextKeys.Keys.Intake.Test.Pending, new { sent = Time(sent) }),
        { } => T(TextKeys.Keys.Intake.Test.Running),
        _ => null,
    };

    public bool HasTestLine => TestLine is not null;

    public bool HasTestError => TestProblem is not null;

    public bool ShowTestText => HasTestLine && string.IsNullOrEmpty(Dto.LastTestMail?.Error);

    public string SwitchName => T(TextKeys.Keys.Intake.Overview.SwitchName, new { name = Name });

    public string CheckName => $"{CheckText}: {Name}";

    public string EditName => T(TextKeys.Keys.Intake.Overview.EditName, new { name = Name });

    public string ShowReviewName => T(TextKeys.Keys.Intake.Overview.ShowName, new { name = Name });

    /// <summary>Name der Zeile für den Screenreader.</summary>
    public string Summary => string.Join(", ", new[] { Name, Address, StateText, SuccessLine, ShowSenderPill ? T(TextKeys.Keys.Intake.Sender.Pill) : null }.Where(p => p is not null));

    /// <summary>Neuer Stand der API; das Formular bleibt, wie es ist.</summary>
    public void Update(SpaMailboxDto box, string location, string? alert)
    {
        Dto = box;
        _location = location;
        _alert = alert;
        SetSwitch(box.Enabled);
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Setzt oder entfernt (ohne Text) die Meldung einer Aktion.</summary>
    public void Notify(MailboxAction action, string? text, InfoBarSeverity severity = InfoBarSeverity.Error)
    {
        if (text is null)
        {
            _notices.Remove(action);
        }
        else
        {
            _notices[action] = new(text, severity);
        }

        OnPropertyChanged(string.Empty);
    }

    /// <summary>Beim Neuladen der Liste sind die Meldungen zu früheren Aktionen überholt.</summary>
    public void ClearNotices()
    {
        _notices.Clear();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Stellt den Schalter ohne Aufruf der API.</summary>
    public void SetSwitch(bool on)
    {
        _applying = true;
        IsOn = on;
        _applying = false;
    }

    partial void OnIsOnChanged(bool value)
    {
        if (!_applying)
        {
            _ = _setEnabled(this, value);
        }
    }

    partial void OnIsCheckingChanged(bool value) => CheckCommand?.NotifyCanExecuteChanged();

    partial void OnIsTestingChanged(bool value) => TestMailCommand?.NotifyCanExecuteChanged();

    private bool IsSoftSendNotice => Dto.LastSendError is { } error && SoftSendNotice.IsMatch(error);

    private string? SendProblem() => Dto.LastSendError is { Length: > 0 } error
        ? IsSoftSendNotice ? error : T(TextKeys.Keys.Intake.View.SendNotice, new { error = error.TrimEnd('.') })
        : null;

    private MailboxStepRow Step(MailboxStepDto step)
    {
        var label = T(step.Step switch
        {
            MailboxCheckStep.Server => TextKeys.Keys.Intake.Check.Server,
            MailboxCheckStep.SignIn => TextKeys.Keys.Intake.Check.SignIn,
            MailboxCheckStep.Folder => TextKeys.Keys.Intake.Check.Folder,
            MailboxCheckStep.Send => TextKeys.Keys.Intake.Check.Send,
            _ => TextKeys.Keys.Intake.Check.SenderCheck,
        });
        var (_, result, message) = step;
        var state = T(result switch
        {
            MailboxStepResult.Ok => TextKeys.Keys.Intake.Check.Ok,
            MailboxStepResult.Failed => TextKeys.Keys.Intake.Check.Failed,
            MailboxStepResult.Open => TextKeys.Keys.Intake.Check.Open,
            _ => TextKeys.Keys.Intake.Check.Skipped,
        });
        return new(label, state, message, result == MailboxStepResult.Ok, result == MailboxStepResult.Failed, result == MailboxStepResult.Open);
    }

    private string Time(DateTimeOffset at) => $"{DisplayFormats.Current.Date(DayLayout.Local(at, _zone))}, {DisplayFormats.Time(DayLayout.Local(at, _zone))}";
}
