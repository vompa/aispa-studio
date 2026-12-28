using System.Collections.ObjectModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Art des Postfachs in der Auswahl.</summary>
public sealed record MailboxKindOption(MailboxKind Value, string Label)
{
    public static IReadOnlyList<MailboxKindOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(MailboxKind.Imap, text.Translate(TextKeys.Keys.Intake.MailboxKind.Imap)),
            new(MailboxKind.Graph, "Microsoft 365"),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Verschlüsselung der Verbindung in der Auswahl.</summary>
public sealed record SecurityOption(MailboxSecurity Value, string Label)
{
    public static IReadOnlyList<SecurityOption> For(ITranslator? translator = null)
    {
        var text = translator ?? Translations.German;
        return
        [
            new(MailboxSecurity.SslOnConnect, "SSL/TLS"),
            new(MailboxSecurity.StartTls, "STARTTLS"),
            new(MailboxSecurity.None, text.Translate(TextKeys.Keys.Intake.Security.None)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Modell, das die Portal-Mails eines Postfachs liest, in der Auswahl.</summary>
public sealed record PatternModelOption(PatternModel Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>Standort eines Postfachs in der Auswahl; ohne Kennung gilt es für alle.</summary>
public sealed record MailboxLocationOption(Guid? Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>
/// Postfach und Nummern (R05 Slice 97; T-445, Paket 5g): je Postfach eine Zeile mit Stand, Zählern und Schalter „Abrufen und senden“, das Formular in der Seitenleiste
/// (<see cref="Editor"/>), darunter die WhatsApp-Verbindungen (<see cref="WhatsApp"/>, T-448) und was für das ganze Spa gilt: Absenderregeln (<see cref="SenderRules"/>, eigene Speicherebene) und Nummern (nur lesend).
/// </summary>
public sealed partial class IntakeViewModel : LocalizedViewModel, INativeArea, IFocusTarget, ITakesNewLocation
{
    public const string NameField = MailboxEditorViewModel.NameField;

    private const string MailboxesPath = "api/intake/mailboxes";

    private readonly IWorkstationApi _api;
    private readonly TimeZoneInfo _zone;
    private readonly TimeSpan _interval;
    private readonly int _attempts;

    // Nur an der Oberfläche wird das Zurücksetzen nachgestellt; ohne sie (Modelltests) gilt es sofort.
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current as AvaloniaSynchronizationContext;
    private IReadOnlyList<LocationDto> _locations = [];
    private Dictionary<Guid, string> _alerts = [];
    // Zählt hoch, wenn die Maske verlassen wird; ein älteres Nachfragen endet dann.
    private int _visit;
    private Guid? _pending;
    private bool _internal;

    public IntakeViewModel(IWorkstationApi api, TimeZoneInfo zone, TimeSpan? checkInterval = null, ToastState? toast = null, ITranslator? translator = null, bool standalone = false)
        : base(translator, nameof(Title), nameof(Summary), nameof(PanelTitle))
    {
        _api = api;
        _zone = zone;
        _interval = checkInterval ?? TimeSpan.FromSeconds(2);
        _attempts = 30;
        Toast = toast ?? new ToastState(TimeProvider.System);
        Standalone = standalone;
        Editor = new MailboxEditorViewModel(Translator, standalone);
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MailboxEditorViewModel.HasUnsavedChanges))
            {
                OnPropertyChanged(nameof(HasUnsavedChanges));
            }
            else if (e.PropertyName == nameof(MailboxEditorViewModel.FocusTarget))
            {
                FocusTarget = Editor.FocusTarget;
            }
        };
        SenderRules = new SenderRulesViewModel(api, AskAsync, Translator);
        WhatsApp = new WhatsAppSectionViewModel(api, zone, _interval, () => Dialogs, LeaveForWhatsAppAsync, Toast, Translator);
        WhatsApp.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WhatsAppSectionViewModel.HasUnsavedChanges))
            {
                OnPropertyChanged(nameof(HasUnsavedChanges));
            }
        };
        // Die Felder beider Leisten stehen in derselben Ansicht; sie setzt den Fokus über die Maske.
        WhatsApp.Editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WhatsAppEditorViewModel.FocusTarget))
            {
                FocusTarget = WhatsApp.Editor.FocusTarget;
            }
        };
    }

    public string Title => T(TextKeys.Keys.Intake.View.Title);

    /// <summary>Einzelplatz: kein Anbieter erreicht diesen PC, statt der Einrichtung von WhatsApp, SMS und Anrufen steht je ein Satz (T-449).</summary>
    public bool Standalone { get; }

    public MailboxEditorViewModel Editor { get; }

    public SenderRulesViewModel SenderRules { get; }

    public WhatsAppSectionViewModel WhatsApp { get; }

    /// <summary>Öffnet den Posteingang, mit Kennung und Bezeichnung nur die Nachrichten dieses Postfachs; ohne Posteingang fehlt der Weg dorthin.</summary>
    public Func<Guid?, string?, Task>? InboxRequested
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged(nameof(CanOpenInbox));
        }
    }

    public bool CanOpenInbox => InboxRequested is not null;

    /// <summary>Die Nummern des Spas, je Zeile „Kanal: Adresse“.</summary>
    public ObservableCollection<string> Routes { get; } = [];

    public bool HasRoutes => Routes.Count > 0;

    /// <summary>Die Postfächer des Spas, nach Bezeichnung.</summary>
    public ObservableCollection<MailboxRowViewModel> Mailboxes { get; } = [];

    /// <summary>Das Postfach der Seitenleiste; bei einem neuen keines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMailbox), nameof(PanelTitle), nameof(PanelSubtitle))]
    public partial MailboxRowViewModel? Current { get; private set; }

    public bool HasMailbox => Current is not null;

    [ObservableProperty]
    public partial bool IsPanelOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PanelTitle), nameof(HasUnsavedChanges))]
    public partial bool IsAdding { get; private set; }

    public string PanelTitle => IsAdding ? T(TextKeys.Keys.Intake.List.AddButton) : Current?.Name ?? "";

    public string PanelSubtitle => Current?.Address ?? "";

    /// <summary>Die Tagessumme aller Postfächer.</summary>
    public string Summary => T(TextKeys.Keys.Intake.Overview.Today, new
    {
        received = Mailboxes.Sum(r => r.Dto.Today?.Received ?? 0),
        booked = Mailboxes.Sum(r => r.Dto.Today?.Booked ?? 0),
        review = Mailboxes.Sum(r => r.Dto.Today?.ToReview ?? 0),
    });

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmpty))]
    public partial bool IsLoaded { get; private set; }

    public bool ShowEmpty => IsLoaded && Mailboxes.Count == 0;

    public bool HasRows => Mailboxes.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial bool IsSaving { get; private set; }

    /// <summary>Speichern in der Seitenleiste ist gescheitert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Die Bestätigung nach dem Speichern und Entfernen: der eine Toast der Shell.</summary>
    public ToastState Toast { get; }

    public bool HasUnsavedChanges => (IsPanelOpen && Editor.HasUnsavedChanges) || WhatsApp.HasUnsavedChanges;

    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        var boxes = await _api.GetAsync<List<SpaMailboxDto>>(MailboxesPath).ConfigureAwait(true);
        var routes = boxes.Ok ? await _api.GetAsync<List<IntakeRouteDto>>("api/intake/routes").ConfigureAwait(true) : null;
        var locations = routes is { Ok: true } ? await _api.GetAsync<List<LocationDto>>("api/locations").ConfigureAwait(true) : null;
        if (!boxes.Ok || routes is not { Ok: true } || locations is not { Ok: true })
        {
            LoadError = boxes.Error ?? routes?.Error ?? locations?.Error ?? T(TextKeys.Keys.Intake.View.LoadError);
            return;
        }

        _locations = locations.Value ?? [];

        // Ohne Vorbelegung bleiben die Felder von Hand ausfüllbar.
        var providers = await _api.GetAsync<List<MailProviderDto>>("api/intake/mail-providers").ConfigureAwait(true);
        Editor.Providers = providers.Value ?? [];
        await LoadAlertsAsync().ConfigureAwait(true);
        Show(boxes.Value ?? []);
        Routes.Clear();
        foreach (var route in routes.Value ?? [])
        {
            Routes.Add($"{ChannelLabel(route.Channel)}: {route.Address}");
        }

        OnPropertyChanged(nameof(HasRoutes));
        await SenderRules.LoadAsync().ConfigureAwait(true);
        await LoadWhatsAppAsync().ConfigureAwait(true);
        IsLoaded = true;
        await OpenPendingAsync().ConfigureAwait(true);
    }

    public async Task EnsureLoadedAsync()
    {
        if (!IsLoaded)
        {
            await LoadAsync().ConfigureAwait(true);
            return;
        }

        await RefreshAsync().ConfigureAwait(true);
        await LoadWhatsAppAsync().ConfigureAwait(true);
        await OpenPendingAsync().ConfigureAwait(true);
    }

    public void AddLocation(LocationDto location) => _locations = [.. _locations, location];

    private Task LoadWhatsAppAsync() => Standalone ? Task.CompletedTask : WhatsApp.LoadAsync(_locations);

    /// <summary>Beim Verlassen der Maske endet das Nachfragen nach einer Prüfung oder Testmail.</summary>
    public void StopWaiting()
    {
        _visit++;
        WhatsApp.StopWaiting();
    }

    private bool CanSave => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task AddAsync()
    {
        if (WhatsApp.IsSaving || !await ConfirmLeaveAsync().ConfigureAwait(true))
        {
            return;
        }

        WhatsApp.Close();
        Show(null, adding: true);
        FocusTarget = null;
        FocusTarget = NameField;
    }

    /// <summary>Öffnet das Formular eines Postfachs in der Seitenleiste; ungespeicherte Änderungen fragen vorher.</summary>
    public async Task EditAsync(MailboxRowViewModel row)
    {
        if ((row == Current && IsPanelOpen) || IsSaving || WhatsApp.IsSaving || !await ConfirmLeaveAsync().ConfigureAwait(true))
        {
            return;
        }

        WhatsApp.Close();
        Show(Mailboxes.FirstOrDefault(r => r.Id == row.Id), adding: false);
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync() => await SaveChangesAsync().ConfigureAwait(true);

    public async Task<bool> SaveChangesAsync()
    {
        if (WhatsApp.IsPanelOpen)
        {
            return await WhatsApp.SaveChangesAsync().ConfigureAwait(true);
        }

        if (IsSaving || !IsPanelOpen)
        {
            return false;
        }

        Error = null;
        Editor.ClearFieldErrors();
        IsSaving = true;
        var row = Current;
        var result = row is not null
            ? await _api.PutAsync<SpaMailboxDto>($"{MailboxesPath}/{row.Id}", Editor.Input(row.IsOn)).ConfigureAwait(true)
            : await _api.PostAsync<SpaMailboxDto>(MailboxesPath, Editor.Input(true)).ConfigureAwait(true);
        IsSaving = false;
        if (result.Value is not { } saved)
        {
            Error = result.Error ?? T(TextKeys.Keys.Intake.View.Error);
            Editor.ShowFieldErrors(result.FieldErrors);
            return false;
        }

        var isNew = row is null;
        row = Put(saved);
        Show(row, adding: false);
        Toast.ShowSaved(T(TextKeys.Keys.Common.State.Saved));
        if (isNew)
        {
            // Ein neues Postfach wird gleich geprüft; Speichern wartet nicht darauf.
            row.CheckCommand.Execute(null);
        }

        return true;
    }

    [RelayCommand]
    public void Discard()
    {
        if (WhatsApp.IsPanelOpen)
        {
            WhatsApp.Discard();
            return;
        }

        if (IsAdding)
        {
            Close();
        }
        else
        {
            Editor.Apply(Current?.Dto, _locations);
        }

        Error = null;
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (Current is not { } row)
        {
            return;
        }

        var answer = await AskAsync(new ConfirmRequest(T(TextKeys.Keys.Intake.View.Text),
            T(TextKeys.Keys.Intake.View.Text2, new { secretLabel = Editor.SecretLabel }), T(TextKeys.Keys.Common.Action.Remove),
            AlternativeText: row.IsOn ? T(TextKeys.Keys.Intake.Overview.SwitchOffInstead) : null)).ConfigureAwait(true);
        if (answer.Choice == ConfirmChoice.Alternative)
        {
            row.SetSwitch(false);
            await SetEnabledAsync(row, false).ConfigureAwait(true);
            return;
        }

        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _api.DeleteAsync<object>($"{MailboxesPath}/{row.Id}").ConfigureAwait(true);
        if (!result.Ok)
        {
            Error = result.Error ?? T(TextKeys.Keys.Intake.View.NotifyText5);
            return;
        }

        Close();
        Mailboxes.Remove(row);
        Counted();
        Toast.Show(T(TextKeys.Keys.Intake.View.NotifyText6));
    }

    /// <summary>Schalter „Abrufen und senden“: wirkt sofort und lässt das Formular, wie es ist.</summary>
    private async Task SetEnabledAsync(MailboxRowViewModel row, bool enabled)
    {
        row.Notify(MailboxAction.Switch, null);
        var result = await _api.PutAsync<SpaMailboxDto>($"{MailboxesPath}/{row.Id}/enabled", new MailboxEnabledInput(enabled)).ConfigureAwait(true);
        if (result.Value is not { } saved)
        {
            row.SetSwitch(!enabled);
            row.Notify(MailboxAction.Switch, result.Error ?? T(TextKeys.Keys.Intake.View.Error));
            return;
        }

        await LoadAlertsAsync().ConfigureAwait(true);
        Put(saved);
    }

    /// <summary>Sofort abrufen; das Ergebnis kommt über die Queue, deshalb wird nachgefragt, bis eine neue Prüfung da ist.</summary>
    private async Task CheckAsync(MailboxRowViewModel row)
    {
        var before = row.Dto.LastCheck?.CheckedAt;
        row.IsChecking = true;
        await RequestAndWaitAsync(row, MailboxAction.Check, "check", box => box.LastCheck?.CheckedAt != before).ConfigureAwait(true);
        row.IsChecking = false;
    }

    /// <summary>Testmail an die eigene Adresse; nachgefragt wird, bis sie angekommen oder der Versand gescheitert ist.</summary>
    private async Task TestMailAsync(MailboxRowViewModel row)
    {
        var before = row.Dto.LastTestMail?.ReceivedAt;
        row.IsTesting = true;
        await RequestAndWaitAsync(row, MailboxAction.TestMail, "test-mail",
            box => box.LastTestMail is { } mail && (!string.IsNullOrEmpty(mail.Error) || (mail.ReceivedAt is not null && mail.ReceivedAt != before))).ConfigureAwait(true);
        row.IsTesting = false;
    }

    private async Task RequestAndWaitAsync(MailboxRowViewModel row, MailboxAction kind, string action, Func<SpaMailboxDto, bool> done)
    {
        row.Notify(kind, null);
        var visit = _visit;
        var started = await _api.PostAsync<object>($"{MailboxesPath}/{row.Id}/{action}", null).ConfigureAwait(true);
        if (!started.Ok)
        {
            row.Notify(kind, started.Error ?? T(TextKeys.Keys.Intake.View.Error));
            return;
        }

        for (var attempt = 0; attempt < _attempts && visit == _visit; attempt++)
        {
            await Task.Delay(_interval).ConfigureAwait(true);
            var current = await _api.GetAsync<List<SpaMailboxDto>>(MailboxesPath).ConfigureAwait(true);
            if (current.Value?.FirstOrDefault(b => b.Id == row.Id) is not { } box || !Mailboxes.Contains(row))
            {
                continue;
            }

            var finished = done(box);
            if (finished)
            {
                await LoadAlertsAsync().ConfigureAwait(true);
            }

            Put(box);
            if (finished)
            {
                return;
            }
        }

        if (visit == _visit)
        {
            row.Notify(kind, T(TextKeys.Keys.Intake.View.NotifyText4), InfoBarSeverity.Info);
        }
    }

    private Task ShowReviewAsync(MailboxRowViewModel row) => InboxRequested?.Invoke(row.Id, row.Name) ?? Task.CompletedTask;

    [RelayCommand]
    private Task OpenInboxAsync() => InboxRequested?.Invoke(null, null) ?? Task.CompletedTask;

    /// <summary>Vor dem Öffnen einer WhatsApp-Verbindung: nach ungespeicherten Änderungen fragen und das Postfach-Formular schließen; nur eine Leiste ist offen.</summary>
    private async Task<bool> LeaveForWhatsAppAsync()
    {
        if (IsSaving || !await ConfirmLeaveAsync().ConfigureAwait(true))
        {
            return false;
        }

        Close();
        return true;
    }

    private Task<bool> ConfirmLeaveAsync() => HasUnsavedChanges ? UnsavedChanges.ConfirmLeaveAsync(Dialogs, this, Translator) : Task.FromResult(true);

    private async Task RefreshAsync()
    {
        var boxes = await _api.GetAsync<List<SpaMailboxDto>>(MailboxesPath).ConfigureAwait(true);
        if (boxes.Value is not { } list)
        {
            return;
        }

        await LoadAlertsAsync().ConfigureAwait(true);
        Show(list);
    }

    private async Task LoadAlertsAsync()
    {
        var alerts = await _api.GetAsync<List<MailboxAlertDto>>($"{MailboxesPath}/alerts").ConfigureAwait(true);
        _alerts = (alerts.Value ?? []).GroupBy(a => a.MailboxId).ToDictionary(g => g.Key, g => string.Join(" ", g.Select(a => a.Text)));
    }

    /// <summary>Gleicht die Zeilen mit der Liste der API ab, ohne sie neu aufzubauen: Fokus und Auswahl bleiben.</summary>
    private void Show(List<SpaMailboxDto> boxes)
    {
        foreach (var gone in Mailboxes.Where(r => boxes.All(b => b.Id != r.Id)).ToList())
        {
            if (gone == Current)
            {
                Close();
            }

            Mailboxes.Remove(gone);
        }

        foreach (var box in boxes)
        {
            Put(box).ClearNotices();
        }

        Counted();
    }

    private MailboxRowViewModel Put(SpaMailboxDto box)
    {
        var row = Mailboxes.FirstOrDefault(r => r.Id == box.Id);
        var renamed = row is not null && row.Name != box.Name;
        if (row is null)
        {
            row = new MailboxRowViewModel(box, _zone, SetEnabledAsync, CheckAsync, TestMailAsync, EditAsync, ShowReviewAsync, Translator, Standalone);
        }

        row.Update(box, LocationName(box.LocationId), _alerts.GetValueOrDefault(box.Id));
        if (!Mailboxes.Contains(row) || renamed)
        {
            var index = Mailboxes.Count(r => r != row && StringComparer.CurrentCultureIgnoreCase.Compare(r.Name, row.Name) <= 0);
            if (renamed)
            {
                Mailboxes.Move(Mailboxes.IndexOf(row), index);
            }
            else
            {
                Mailboxes.Insert(index, row);
            }
        }

        Counted();
        if (row == Current)
        {
            OnPropertyChanged(nameof(PanelTitle));
            OnPropertyChanged(nameof(PanelSubtitle));
        }

        return row;
    }

    private void Counted()
    {
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(ShowEmpty));
        OnPropertyChanged(nameof(HasRows));
    }

    private string LocationName(Guid? id) => id is null
        ? T(TextKeys.Keys.Intake.Location.All)
        : _locations.FirstOrDefault(l => l.Id == id)?.Name ?? T(TextKeys.Keys.Intake.Location.Unknown);

    private void Show(MailboxRowViewModel? row, bool adding)
    {
        Error = null;
        Editor.Apply(row?.Dto, _locations);
        IsAdding = adding;
        Current = row;
        Editor.Row = row;
        SetPanelOpen(row is not null || adding);
        foreach (var item in Mailboxes)
        {
            item.IsCurrent = item == row;
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private void Close() => Show(null, adding: false);

    private void SetPanelOpen(bool open)
    {
        _internal = true;
        IsPanelOpen = open;
        _internal = false;
    }

    partial void OnIsPanelOpenChanged(bool value)
    {
        if (_internal || value)
        {
            return;
        }

        if (HasUnsavedChangesBeforeClose)
        {
            // Esc und Kreuz schließen die Leiste sofort; mit ungespeicherten Änderungen fragt die Seite erst und öffnet sie bis dahin wieder.
            Revert(() => SetPanelOpen(true));
            _ = CloseAskAsync();
            return;
        }

        Close();
    }

    private bool HasUnsavedChangesBeforeClose => Editor.HasUnsavedChanges;

    private async Task CloseAskAsync()
    {
        // Ohne Oberfläche steht die Leiste hier schon wieder offen; mit ihr erst nach dem nachgestellten Zurücksetzen.
        await Task.Yield();
        if (await ConfirmLeaveAsync().ConfigureAwait(true))
        {
            Close();
        }
    }

    private void Revert(Action restore)
    {
        if (_ui is null)
        {
            restore();
        }
        else
        {
            _ui.Post(_ => restore(), null);
        }
    }

    private async Task OpenPendingAsync()
    {
        if (_pending is not { } id || !IsLoaded)
        {
            return;
        }

        if (Mailboxes.FirstOrDefault(r => r.Id == id) is { } row)
        {
            _pending = null;
            await EditAsync(row).ConfigureAwait(true);
        }
        else if (WhatsApp.Rows.FirstOrDefault(r => r.Id == id) is { } connection)
        {
            _pending = null;
            await connection.EditCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void CloseError() => Error = null;

    /// <summary>Sprung aus den Meldungen: wählt das Postfach oder die WhatsApp-Verbindung und öffnet das Formular; steht die Maske noch nicht, nach dem Laden.</summary>
    public void Open(Guid? id, string? section, string? field)
    {
        _pending = id;
        if (IsLoaded)
        {
            _ = OpenPendingAsync();
        }
    }

    private string ChannelLabel(BookingChannel channel) => channel switch
    {
        BookingChannel.Email => T(TextKeys.Keys.Common.Channel.Mail),
        BookingChannel.Sms => "SMS",
        BookingChannel.WhatsApp => "WhatsApp",
        BookingChannel.Phone => T(TextKeys.Keys.Common.Channel.Phone),
        _ => channel.ToString(),
    };
}
