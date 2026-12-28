using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Art eines Mitarbeitergesprächs in der Auswahl.</summary>
public sealed record HrConversationOption(HrConversationKind Kind, string Label)
{
    public static IReadOnlyList<HrConversationOption> All(ITranslator? translator = null)
    {
        var texts = translator ?? Translations.German;
        return
        [
            new(HrConversationKind.Annual, texts.Translate(TextKeys.Keys.Person.HrConversation.Annual)),
            new(HrConversationKind.Feedback, texts.Translate(TextKeys.Keys.Person.HrConversation.Feedback)),
            new(HrConversationKind.Return, texts.Translate(TextKeys.Keys.Person.HrConversation.Return)),
            new(HrConversationKind.Occasion, texts.Translate(TextKeys.Keys.Person.HrConversation.Occasion)),
        ];
    }

    public override string ToString() => Label;
}

/// <summary>Eine Vereinbarung im offenen Gespräch.</summary>
public sealed partial class HrAgreementRow(string text, bool isDone, Action changed, Action<HrAgreementRow> remove) : ObservableObject
{
    [ObservableProperty]
    public partial string Text { get; set; } = text;

    [ObservableProperty]
    public partial bool IsDone { get; set; } = isDone;

    partial void OnTextChanged(string value) => changed();

    partial void OnIsDoneChanged(bool value) => changed();

    [RelayCommand]
    private void Remove() => remove(this);
}

/// <summary>Ein Eintrag der Liste: Überschrift, Inhalt und die übrigen Angaben als Zeilen.</summary>
public sealed class HrEntryRow(HrEntryDto entry, string title, IReadOnlyList<string> lines, bool isEditable, IRelayCommand edit, IAsyncRelayCommand delete)
{
    public HrEntryDto Entry => entry;

    public string Title => title;

    public string Text => entry.Text;

    public IReadOnlyList<string> Lines => lines;

    public bool IsEditable => isEditable;

    public IRelayCommand EditCommand => edit;

    public IAsyncRelayCommand DeleteCommand => delete;
}

/// <summary>
/// Reiter „Personalakte“ der Personenkarte (R05 Slice 110, Ä252): Mitarbeitergespräche, Anmerkungen und Verwarnungen einer Person, nur für Inhaberin und Manager, und die Auskunft als PDF.
/// Ein offener Eintrag zählt zu den ungespeicherten Änderungen der Karte, hat aber seine eigene Leiste. Bei Ausgeschiedenen nur lesen und exportieren. Rechte, Pflichtfelder, die Vorgabe
/// für das Ablaufdatum und die Verschlüsselung liegen in der API; die Felder hier sagen nur früher, was fehlt.
/// </summary>
public sealed partial class PersonHrFileViewModel : CardFormViewModel, ISavesFiles
{
    private static readonly HashSet<string> FormFields =
    [
        nameof(Date), nameof(Text), nameof(SelectedConversation), nameof(Participants), nameof(FollowUpOn), nameof(FollowUpDone), nameof(IssuedBy), nameof(HandedOverInWriting), nameof(ExpiresOn),
    ];

    private readonly TeamContext _context;
    private readonly string _basePath;
    private readonly string _personName;
    private Guid? _editingId;
    private string _savedState = "";
    private bool _applying;

    public PersonHrFileViewModel(TeamContext context, Guid employeeId, string personName, bool isReadOnly)
        : base(context, nameof(FormTitle), nameof(SaveText))
    {
        _context = context;
        Toast = context.Toast;
        _basePath = $"api/employees/{employeeId}/hr-file";
        _personName = personName;
        IsEditable = !isReadOnly;
        ConversationKinds = HrConversationOption.All(context.Translator);
        SelectedConversation = ConversationKinds[0];
    }

    public IFileSaver? Files { get; set; }

    /// <summary>Ausgeschiedene: nur lesen und exportieren.</summary>
    public bool IsEditable { get; }

