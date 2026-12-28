using System.ComponentModel;
using System.Text.Json;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Was der Reiter „Zugang und Rolle“ zeigt.</summary>
public enum AccessMode
{
    /// <summary>Zugang bearbeiten (<c>MemberForm</c>), gespeichert mit der Leiste der Karte.</summary>
    Member,

    /// <summary>Der eigene Zugang: nur lesbar.</summary>
    Own,

    /// <summary>Einladen (<c>InviteForm</c>).</summary>
    Invite,

    /// <summary>Einzelplatz: Zugang anlegen (<c>AccountForm</c>).</summary>
    Account,

    /// <summary>Offene Einladung mit „Einladung zurückziehen“.</summary>
    Invitation,
}

/// <summary>
/// Reiter „Zugang und Rolle“ der Personenkarte (R05 Slice 98): die Felder von <c>AccessEditor</c>, <c>MemberForm</c>, <c>InviteForm</c> und <c>AccountForm</c> aus
/// <c>web/src/admin/StaffPage.tsx</c> mit denselben Regeln (Backoffice für alle Standorte, „Berichte mit Beträgen“ nur Standortleitung und Rezeption und nur durch
/// Inhaber und Manager vergeben, „Auswertungen ohne Beträge“ nur Therapeut:in, keine Befristung für Inhaber). Die Rollenauswahl zeigt alle Rollen; was die
/// angemeldete Person nicht vergeben darf, lehnt die API mit Grund ab.
/// </summary>
public sealed partial class PersonAccessViewModel : LocalizedViewModel
{
    private static readonly string[] Inputs =
        [nameof(Role), nameof(Person), nameof(Until), nameof(AmountReports), nameof(PlainReports), nameof(AllLocations), nameof(IsActive),
            nameof(InviteName), nameof(InviteEmail), nameof(AccountName), nameof(UserName), nameof(Password)];

    private readonly TeamContext _context;
    private readonly Action _changed;
    private readonly Guid? _employeeId;
    private readonly string _employeeName;
    private InvitationDto? _invitation;
    private StaffMemberDto? _member;
    private string _state = "";
    private bool _applying;

    public PersonAccessViewModel(TeamContext context, AccessMode mode, StaffMemberDto? member = null, InvitationDto? invitation = null,
        EmployeeDto? employee = null, Action? changed = null)
        : base(context.Translator, nameof(Heading), nameof(InfoTip), nameof(InfoText), nameof(RoleHint), nameof(InvitationText), nameof(SentHint), nameof(CopyLinkLabel), nameof(LinkFieldName))
    {
        _context = context;
        _changed = changed ?? (() => { });
        _member = member;
        _invitation = invitation;
        Mode = mode;
        _employeeId = employee?.Id;
        _employeeName = employee?.DisplayName ?? "";
        _applying = true;
        InviteName = _employeeName;
        AccountName = _employeeName;
        Locations = [.. context.Data.Locations.Select(l => new CheckOption(l.Id, l.Name, false, Changed))];
        // Nur vergebbare Rollen; die Rolle, die der Zugang oder die Einladung schon hat, bleibt sichtbar.
        Roles = [.. RoleChoice.For(Translator).Where(r => context.MayGrant(r.Role) || r.Role == member?.Role || r.Role == invitation?.Role)];
        Role = Roles[0];
        People = [];
        _applying = false;
        Apply(member);
    }

