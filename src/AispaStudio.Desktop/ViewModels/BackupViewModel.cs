using System.Security.Cryptography;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Tägliche Sicherung im Einzelplatz (ADR 0041, Schritt 5): Die lokale Datenbank ist die einzige Kopie, solange keine zentrale
/// dazukommt. Die App sichert einmal am Tag in einen Ordner auf einem zweiten Laufwerk oder im Netz und erinnert, wenn die letzte
/// Sicherung älter als sieben Tage ist. Den Ordner wählt, wer den Standort verwalten darf; dabei entsteht der Wiederherstellungsschlüssel.
/// Mit <paramref name="scheduler"/> sichert Windows auch abends, wenn die App geschlossen ist (<see cref="ScheduledBackup"/>).
/// </summary>
public partial class BackupViewModel(ILocalServer local, ISettingsStore settings, TimeProvider time, IBackupScheduler? scheduler = null,
    ITranslator? translator = null)
    : LocalizedViewModel(translator, nameof(FolderText), nameof(LastBackupText), nameof(ReminderText), nameof(BackupNowHint))
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    public static readonly TimeSpan RemindAfter = TimeSpan.FromDays(7);
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(30);

    private DateTimeOffset? _lastAttempt;
    private bool _scheduleTried;
    private bool _backupFailed;
    private bool _keyUnconfirmed = settings.Load().RecoveryKeyUnconfirmed;

    /// <summary>Ordner wählen und Wiederherstellungsschlüssel erzeugen (Recht „Standort verwalten“).</summary>
    public bool CanConfigure { get; init; }

    /// <summary>Beispiel-Spa (ADR 0100): Die Daten liegen in einer eigenen Datenbank, die diese Seite nicht sichert.</summary>
    public bool IsDemo { get; init; }

    /// <summary>Ordner und Wiederherstellungsschlüssel einrichten: im Beispiel-Spa gibt es nichts zu sichern.</summary>
    public bool ShowFolderSettings => CanConfigure && !IsDemo;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveFolderCommand))]
    public partial string FolderInput { get; set; } = settings.Load().BackupFolder ?? "";

    /// <summary>Name des Ordnerfelds (<c>x:Name</c>) für <see cref="FocusRequested"/>.</summary>
    public const string FolderField = "FolderBox";

    /// <summary>Die Ansicht setzt den Fokus in das Feld dieses Namens.</summary>
    public event Action<string>? FocusRequested;

    /// <summary>Fehler am Ordnerfeld (masken.md, R8); verschwindet mit der nächsten Eingabe.</summary>
    [ObservableProperty]
    public partial string? FolderError { get; private set; }

    partial void OnFolderInputChanged(string value) => FolderError = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LastBackupText), nameof(ReminderText), nameof(HasReminder), nameof(FolderText))]
    public partial DateTimeOffset? LastBackupAt { get; private set; } = settings.Load().LastBackupAt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderText), nameof(ReminderText), nameof(HasReminder))]
    [NotifyCanExecuteChangedFor(nameof(BackupNowCommand), nameof(SaveFolderCommand))]
    public partial string? Folder { get; private set; } = settings.Load().BackupFolder;

    /// <summary>Gerade erzeugter Wiederherstellungsschlüssel; nur bis „Verstanden“ sichtbar, danach nirgends mehr gespeichert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewCode), nameof(ShowKeyUnconfirmed), nameof(ReminderText), nameof(HasReminder))]
    public partial string? NewCode { get; private set; }

    public bool HasNewCode => NewCode is not null;

    /// <summary>Ein früher erzeugter Schlüssel wurde nie als notiert bestätigt, und der Code ist nicht mehr zu sehen (z. B. nach einem Neustart).</summary>
    public bool ShowKeyUnconfirmed => ShowFolderSettings && _keyUnconfirmed && NewCode is null;

    [ObservableProperty]
    public partial string? ErrorText { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Ob Windows auch ohne laufende App sichert; leer, solange es keine Aufgabe gibt (oder kein Windows).</summary>
    [ObservableProperty]
    public partial string? ScheduleText { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackupNowCommand), nameof(SaveFolderCommand))]
    public partial bool IsBusy { get; private set; }

    public string FolderText => Folder is { } folder ? T(TextKeys.Keys.Backup.Folder.Current, new { folder }) : T(TextKeys.Keys.Backup.Folder.None);

    public string LastBackupText => LastBackupAt is { } at ? T(TextKeys.Keys.Backup.Last.At, new { time = Local(at) }) : T(TextKeys.Keys.Backup.Last.None);

    /// <summary>Hinweis über allen Seiten, solange die letzte Sicherung fehlt oder älter als sieben Tage ist.</summary>
    public string? ReminderText => IsDemo ? null
        : Folder is null ? T(TextKeys.Keys.Backup.Reminder.NoFolder)
        : LastBackupAt is not { } at ? T(TextKeys.Keys.Backup.Reminder.Never)
        : time.GetUtcNow() - at > RemindAfter ? T(TextKeys.Keys.Backup.Reminder.Old, new { time = Local(at) })
        : _backupFailed ? T(TextKeys.Keys.Backup.Reminder.Failed)
        : ShowKeyUnconfirmed ? T(TextKeys.Keys.Backup.Reminder.KeyUnconfirmed)
        : null;

    public bool HasReminder => ReminderText is not null;

    /// <summary>Warum „Jetzt sichern“ gesperrt ist.</summary>
    public string BackupNowHint => IsDemo ? T(TextKeys.Keys.Backup.Demo) : T(TextKeys.Keys.Backup.NowHint);

    /// <summary>Solange kein Ordner gespeichert ist, immer (ein leeres Feld meldet die Prüfung am Feld); danach erst, wenn ein anderer Ordner eingetragen ist.</summary>
    private bool CanSaveFolder => ShowFolderSettings && !IsBusy && (Folder is null || FolderInput.Trim() != Folder);

    /// <summary>Ordner merken, beim ersten Mal den Wiederherstellungsschlüssel erzeugen und gleich sichern.</summary>
    [RelayCommand(CanExecute = nameof(CanSaveFolder))]
    private async Task SaveFolderAsync()
    {
        var folder = FolderInput.Trim();
        if (folder.Length == 0)
        {
            FolderError = T(TextKeys.Keys.Backup.Folder.Missing);
            FocusRequested?.Invoke(FolderField);
            return;
        }

        if (!Path.IsPathFullyQualified(folder))
        {
            ErrorText = T(TextKeys.Keys.Backup.Folder.NotFullPath);
            return;
        }

        settings.Save(settings.Load() with { BackupFolder = folder });
        Folder = folder;
        if (!local.HasRecoveryKey && !TryCreateKey())
        {
            return;
        }

        await ScheduleAsync().ConfigureAwait(true);
        await BackupNowAsync().ConfigureAwait(true);
    }

    /// <summary>Windows-Aufgabe anlegen oder erneuern (auch für Ordner, die vor dieser Version gewählt wurden).</summary>
    private async Task ScheduleAsync()
    {
        _scheduleTried = true;
        if (scheduler is null || Folder is null)
        {
            return;
        }

        var error = await scheduler.RegisterAsync().ConfigureAwait(true);
        ScheduleText = error is null
            ? T(TextKeys.Keys.Backup.Schedule.Active, new { time = $"{WindowsBackupScheduler.At:HH:mm}" })
            : T(TextKeys.Keys.Backup.Schedule.Failed, new { error });
    }

    /// <summary>Neuen Wiederherstellungsschlüssel erzeugen, z. B. wenn der alte verloren ist; ältere Sicherungen brauchen weiter den alten.</summary>
    [RelayCommand]
    private async Task NewRecoveryKeyAsync()
    {
        if (!CanConfigure)
        {
            return;
        }

        ErrorText = null;
        bool replaces;
        try
        {
            replaces = local.HasRecoveryKey;
        }
        catch (Exception ex) when (IsKeyFailure(ex))
        {
            ErrorText = ex.Message;
            return;
        }

        if (replaces && Dialogs is { } dialogs
            && !(await dialogs.AskAsync(new ConfirmRequest(T(TextKeys.Keys.Backup.Key.Replace.Title), T(TextKeys.Keys.Backup.Key.Replace.Message),
                T(TextKeys.Keys.Backup.Key.Replace.Confirm))).ConfigureAwait(true)).IsConfirmed)
        {
            return;
        }

        if (!TryCreateKey())
        {
            return;
        }

        Message = T(TextKeys.Keys.Backup.Key.New);
    }

    private bool TryCreateKey()
    {
        ErrorText = null;
        try
        {
            NewCode = local.CreateRecoveryKey();
        }
        catch (Exception ex) when (IsKeyFailure(ex))
        {
            ErrorText = ex.Message;
            return false;
        }

        SetKeyUnconfirmed(true);
        return true;
    }

    /// <summary>Die Zugangsdaten dieses PCs lassen sich nicht lesen, entschlüsseln oder speichern.</summary>
    private static bool IsKeyFailure(Exception ex) =>
        ex is LocalServerException or IOException or UnauthorizedAccessException or CryptographicException;

    [RelayCommand]
    private void CodeNoted()
    {
        NewCode = null;
        SetKeyUnconfirmed(false);
    }

    private void SetKeyUnconfirmed(bool value)
    {
        settings.Save(settings.Load() with { RecoveryKeyUnconfirmed = value });
        _keyUnconfirmed = value;
        OnPropertyChanged(nameof(ShowKeyUnconfirmed));
        RaiseReminderChanged();
    }

    private void SetBackupFailed(bool value)
    {
        _backupFailed = value;
        RaiseReminderChanged();
    }

    private void RaiseReminderChanged()
    {
        OnPropertyChanged(nameof(ReminderText));
        OnPropertyChanged(nameof(HasReminder));
    }

    private bool CanBackupNow => !IsDemo && Folder is not null && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanBackupNow))]
    public async Task BackupNowAsync()
    {
        if (Folder is not { } folder)
        {
            return;
        }

        IsBusy = true;
        Message = T(TextKeys.Keys.Backup.Running);
        _lastAttempt = time.GetUtcNow();
        try
        {
            var file = await local.BackupAsync(folder).ConfigureAwait(true);
            var at = time.GetUtcNow();
            settings.Save(settings.Load() with { LastBackupAt = at });
            LastBackupAt = at;
            SetBackupFailed(false);
            ErrorText = null;
            Message = T(TextKeys.Keys.Backup.Saved, new { file = Path.GetFileName(file) });
        }
        catch (LocalServerException ex)
        {
            SetBackupFailed(true);
            ErrorText = ex.Message;
            Message = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Aus dem Hintergrund: sichern, wenn die letzte Sicherung einen Tag alt ist; nach einem Fehler frühestens nach 30 Minuten wieder.</summary>
    public async Task RunIfDueAsync()
    {
        if (IsDemo)
        {
            return;
        }

        if (!_scheduleTried && local.HasRecoveryKey)
        {
            await ScheduleAsync().ConfigureAwait(true);
        }

        var now = time.GetUtcNow();
        if (Folder is null || IsBusy || !local.HasRecoveryKey
            || (LastBackupAt is { } last && now - last < Interval)
            || (_lastAttempt is { } attempt && now - attempt < RetryAfter))
        {
            RaiseReminderChanged();
            return;
        }

        await BackupNowAsync().ConfigureAwait(true);
    }

    private string Local(DateTimeOffset at)
    {
        var local = TimeZoneInfo.ConvertTime(at, time.LocalTimeZone).DateTime;
        return $"{DisplayFormats.Current.Date(local)} {DisplayFormats.Time(local)}";
    }
}