    public IReadOnlyList<HrConversationOption> ConversationKinds { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading))]
    public partial bool IsLoaded { get; private set; }

    public bool ShowsLoading => !IsLoaded && !HasLoadError && !ShowsNoAccess;

    /// <summary>Der Server gibt diesen Abschnitt für die Person nicht frei (403, anderer Standort): kein Fehler, nur der Hinweis <see cref="Controls.NoAccessHint"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLoading), nameof(ShowsAddButtons))]
    public partial bool ShowsNoAccess { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadError), nameof(ShowsLoading))]
    public partial string? LoadError { get; private set; }

    public bool HasLoadError => LoadError is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsEmpty))]
    public partial IReadOnlyList<HrEntryRow> Rows { get; private set; } = [];

    public bool ShowsEmpty => IsLoaded && Rows.Count == 0 && !IsEditing;

    /// <summary>Fehler der API beim Speichern, Löschen oder Exportieren.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ShowsFormError), nameof(ShowsListError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>Der Fehler steht dort, wo gerade gearbeitet wird: über der Leiste „Speichern“ oder über den Knöpfen.</summary>
    public bool ShowsFormError => HasError && IsEditing;

    public bool ShowsListError => HasError && !IsEditing;

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    // ---------- Offener Eintrag ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsEmpty), nameof(HasUnsavedChanges), nameof(ShowsAddButtons), nameof(ShowsFormError), nameof(ShowsListError), nameof(HasForm))]
    public partial bool IsEditing { get; private set; }

    public bool ShowsAddButtons => IsEditable && !IsEditing && !ShowsNoAccess;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConversation), nameof(IsWarning), nameof(TextLabel), nameof(SaveText), nameof(HelpSection))]
    public partial HrEntryKind EditKind { get; private set; }

    /// <summary>Abschnitt des Hilfeartikels „Personalakte“, den das Fragezeichen der Leiste öffnet.</summary>
    public string HelpSection => EditKind switch
    {
        HrEntryKind.Conversation => "gespraech",
        HrEntryKind.Warning => "verwarnung",
        _ => "anmerkung",
    };

    public bool IsConversation => EditKind == HrEntryKind.Conversation;

    public bool IsWarning => EditKind == HrEntryKind.Warning;

    /// <summary>Beschriftung des primären Knopfs der Leiste; sie nennt den Gegenstand, denn daneben steht „Speichern“ der Karte.</summary>
    public string SaveText => T(EditKind switch
    {
        HrEntryKind.Conversation => TextKeys.Keys.Person.HrFile.SaveConversation,
        HrEntryKind.Warning => TextKeys.Keys.Person.HrFile.SaveWarning,
        _ => TextKeys.Keys.Person.HrFile.SaveNote,
    });

    public string TextLabel => EditKind switch
    {
        HrEntryKind.Conversation => "Notizen",
        HrEntryKind.Warning => "Grund",
        _ => "Anmerkung",
    };

    public string FormTitle => (EditKind, _editingId is null) switch
    {
        (HrEntryKind.Conversation, true) => T(TextKeys.Keys.Person.HrFile.FormTitle),
        (HrEntryKind.Conversation, false) => T(TextKeys.Keys.Person.HrFile.FormTitle2),
        (HrEntryKind.Warning, true) => T(TextKeys.Keys.Person.HrFile.FormTitle3),
        (HrEntryKind.Warning, false) => T(TextKeys.Keys.Person.HrFile.FormTitle4),
        (_, true) => T(TextKeys.Keys.Person.HrFile.FormTitle5),
        _ => T(TextKeys.Keys.Person.HrFile.FormTitle6),
    };

    [ObservableProperty]
    public partial DateOnly? Date { get; set; }

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    public partial HrConversationOption SelectedConversation { get; set; }

    [ObservableProperty]
    public partial string Participants { get; set; } = "";

    public ObservableCollection<HrAgreementRow> Agreements { get; } = [];

    [ObservableProperty]
    public partial DateOnly? FollowUpOn { get; set; }

    [ObservableProperty]
    public partial bool FollowUpDone { get; set; }

    [ObservableProperty]
    public partial string IssuedBy { get; set; } = "";

    [ObservableProperty]
    public partial bool HandedOverInWriting { get; set; }

    [ObservableProperty]
    public partial DateOnly? ExpiresOn { get; set; }

    [ObservableProperty]
    public partial string? DateError { get; private set; }

    [ObservableProperty]
    public partial string? TextError { get; private set; }

    [ObservableProperty]
    public partial string? IssuedByError { get; private set; }

    [ObservableProperty]
    public partial string? ExpiresError { get; private set; }

    /// <summary>„Gespeichert“, „Gelöscht“ und „Gespeichert: personalakte-Lena Huber.pdf“ als Toast (meldungen.md M1).</summary>
    public ToastState Toast { get; }

    public override bool HasUnsavedChanges => IsEditing && State() != _savedState;

    public override bool HasForm => IsEditing;

    public override string Title => FormTitle;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(HasUnsavedChanges))
        {
            SaveCommand.NotifyCanExecuteChanged();
        }

        if (!_applying && e.PropertyName is { } name && FormFields.Contains(name))
        {
            FormChanged();
        }
    }

    /// <summary>Solange ein Formular offen ist, sind Ändern und Löschen der Zeilen gesperrt, sonst gingen Eingaben verloren.</summary>
    partial void OnIsEditingChanged(bool value)
    {
        foreach (var row in Rows)
        {
            row.EditCommand.NotifyCanExecuteChanged();
            row.DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    public Task EnsureLoadedAsync() => IsLoaded ? Task.CompletedTask : LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        LoadError = null;
        ShowsNoAccess = false;
        var result = await _context.Api.GetAsync<List<HrEntryDto>>(_basePath).ConfigureAwait(true);
        if (result.Value is not { } entries)
        {
            if (result.Status == HttpStatusCode.Forbidden)
            {
                ShowsNoAccess = true;
                return;
            }

            LoadError = TeamContext.LoadFailure(result.Error, T(TextKeys.Keys.Person.HrFile.LoadFailureFallback));
            return;
        }

        Rows = [.. entries.Select(ToRow)];
        IsLoaded = true;
        OnPropertyChanged(nameof(ShowsEmpty));
    }

    [RelayCommand]
    private Task AddConversationAsync() => OpenFormAsync(() => Open(HrEntryKind.Conversation, null));

    [RelayCommand]
    private Task AddNoteAsync() => OpenFormAsync(() => Open(HrEntryKind.Note, null));

    [RelayCommand]
    private Task AddWarningAsync() => OpenFormAsync(() => Open(HrEntryKind.Warning, null));

    [RelayCommand]
    private void AddAgreement()
    {
        Agreements.Add(NewAgreement("", false));
        FormChanged();
    }

    /// <summary>Für die Rückfrage der Karte: speichert nur, wenn etwas geändert ist; false, wenn ein Feld fehlt oder die API ablehnt (dann bleiben die Eingaben).</summary>
    public override Task<bool> SaveChangesAsync() => HasUnsavedChanges ? SaveEntryAsync() : Task.FromResult(true);

    /// <summary>
    /// „Speichern“ prüft auch ein noch leeres Formular: ein neuer Eintrag lässt sich immer speichern (Pflichtangaben meldet die Prüfung), ein vorhandener erst nach einer
    /// Änderung.
    /// </summary>
    private bool CanSave => IsEditing && (_editingId is null || HasUnsavedChanges);

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (IsEditing)
        {
            await SaveEntryAsync().ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void Cancel() => Discard();

    [RelayCommand]
    private void CloseError() => Error = null;

    public override void Discard()
    {
        Close();
        Error = null;
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Error = null;
            var result = await _context.Api.GetBytesAsync($"{_basePath}/export").ConfigureAwait(true);
            if (result.Value is not { } content)
            {
                Error = result.Error ?? T(TextKeys.Keys.Person.HrFile.Error);
                return;
            }

            var invalid = Path.GetInvalidFileNameChars();
            var fileName = $"personalakte-{string.Concat(_personName.Select(c => invalid.Contains(c) ? '-' : c))}.pdf";
            if (Files is not null && await Files.SaveAsync(fileName, T(TextKeys.Keys.Person.HrFile.PdfFileType), ["*.pdf"], content).ConfigureAwait(true))
            {
                Toast.Show(T(TextKeys.Keys.Person.HrFile.SavedFile, new { fileName = Files.SavedName(fileName) }));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error = T(TextKeys.Keys.Person.HrFile.Error2);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string Day(DateOnly day) => DisplayFormats.Current.Date(day);

    private static string? Clean(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string DayKey(DateOnly? day) => day?.ToString("O", CultureInfo.InvariantCulture) ?? "";

    private string TitleOf(HrEntryDto entry) => entry.Kind switch
    {
        HrEntryKind.Conversation => $"{ConversationKinds.FirstOrDefault(o => o.Kind == entry.ConversationKind)?.Label ?? T(TextKeys.Keys.Person.HrFile.Conversation)}, {Day(entry.Date)}",
        HrEntryKind.Warning => T(TextKeys.Keys.Person.HrFile.WarningTitle, new { day = Day(entry.Date) }),
        _ => T(TextKeys.Keys.Person.HrFile.NoteTitle, new { day = Day(entry.Date) }),
    };

    private IEnumerable<string> LinesOf(HrEntryDto entry)
    {
        if (entry.Participants is { } participants)
        {
            yield return T(TextKeys.Keys.Person.HrFile.Participants, new { participants });
        }

        foreach (var agreement in entry.Agreements)
        {
            yield return T(agreement.IsDone ? TextKeys.Keys.Person.HrFile.AgreementDone : TextKeys.Keys.Person.HrFile.AgreementOpen, new { text = agreement.Text });
        }

        if (entry.FollowUpOn is { } followUp)
        {
            yield return T(entry.FollowUpDone ? TextKeys.Keys.Person.HrFile.FollowUpDone : TextKeys.Keys.Person.HrFile.FollowUp, new { day = Day(followUp) });
        }

        if (entry.Kind == HrEntryKind.Warning)
        {
            yield return T(TextKeys.Keys.Person.HrFile.IssuedBy, new { issuedBy = entry.IssuedBy });
            yield return T(entry.HandedOverInWriting ? TextKeys.Keys.Person.HrFile.HandedOver : TextKeys.Keys.Person.HrFile.NotHandedOver);
            if (entry.ExpiresOn is { } expires)
            {
                yield return T(TextKeys.Keys.Person.HrFile.ValidUntil, new { day = Day(expires) });
            }
        }
    }

    private HrEntryRow ToRow(HrEntryDto entry) => new(entry, TitleOf(entry), [.. LinesOf(entry)], IsEditable,
        new AsyncRelayCommand(() => OpenFormAsync(() => Open(entry.Kind, entry)), () => !IsEditing), new AsyncRelayCommand(() => DeleteAsync(entry), () => !IsEditing));

    private async Task<bool> SaveEntryAsync()
    {
        if (!Check())
        {
            return false;
        }

        Error = null;
        var input = ToInput();
        var result = _editingId is { } id
            ? await _context.Api.PutAsync<HrEntryDto>($"{_basePath}/{id}", input).ConfigureAwait(true)
            : await _context.Api.PostAsync<HrEntryDto>(_basePath, input).ConfigureAwait(true);
        if (result.Value is null)
        {
            Error = result.Error ?? T(TextKeys.Keys.Person.HrFile.Error3);
            return false;
        }

        Close();
        await LoadAsync().ConfigureAwait(true);
        Toast.Show("Gespeichert");
        return true;
    }

    private async Task DeleteAsync(HrEntryDto entry)
    {
        if (_context.Dialogs is not { } dialogs)
        {
            return;
        }

        var answer = await dialogs.AskAsync(new ConfirmRequest(T(TextKeys.Keys.Person.HrFile.Text), T(TextKeys.Keys.Person.HrFile.DeleteMessage, new { title = TitleOf(entry) }), T(TextKeys.Keys.Person.HrFile.Text2))).ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _context.Api.DeleteAsync<object>($"{_basePath}/{entry.Id}").ConfigureAwait(true);
        if (result.Error is { } error)
        {
            Error = error;
            return;
        }

        Error = null;
        await LoadAsync().ConfigureAwait(true);
        Toast.Show(T(TextKeys.Keys.Person.HrFile.Show));
    }

    private void Open(HrEntryKind kind, HrEntryDto? entry)
    {
        _applying = true;
        _editingId = entry?.Id;
        EditKind = kind;
        Date = entry?.Date ?? _context.Today;
        Text = entry?.Text ?? "";
        SelectedConversation = ConversationKinds.FirstOrDefault(o => o.Kind == entry?.ConversationKind) ?? ConversationKinds[0];
        Participants = entry?.Participants ?? "";
        Agreements.Clear();
        foreach (var agreement in entry?.Agreements ?? [])
        {
            Agreements.Add(NewAgreement(agreement.Text, agreement.IsDone));
        }

        FollowUpOn = entry?.FollowUpOn;
        FollowUpDone = entry?.FollowUpDone ?? false;
        IssuedBy = entry?.IssuedBy ?? _context.User.DisplayName;
        HandedOverInWriting = entry?.HandedOverInWriting ?? false;
        ExpiresOn = entry?.ExpiresOn;
        _applying = false;
        DateError = TextError = IssuedByError = ExpiresError = Error = null;
        _savedState = State();
        OnPropertyChanged(nameof(FormTitle));
        IsEditing = true;
        RequestFocus("HrTextField");
    }

    private void Close()
    {
        IsEditing = false;
        _editingId = null;
        Agreements.Clear();
    }

    private HrAgreementRow NewAgreement(string text, bool isDone) => new(text, isDone, FormChanged, row =>
    {
        Agreements.Remove(row);
        FormChanged();
    });

    private void FormChanged()
    {
        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    /// <summary>Alles, was gespeichert würde, als ein Text; zwei Stände sind gleich, wenn jedes Feld gleich ist.</summary>
    private string State() => string.Join('\n', [
        DayKey(Date), Text, SelectedConversation.Kind.ToString(), Participants, DayKey(FollowUpOn), FollowUpDone.ToString(), IssuedBy, HandedOverInWriting.ToString(), DayKey(ExpiresOn),
        .. Agreements.Select(a => $"{a.IsDone} {a.Text}"),
    ]);

    private bool Check()
    {
        DateError = Date is null ? T(TextKeys.Keys.Person.HrFile.DateError, new { example = DateInputParser.Format(new DateOnly(2026, 10, 21)) }) : null;
        TextError = !string.IsNullOrWhiteSpace(Text) ? null
            : T(IsWarning ? TextKeys.Keys.Person.HrFile.EnterReason : IsConversation ? TextKeys.Keys.Person.HrFile.EnterNotes : TextKeys.Keys.Person.HrFile.EnterNote);
        IssuedByError = IsWarning && string.IsNullOrWhiteSpace(IssuedBy) ? T(TextKeys.Keys.Person.HrFile.IssuedByError) : null;
        ExpiresError = IsWarning && ExpiresOn < Date ? T(TextKeys.Keys.Person.HrFile.ExpiresError) : null;
        var first = DateError is not null ? "HrDateField"
            : TextError is not null ? "HrTextField"
            : IssuedByError is not null ? "HrIssuedByField"
            : ExpiresError is not null ? "HrExpiresField"
            : null;
        if (first is not null)
        {
            RequestFocus(first);
        }

        return first is null;
    }

    private HrEntryInput ToInput() => new(
        EditKind,
        Date!.Value,
        Text.Trim(),
        IsConversation ? SelectedConversation.Kind : null,
        IsConversation ? Clean(Participants) : null,
        IsConversation ? [.. Agreements.Where(a => !string.IsNullOrWhiteSpace(a.Text)).Select(a => new HrAgreement(a.Text.Trim(), a.IsDone))] : null,
        IsConversation ? FollowUpOn : null,
        IsConversation && FollowUpDone,
        IsWarning ? Clean(IssuedBy) : null,
        IsWarning && HandedOverInWriting,
        IsWarning ? ExpiresOn : null);
}