    /// <summary>„Weitere Angaben“ (Zuordnung, Befristung) sind aufgeklappt; zu, solange der Zugang nicht befristet ist (masken.md R2).</summary>
    [ObservableProperty]
    public partial bool MoreOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMember), nameof(IsOwn), nameof(IsInvite), nameof(IsAccount), nameof(IsInvitation), nameof(ShowsFields), nameof(Heading),
        nameof(HelpSection), nameof(CanExtend), nameof(CanResetPassword), nameof(CanIssueSignInLink), nameof(InvitationText))]
    public partial AccessMode Mode { get; private set; }

    public bool IsMember => Mode == AccessMode.Member;

    public bool IsOwn => Mode == AccessMode.Own;

    public bool IsInvite => Mode == AccessMode.Invite;

    public bool IsAccount => Mode == AccessMode.Account;

    public bool IsInvitation => Mode == AccessMode.Invitation;

    /// <summary>Die Felder von Rolle bis Standorte: beim Bearbeiten, Einladen und Anlegen.</summary>
    public bool ShowsFields => Mode is AccessMode.Member or AccessMode.Invite or AccessMode.Account;

    /// <summary>Überschrift des Reiters je nach Fall.</summary>
    public string Heading => Mode switch
    {
        AccessMode.Invite => T(TextKeys.Keys.Person.Access.Heading),
        AccessMode.Account => T(TextKeys.Keys.Person.Access.Heading2),
        AccessMode.Invitation => T(TextKeys.Keys.Person.Access.Heading3),
        _ => T(TextKeys.Keys.Person.Access.Heading4),
    };

    /// <summary>Abschnitt der Hilfe zum Fragezeichen der Überschrift.</summary>
    public string HelpSection => Mode switch
    {
        AccessMode.Invite => "person-einladen",
        AccessMode.Account => "zugang-anlegen",
        AccessMode.Invitation => "offene-einladungen",
        _ => "zugang-bearbeiten",
    };

    /// <summary>Unter der Überschrift: Adresse und Passkeys, im Einzelplatz der Benutzername (wie <c>MemberForm</c>).</summary>
    public string? InfoText => _member is not { } m ? null
        : _context.Standalone
            ? T(m.MustChangePassword ? TextKeys.Keys.Person.Access.UserNameLineInitial : TextKeys.Keys.Person.Access.UserNameLine, new { userName = m.UserName ?? "?" })
            : T(TextKeys.Keys.Person.Access.PasskeyLine, new { email = m.Email, count = m.PasskeyCount });

    /// <summary>Tooltip der Zeile: was ein Passkey ist; im Einzelplatz steht in der Zeile kein Passkey, dann entfällt er.</summary>
    public string? InfoTip => _member is not null && !_context.Standalone
        ? T(TextKeys.Keys.Person.Access.InfoTip) : null;

    public bool HasInfoText => InfoText is not null;

    public IReadOnlyList<RoleChoice> Roles { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RoleHint), nameof(ShowsPlainReports), nameof(ShowsAmountReports), nameof(ShowsUntil), nameof(IsBackoffice),
        nameof(ShowsLocationChoice), nameof(CanExtend))]
    public partial RoleChoice Role { get; set; }

    /// <summary>Warum die API die geänderte Rolle abgelehnt hat, am Feld (masken.md R8).</summary>
    [ObservableProperty]
    public partial string? RoleError { get; private set; }

    /// <summary>Hinweis unter der Rolle; bei Inhaber und Manager, wenn die angemeldete Person nicht Inhaber ist, dazu, wer sie vergibt.</summary>
    public string RoleHint => Role.Role is StaffRole.Owner or StaffRole.GeneralManager && !_context.IsOwner
        ? T(TextKeys.Keys.Person.Access.RoleHintOwnerOnly, new { hint = RoleChoice.HintOf(Role.Role, Translator) })
        : RoleChoice.HintOf(Role.Role, Translator);

    /// <summary>„Person im Team“: Personen ohne eigenen Zugang; die erste Wahl heißt je nach Rolle „Bitte wählen“ oder „Keine (z. B. nur Rezeption)“.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Choice> People { get; private set; }

    [ObservableProperty]
    public partial Choice? Person { get; set; }

    public bool ShowsPlainReports => Role.Role == StaffRole.Therapist;

    [ObservableProperty]
    public partial bool PlainReports { get; set; }

    public bool ShowsAmountReports => Role.Role is StaffRole.Manager or StaffRole.Reception;

    [ObservableProperty]
    public partial bool AmountReports { get; set; }

    /// <summary>„Berichte mit Beträgen“ vergeben nur Inhaber und Manager.</summary>
    public bool CanGrant => _context.IsOwnerLevel;

    public bool ShowsAmountHint => !CanGrant;

    /// <summary>Keine Befristung für Inhaber.</summary>
    public bool ShowsUntil => Role.Role != StaffRole.Owner;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExtend))]
    public partial DateOnly? Until { get; set; }

    /// <summary>„Um 30 Tage verlängern“ beim Bearbeiten eines befristeten Zugangs.</summary>
    public bool CanExtend => IsMember && ShowsUntil && Until is not null;

    public bool IsBackoffice => Role.Role == StaffRole.Backoffice;

    public bool CanAllLocations => _context.CanAllLocations;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLocationList))]
    public partial bool AllLocations { get; set; }

    public bool ShowsLocationChoice => !IsBackoffice;

    public bool ShowsLocationList => !AllLocations;

    public IReadOnlyList<CheckOption> Locations { get; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    // Einladen
    [ObservableProperty]
    public partial string InviteName { get; set; }

    [ObservableProperty]
    public partial string InviteEmail { get; set; } = "";

    /// <summary>Namen der Felder für <see cref="FocusRequested"/>: das erste ungültige Feld bekommt nach dem Klick den Fokus.</summary>
    public const string InviteNameField = "InviteNameField";

    public const string InviteEmailField = "InviteEmailField";

    public const string AccountNameField = "AccountNameField";

    public const string UserNameField = "UserNameField";

    public const string PasswordField = "PasswordField";

    public const string NewPasswordField = "NewPasswordField";

    public event Action<string>? FocusRequested;

    /// <summary>Fehler an den Feldern (masken.md, R8); jeder verschwindet mit der nächsten Eingabe im Feld.</summary>
    [ObservableProperty]
    public partial string? InviteNameError { get; private set; }

    [ObservableProperty]
    public partial string? InviteEmailError { get; private set; }

    [ObservableProperty]
    public partial string? AccountNameError { get; private set; }

    [ObservableProperty]
    public partial string? UserNameError { get; private set; }

    [ObservableProperty]
    public partial string? PasswordError { get; private set; }

    [ObservableProperty]
    public partial string? NewPasswordError { get; private set; }

    partial void OnInviteNameChanged(string value) => InviteNameError = null;

    partial void OnInviteEmailChanged(string value) => InviteEmailError = null;

    partial void OnAccountNameChanged(string value) => AccountNameError = null;

    partial void OnUserNameChanged(string value) => UserNameError = null;

    partial void OnPasswordChanged(string value) => PasswordError = null;

    partial void OnNewPasswordChanged(string value) => NewPasswordError = null;

    /// <summary>Nach dem Einladen: „Einladung an … geschickt.“, ohne Mailversand die Bitte, den Link selbst weiterzugeben.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSent))]
    public partial string? SentText { get; private set; }

    public bool HasSent => SentText is not null;

    /// <summary>Warnung statt Erfolg, wenn die Einladung angelegt ist, aber keine Mail hinausging.</summary>
    [ObservableProperty]
    public partial InfoBarSeverity SentSeverity { get; private set; } = InfoBarSeverity.Success;

    /// <summary>Der Einladungslink zum Kopieren.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLink))]
    public partial string? InviteLink { get; private set; }

    public bool HasLink => InviteLink is not null;

    /// <summary>„Link kopiert.“ oder der Weg ohne Zwischenablage.</summary>
    [ObservableProperty]
    public partial string? CopyText { get; private set; }

    // Neuer Anmeldelink (Server), z. B. nach Verlust des Passkeys; nicht für gesperrte Zugänge.
    public bool CanIssueSignInLink => !_context.Standalone && IsMember && _member is { IsActive: true } && _context.MayTakeOver(_member);

    private bool _isSignInLink;

    /// <summary>Unter der Meldung zum Link: wem er gehört und wie lange er gilt.</summary>
    public string SentHint => T(_isSignInLink ? TextKeys.Keys.Person.Access.SignInLinkHint : TextKeys.Keys.Person.Access.TextBlock10.Text);

    public string CopyLinkLabel => T(_isSignInLink ? TextKeys.Keys.Person.Access.SignInLinkCopy : TextKeys.Keys.Person.Access.CopyLinkButton.Content);

    public string LinkFieldName => T(_isSignInLink ? TextKeys.Keys.Person.Access.SignInLinkHeading : TextKeys.Keys.Person.Access.InviteLinkField.AutomationName);

    // Zugang anlegen (Einzelplatz)
    [ObservableProperty]
    public partial string AccountName { get; set; }

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    public partial string Password { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCreated))]
    public partial string? CreatedText { get; private set; }

    public bool HasCreated => CreatedText is not null;

    // Passwort zurücksetzen (Einzelplatz)
    public bool CanResetPassword => _context.Standalone && IsMember && _member is not null && _context.MayTakeOver(_member);

    [ObservableProperty]
    public partial string NewPassword { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResetText))]
    public partial string? ResetText { get; private set; }

    public bool HasResetText => ResetText is not null;

    // Offene Einladung
    public string? InvitationText => _invitation is { } i ? T(TextKeys.Keys.Person.Access.InvitationLine, new { email = i.Email, role = RoleChoice.LabelOf(i.Role, Translator), date = _context.DateText(i.ExpiresAt) }) : null;

    /// <summary>Fehler der API bei Einladen, Anlegen, Zurücksetzen oder Zurückziehen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActionError))]
    public partial string? ActionError { get; private set; }

    public bool HasActionError => ActionError is not null;

    /// <summary>Daten auf dem Server haben sich geändert (eingeladen, angelegt, zurückgezogen); die Liste lädt neu, die Karte bleibt.</summary>
    public event Func<bool, Task>? DataChanged;

    /// <summary>Geänderter Zugang oder ein angefangenes Formular „Person einladen“ bzw. „Zugang anlegen“.</summary>
    public bool HasUnsavedChanges => ShowsFields && State() != _state;

    /// <summary>Im Formular steht etwas, das nur der eigene Knopf abschickt.</summary>
    public bool IsFormFilled => (IsInvite || IsAccount) && State() != _state;

    /// <summary>Speichert den geänderten Zugang; der Fehler der API steht dann in der Karte.</summary>
    /// <summary>Wie viele Einladungen und Anmeldelinks der Person das letzte Speichern zurückgezogen hat.</summary>
    public int RevokedInvitations { get; private set; }

    public async Task<ApiResult<StaffMemberDto>> SaveAsync()
    {
        var (all, ids) = LocationsOf();
        var input = new StaffAccessInput(Role.Role, all, ids, Person?.Id, IsActive, ExpiresOf(), AmountOf(), PlainOf());
        var result = await _context.Api.PutAsync<StaffMemberDto>($"api/staff/{_member!.UserId}", input).ConfigureAwait(true);
        RevokedInvitations = result.Value?.RevokedInvitations ?? 0;
        if (result.Value is { } saved)
        {
            _member = saved;
            _state = State();
            OnPropertyChanged(nameof(CanIssueSignInLink));
            DropSignInLink();
        }

        return result;
    }

    /// <summary>Der Server widerruft offene Anmeldelinks mit dem Speichern; die Karte bietet den alten nicht weiter an.</summary>
    private void DropSignInLink()
    {
        if (!_isSignInLink || InviteLink is null)
        {
            return;
        }

        InviteLink = null;
        CopyText = null;
        SentSeverity = InfoBarSeverity.Warning;
        SentText = T(TextKeys.Keys.Person.Access.SignInLinkRevoked);
    }

    public void Discard() => Apply(_member);

    /// <summary>Die API hat den Zugang abgelehnt: betraf die Änderung die Rolle, steht der Grund auch am Feld.</summary>
    public void Rejected(string reason)
    {
        if (Role.Role != _member?.Role)
        {
            RoleError = reason;
        }
    }

    /// <summary>Die eben gesendete Einladung ist offen; der Link bleibt sichtbar, er wird nur einmal gezeigt.</summary>
    public void ShowInvitation(InvitationDto invitation)
    {
        _invitation = invitation;
        Mode = AccessMode.Invitation;
    }

    /// <summary>„Um 30 Tage verlängern“: ab dem späteren Tag aus Ende und heute; gilt mit dem Speichern.</summary>
    [RelayCommand]
    private void Extend()
    {
        var today = _context.Today;
        Until = (Until is { } until && until > today ? until : today).AddDays(30);
    }

    [RelayCommand]
    private async Task InviteAsync()
    {
        InviteNameError = InviteName.Trim().Length == 0 ? T(TextKeys.Keys.Person.Access.InviteNameError) : null;
        InviteEmailError = InviteEmail.Contains('@', StringComparison.Ordinal) ? null : T(TextKeys.Keys.Person.Access.InviteEmailError);
        if (InviteNameError is not null || InviteEmailError is not null)
        {
            FocusRequested?.Invoke(InviteNameError is not null ? InviteNameField : InviteEmailField);
            return;
        }

        var (all, ids) = LocationsOf();
        var email = InviteEmail.Trim();
        var input = new InvitationInput(email, InviteName.Trim(), Role.Role, all, ids, Person?.Id, ExpiresOf(), AmountOf(), PlainOf());
        var result = await _context.Api.PostAsync<InvitationCreated>("api/staff/invitations", input).ConfigureAwait(true);
        if (result.Value is not { } created)
        {
            ActionError = result.Error ?? T(TextKeys.Keys.Person.Access.ActionError);
            return;
        }

        ActionError = null;
        SentSeverity = created.MailSent ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        SentText = T(created.MailSent ? TextKeys.Keys.Person.Access.SentText : TextKeys.Keys.Person.Access.SentTextNoMail, new { email });
        InviteLink = created.Link;
        CopyText = null;
        ClearForm(() =>
        {
            InviteName = "";
            InviteEmail = "";
        });
        await ReportAsync(true).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task IssueSignInLinkAsync()
    {
        var result = await _context.Api.PostAsync<InvitationCreated>($"api/staff/{_member!.UserId}/sign-in-link", new { }).ConfigureAwait(true);
        if (result.Value is not { } created)
        {
            ActionError = result.Error ?? T(TextKeys.Keys.Person.Access.SignInLinkError);
            return;
        }

        ActionError = null;
        _isSignInLink = true;
        OnPropertyChanged(nameof(SentHint));
        OnPropertyChanged(nameof(CopyLinkLabel));
        OnPropertyChanged(nameof(LinkFieldName));
        SentSeverity = created.MailSent ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        SentText = T(created.MailSent ? TextKeys.Keys.Person.Access.SignInLinkSent : TextKeys.Keys.Person.Access.SignInLinkNoMail,
            new { email = _member.Email });
        InviteLink = created.Link;
        CopyText = null;
    }

    [RelayCommand]
    private async Task CreateAccountAsync()
    {
        AccountNameError = AccountName.Trim().Length == 0 ? T(TextKeys.Keys.Person.Access.AccountNameError) : null;
        UserNameError = UserName.Trim().Length == 0 ? T(TextKeys.Keys.Person.Access.UserNameError) : null;
        PasswordError = Password.Length < 8 ? T(TextKeys.Keys.Person.Access.PasswordError) : null;
        if (AccountNameError is not null || UserNameError is not null || PasswordError is not null)
        {
            FocusRequested?.Invoke(AccountNameError is not null ? AccountNameField : UserNameError is not null ? UserNameField : PasswordField);
            return;
        }

        var (all, ids) = LocationsOf();
        var name = AccountName.Trim();
        var userName = UserName.Trim();
        var input = new StaffAccountInput(userName, name, Password, Role.Role, all, ids, Person?.Id, ExpiresOf(), AmountOf(), PlainOf());
        var result = await _context.Api.PostAsync<StaffMemberDto>("api/staff/accounts", input).ConfigureAwait(true);
        if (result.Value is null)
        {
            ActionError = result.Error ?? T(TextKeys.Keys.Person.Access.ActionError2);
            return;
        }

        ActionError = null;
        CreatedText = T(TextKeys.Keys.Person.Access.CreatedText, new { name, userName });
        ClearForm(() =>
        {
            AccountName = "";
            UserName = "";
            Password = "";
        });
        await ReportAsync(true).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ResetPasswordAsync()
    {
        if (NewPassword.Length < 8)
        {
            NewPasswordError = T(TextKeys.Keys.Person.Access.NewPasswordError);
            FocusRequested?.Invoke(NewPasswordField);
            return;
        }

        var result = await _context.Api.PostAsync<object>($"api/staff/{_member!.UserId}/password", new PasswordReset(NewPassword)).ConfigureAwait(true);
        ActionError = result.Error;
        if (result.Error is null)
        {
            ResetText = T(TextKeys.Keys.Person.Access.ResetText, new { displayName = _member.DisplayName });
            NewPassword = "";
        }
    }

    [RelayCommand]
    private async Task RevokeAsync()
    {
        if (_invitation is not { } invitation || _context.Dialogs is not { } dialogs)
        {
            return;
        }

        var answer = await dialogs.AskAsync(new ConfirmRequest(T(TextKeys.Keys.Person.Access.Text),
            T(TextKeys.Keys.Person.Access.Text2, new { displayName = invitation.DisplayName, email = invitation.Email }), T(TextKeys.Keys.Person.Access.Text3)))
            .ConfigureAwait(true);
        if (!answer.IsConfirmed)
        {
            return;
        }

        var result = await _context.Api.DeleteAsync<object>($"api/staff/invitations/{invitation.Id}").ConfigureAwait(true);
        ActionError = result.Error;
        if (result.Error is null)
        {
            await ReportAsync(false).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void CloseActionError() => ActionError = null;

    /// <summary>Die Ansicht hat den Link in die Zwischenablage gelegt (oder es ging nicht).</summary>
    public void LinkCopied(bool ok) =>
        CopyText = ok ? T(TextKeys.Keys.Person.Access.CopyText) : T(TextKeys.Keys.Person.Access.CopyText2);

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(Role) && !_applying)
        {
            RoleError = null;
            var person = Person?.Id;
            People = PeopleFor(Role.Role);
            _applying = true;
            Person = People.FirstOrDefault(p => p.Id == person) ?? People[0];
            _applying = false;
        }

        if (!_applying && e.PropertyName is { } name && Inputs.Contains(name))
        {
            Changed();
        }
    }

    /// <summary>Personen im Team ohne eigenen Zugang (außer diesem).</summary>
    private IReadOnlyList<Choice> PeopleFor(StaffRole role)
    {
        var linked = _context.Data.Members.Where(m => m.UserId != _member?.UserId && m.EmployeeId is not null).Select(m => m.EmployeeId).ToHashSet();
        return [new Choice(null, role == StaffRole.Therapist ? T(TextKeys.Keys.Person.Access.ChoiceLabel) : T(TextKeys.Keys.Person.Access.ChoiceLabel2)),
            .. _context.Data.Employees.Where(e => !linked.Contains(e.Id)).Select(e => new Choice(e.Id, e.DisplayName))];
    }

    private void Changed()
    {
        if (!_applying)
        {
            _changed();
        }
    }

    /// <summary>Setzt die Felder auf den gespeicherten Zugang (leer: Vorgaben wie im Web, Rezeption und ein einziger Standort angehakt).</summary>
    private void Apply(StaffMemberDto? member)
    {
        _applying = true;
        foreach (var location in Locations)
        {
            location.IsChecked = member is not null ? member.LocationIds.Contains(location.Id) : Locations.Count == 1;
        }

        Role = Roles.First(r => r.Role == (member?.Role ?? StaffRole.Reception));
        People = PeopleFor(Role.Role);
        Person = People.FirstOrDefault(p => p.Id == (member?.EmployeeId ?? _employeeId)) ?? People[0];
        Until = _context.LastDay(member?.ExpiresAt);
        MoreOpen = Until is not null;
        AmountReports = member?.AmountReports ?? false;
        PlainReports = member?.PlainReports ?? true;
        AllLocations = member?.AllLocations ?? false;
        IsActive = member?.IsActive ?? true;
        InviteName = _employeeName;
        InviteEmail = "";
        AccountName = _employeeName;
        UserName = "";
        Password = "";
        RoleError = null;
        _applying = false;
        _state = State();
    }

    /// <summary>Nach dem Absenden: das leere Formular gilt als unverändert.</summary>
    private void ClearForm(Action clear)
    {
        _applying = true;
        clear();
        _applying = false;
        _state = State();
        _changed();
    }

    private async Task ReportAsync(bool keepCard)
    {
        if (DataChanged is { } changed)
        {
            await changed(keepCard).ConfigureAwait(true);
        }
    }

    /// <summary>Das Backoffice arbeitet für alle Standorte; der Server verlangt es (<c>locationsOf</c> im Web).</summary>
    private (bool All, IReadOnlyList<Guid> Ids) LocationsOf() =>
        Role.Role == StaffRole.Backoffice ? (true, []) : (AllLocations, [.. Locations.Where(l => l.IsChecked).Select(l => l.Id)]);

    /// <summary>„Berichte mit Beträgen“ gilt nur für Standortleitung und Rezeption (<c>amountReportsOf</c>).</summary>
    private bool AmountOf() => AmountReports && ShowsAmountReports;

    /// <summary>„Auswertungen ohne Beträge“ lässt sich nur bei Therapeut:in abschalten (<c>plainReportsOf</c>).</summary>
    private bool PlainOf() => !ShowsPlainReports || PlainReports;

    private DateTimeOffset? ExpiresOf() => Role.Role == StaffRole.Owner ? null : _context.ExpiresAt(Until);

    private string State() => JsonSerializer.Serialize(new
    {
        Role = Role.Role,
        Person = Person?.Id,
        Until,
        AmountReports,
        PlainReports,
        AllLocations,
        IsActive,
        InviteName,
        InviteEmail,
        AccountName,
        UserName,
        Password,
        Locations = Locations.Where(l => l.IsChecked).Select(l => l.Id).ToList(),
    }, ApiJson.Options);
}
