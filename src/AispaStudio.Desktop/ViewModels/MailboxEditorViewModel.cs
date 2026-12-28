using System.ComponentModel;
using AispaStudio.Contracts;
using AispaStudio.Desktop.Localization;
using AispaStudio.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>
/// Das Formular eines Postfachs in der Seitenleiste (T-445, Paket 5g). „Abrufen und senden“ ein oder aus gehört nicht dazu: den Schalter der Zeile speichert die API sofort.
/// Das Passwort bzw. Client-Geheimnis wird nur geschrieben, nie angezeigt; leer heißt „unverändert“.
/// </summary>
public sealed partial class MailboxEditorViewModel : LocalizedViewModel
{
    public const string NameField = "NameField";

    private static readonly string[] Inputs =
    [
        nameof(Name), nameof(SelectedLocation), nameof(Kind), nameof(Address), nameof(Host), nameof(Port), nameof(Security), nameof(UserName), nameof(Folder), nameof(ProcessedFolder),
        nameof(DirectoryTenantId), nameof(ClientId), nameof(Secret), nameof(SendReplies), nameof(SmtpHost), nameof(SmtpPort), nameof(SmtpSecurity), nameof(SaveSentCopy),
        nameof(SentFolder), nameof(Recognition), nameof(SelectedModel),
    ];

    private SpaMailboxDto? _box;
    private string _saved = "";
    private bool _applying;

    // Im Einzelplatz ist ab Werk kein gemeinsamer Versand eingerichtet: ein neues Postfach sendet dort selbst.
    private readonly bool _standalone;

    public MailboxEditorViewModel(ITranslator? translator = null, bool standalone = false)
        : base(translator, nameof(SecretLabel), nameof(SecretHelp), nameof(RepliesHint))
    {
        _standalone = standalone;
        MailboxKinds = MailboxKindOption.For(Translator);
        SecurityOptions = SecurityOption.For(Translator);
        Models =
        [
            new(PatternModel.Default, T(TextKeys.Keys.Intake.Model.Default)),
            new(PatternModel.Claude, "Claude"),
            new(PatternModel.Local, T(TextKeys.Keys.Intake.Model.Local)),
        ];
        Kind = MailboxKinds[0];
        Security = SecurityOptions[0];
        SmtpSecurity = SecurityOptions[1];
        SelectedModel = Models[0];
    }

    public IReadOnlyList<MailboxKindOption> MailboxKinds { get; }

    public IReadOnlyList<SecurityOption> SecurityOptions { get; }

    public IReadOnlyList<PatternModelOption> Models { get; }

    /// <summary>Stand des gespeicherten Postfachs zum Formular; bei einem neuen keiner.</summary>
    [ObservableProperty]
    public partial MailboxRowViewModel? Row { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<MailProviderDto> Providers { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProviderNote), nameof(HasProviderNote))]
    public partial MailProviderDto? SelectedProvider { get; set; }

    public string? ProviderNote => SelectedProvider?.Note;

    public bool HasProviderNote => !string.IsNullOrEmpty(ProviderNote);

    /// <summary>„Weitere Angaben“ (Ordner); beim Öffnen auf, wenn dort etwas Abweichendes steht.</summary>
    [ObservableProperty]
    public partial bool MoreOpen { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<MailboxLocationOption> LocationOptions { get; private set; } = [];

    [ObservableProperty]
    public partial MailboxLocationOption? SelectedLocation { get; set; }

    [ObservableProperty]
    public partial MailboxKindOption Kind { get; set; }

    [ObservableProperty]
    public partial string Address { get; set; } = "";

    [ObservableProperty]
    public partial string Host { get; set; } = "";

    [ObservableProperty]
    public partial decimal? Port { get; set; } = 993;

    [ObservableProperty]
    public partial SecurityOption Security { get; set; }

    [ObservableProperty]
    public partial string UserName { get; set; } = "";

    [ObservableProperty]
    public partial string Folder { get; set; } = "";

    [ObservableProperty]
    public partial string ProcessedFolder { get; set; } = "";

    [ObservableProperty]
    public partial string DirectoryTenantId { get; set; } = "";

    [ObservableProperty]
    public partial string ClientId { get; set; } = "";

    [ObservableProperty]
    public partial string Secret { get; set; } = "";

    [ObservableProperty]
    public partial bool SendReplies { get; set; }

    [ObservableProperty]
    public partial string SmtpHost { get; set; } = "";

    [ObservableProperty]
    public partial decimal? SmtpPort { get; set; } = 587;

    [ObservableProperty]
    public partial SecurityOption SmtpSecurity { get; set; }

    [ObservableProperty]
    public partial bool SaveSentCopy { get; set; } = true;

    [ObservableProperty]
    public partial string SentFolder { get; set; } = "";

    [ObservableProperty]
    public partial PatternRecognition Recognition { get; set; } = PatternRecognition.RulesAndAi;

    [ObservableProperty]
    public partial PatternModelOption SelectedModel { get; set; }

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    [ObservableProperty]
    public partial string? AddressError { get; private set; }

    [ObservableProperty]
    public partial string? LocationError { get; private set; }

    [ObservableProperty]
    public partial string? HostError { get; private set; }

    [ObservableProperty]
    public partial string? PortError { get; private set; }

    [ObservableProperty]
    public partial string? UserNameError { get; private set; }

    [ObservableProperty]
    public partial string? SecretError { get; private set; }

    [ObservableProperty]
    public partial string? SmtpHostError { get; private set; }

    [ObservableProperty]
    public partial string? SmtpPortError { get; private set; }

    [ObservableProperty]
    public partial string? SentFolderError { get; private set; }

    [ObservableProperty]
    public partial string? DirectoryTenantError { get; private set; }

    [ObservableProperty]
    public partial string? ClientIdError { get; private set; }

    [ObservableProperty]
    public partial string? FocusTarget { get; set; }

    // Ein Optionsfeld wird nur durch die Wahl eines anderen abgewählt; „false“ ändert deshalb nichts.
    public bool IsImap
    {
        get => Kind.Value == MailboxKind.Imap;
        set
        {
            if (value)
            {
                Kind = MailboxKinds[0];
            }
        }
    }

    public bool IsGraph
    {
        get => Kind.Value == MailboxKind.Graph;
        set
        {
            if (value)
            {
                Kind = MailboxKinds[1];
            }
        }
    }

    public bool RecognizesNothing
    {
        get => Recognition == PatternRecognition.Off;
        set => Recognize(value, PatternRecognition.Off);
    }

    public bool RecognizesByRules
    {
        get => Recognition == PatternRecognition.RulesOnly;
        set => Recognize(value, PatternRecognition.RulesOnly);
    }

    public bool RecognizesByAi
    {
        get => Recognition == PatternRecognition.RulesAndAi;
        set => Recognize(value, PatternRecognition.RulesAndAi);
    }

    public string SecretLabel => IsImap ? T(TextKeys.Keys.Intake.Secret.Password) : T(TextKeys.Keys.Intake.Secret.ClientSecret);

    public string SecretHelp => SecretRequired ? "" : T(TextKeys.Keys.Intake.View.SecretKept);

    /// <summary>Wie die API: Pflicht, solange für diese Art keines gespeichert ist.</summary>
    public bool SecretRequired => !(_box is { HasSecret: true } box && box.Kind == Kind.Value);

    public bool ShowSmtp => SendReplies && IsImap;

    public bool ShowSentFolder => ShowSmtp && SaveSentCopy;

    public string RepliesHint => !SendReplies
        ? T(_standalone ? TextKeys.Keys.Intake.Standalone.RepliesHint : TextKeys.Keys.Intake.View.RepliesHint)
        : IsImap
            ? T(TextKeys.Keys.Intake.View.RepliesHint2)
            : T(TextKeys.Keys.Intake.View.RepliesHint3);

    public bool HasUnsavedChanges => Signature() != _saved;

    /// <summary>Beim Verlassen der Adresse: ein leerer Benutzername eines IMAP-Postfachs ist meist die Adresse.</summary>
    public void FillUserName()
    {
        if (IsImap && string.IsNullOrWhiteSpace(UserName))
        {
            UserName = Address.Trim();
        }
    }

    [RelayCommand]
    private static void OpenMicrosoftHelp() => HelpContent.Open("stammdaten-postfach-microsoft-365");

    /// <summary>Setzt die Felder auf ein gespeichertes Postfach oder, ohne, auf die leere Vorgabe.</summary>
    public void Apply(SpaMailboxDto? box, IReadOnlyList<LocationDto> locations)
    {
        _applying = true;
        _box = box;
        Name = box?.Name ?? "";
        LocationOptions = Options(box?.LocationId, locations);
        SelectedLocation = LocationOptions.First(o => o.Id == box?.LocationId);
        Kind = MailboxKinds.First(k => k.Value == (box?.Kind ?? MailboxKind.Imap));
        SelectedProvider = ProviderFor(box);
        Address = box?.Address ?? "";
        Host = box?.Host ?? "";
        Port = box?.Port ?? 993;
        Security = SecurityOptions.First(s => s.Value == (box?.Security ?? MailboxSecurity.SslOnConnect));
        UserName = box?.UserName ?? "";
        Folder = box?.Folder ?? "";
        ProcessedFolder = box?.ProcessedFolder ?? "";
        DirectoryTenantId = box?.DirectoryTenantId ?? "";
        ClientId = box?.ClientId ?? "";
        Secret = "";
        SendReplies = box?.SendReplies ?? _standalone;
        SmtpHost = box?.SmtpHost ?? "";
        SmtpPort = box?.SmtpPort ?? 587;
        SmtpSecurity = SecurityOptions.First(s => s.Value == (box?.SmtpSecurity ?? MailboxSecurity.StartTls));
        SaveSentCopy = box?.SaveSentCopy ?? true;
        SentFolder = box?.SentFolder ?? "";
        Recognition = box?.PatternRecognition ?? PatternRecognition.RulesAndAi;
        SelectedModel = Models.First(m => m.Value == (box?.PatternModel ?? PatternModel.Default));
        MoreOpen = ProcessedFolder.Length > 0 || (Folder.Length > 0 && !Folder.Equals("INBOX", StringComparison.OrdinalIgnoreCase));
        _applying = false;
        _saved = Signature();
        ClearFieldErrors();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Was gespeichert würde; leere Felder heißen „keine Angabe“, ein leeres Geheimnis „unverändert“.</summary>
    public SpaMailboxInput Input(bool enabled) => new(
        Kind.Value, Address.Trim(), enabled, Text(Host), Whole(Port), Security.Value, Text(UserName), Text(Folder), Text(ProcessedFolder), Text(DirectoryTenantId), Text(ClientId),
        Secret.Length == 0 ? null : Secret, SendReplies, Text(SmtpHost), Whole(SmtpPort), SmtpSecurity.Value, SaveSentCopy, Text(SentFolder),
        Name.Trim(), SelectedLocation is { } location ? location.Id : _box?.LocationId, Recognition, SelectedModel.Value);

    /// <summary>Fehler der API am Feld; der Fokus geht ins erste davon (masken.md R8).</summary>
    public void ShowFieldErrors(IReadOnlyDictionary<string, string>? errors)
    {
        string? Of(string key) => errors?.GetValueOrDefault(key);

        NameError = Of("name");
        LocationError = Of("locationId");
        AddressError = Of("address");
        HostError = Of("host");
        PortError = Of("port");
        UserNameError = Of("userName");
        SecretError = Of("secret");
        DirectoryTenantError = Of("directoryTenantId");
        ClientIdError = Of("clientId");
        SmtpHostError = Of("smtpHost");
        SmtpPortError = Of("smtpPort");
        SentFolderError = Of("sentFolder");
        FocusTarget = new (string? Error, string Field)[]
        {
            (NameError, NameField), (LocationError, "LocationField"), (AddressError, "AddressField"), (HostError, "HostField"), (PortError, "PortField"),
            (UserNameError, "UserNameField"), (SecretError, "SecretField"), (DirectoryTenantError, "DirectoryTenantField"), (ClientIdError, "ClientIdField"),
            (SmtpHostError, "SmtpHostField"), (SmtpPortError, "SmtpPortField"), (SentFolderError, "SentFolderField"),
        }.FirstOrDefault(e => e.Error is not null).Field;
    }

    public void ClearFieldErrors() => ShowFieldErrors(null);

    partial void OnSelectedProviderChanged(MailProviderDto? value)
    {
        // Der erste Eintrag ist der eigene Server ohne Werte: er ändert nichts.
        if (_applying || value is null || (Providers.Count > 0 && ReferenceEquals(value, Providers[0])))
        {
            return;
        }

        Kind = MailboxKinds.First(k => k.Value == value.Kind);
        Host = value.ImapHost ?? Host;
        Port = value.ImapPort ?? Port;
        Security = value.ImapSecurity is { } security ? SecurityOptions.First(s => s.Value == security) : Security;
        SmtpHost = value.SmtpHost ?? SmtpHost;
        SmtpPort = value.SmtpPort ?? SmtpPort;
        SmtpSecurity = value.SmtpSecurity is { } smtp ? SecurityOptions.First(s => s.Value == smtp) : SmtpSecurity;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_applying || e.PropertyName is not { } name || !Inputs.Contains(name))
        {
            return;
        }

        switch (name)
        {
            case nameof(Name): NameError = null; break;
            case nameof(Address): AddressError = null; break;
            case nameof(SelectedLocation): LocationError = null; break;
            case nameof(Host): HostError = null; break;
            case nameof(Port): PortError = null; break;
            case nameof(UserName): UserNameError = null; break;
            case nameof(Secret): SecretError = null; break;
            case nameof(SmtpHost): SmtpHostError = null; break;
            case nameof(SmtpPort): SmtpPortError = null; break;
            case nameof(SentFolder): SentFolderError = null; break;
            case nameof(DirectoryTenantId): DirectoryTenantError = null; break;
            case nameof(ClientId): ClientIdError = null; break;
        }

        if (name == nameof(Kind))
        {
            // Ein eingetipptes Geheimnis gehört zur Art; ein gespeichertes gilt nur für dieselbe.
            Secret = "";
            Raise(nameof(IsImap), nameof(IsGraph), nameof(SecretLabel), nameof(SecretHelp), nameof(SecretRequired));
            if (SelectedProvider is { } provider && provider.Kind != Kind.Value)
            {
                SelectedProvider = Kind.Value == MailboxKind.Graph ? Providers.FirstOrDefault(p => p.Kind == MailboxKind.Graph) : DefaultProvider;
            }
        }

        if (name is nameof(Kind) or nameof(SendReplies) or nameof(SaveSentCopy))
        {
            Raise(nameof(ShowSmtp), nameof(ShowSentFolder), nameof(RepliesHint));
        }

        if (name == nameof(Recognition))
        {
            Raise(nameof(RecognizesNothing), nameof(RecognizesByRules), nameof(RecognizesByAi));
        }

        OnPropertyChanged(nameof(HasUnsavedChanges));
    }

    private MailProviderDto? DefaultProvider => Providers.Count > 0 ? Providers[0] : null;

    // Der Anbieter wird nicht gespeichert: aus Art und IMAP-Server ableiten, sonst der erste Eintrag („Eigener Server“).
    private MailProviderDto? ProviderFor(SpaMailboxDto? box) =>
        (box is null ? null : Providers.FirstOrDefault(p => p.Kind == box.Kind && (box.Kind == MailboxKind.Graph || string.Equals(p.ImapHost, box.Host, StringComparison.OrdinalIgnoreCase))))
        ?? DefaultProvider;

    private void Raise(params string[] names)
    {
        foreach (var name in names)
        {
            OnPropertyChanged(name);
        }
    }

    private void Recognize(bool selected, PatternRecognition value)
    {
        if (selected)
        {
            Recognition = value;
        }
    }

    // Ein gespeicherter Standort, den die Liste nicht kennt, bleibt wählbar, damit Speichern ihn nicht still entfernt.
    private List<MailboxLocationOption> Options(Guid? saved, IReadOnlyList<LocationDto> locations)
    {
        List<MailboxLocationOption> options = [new(null, T(TextKeys.Keys.Intake.Location.All)), .. locations.Select(l => new MailboxLocationOption(l.Id, l.Name))];
        if (saved is { } id && options.All(o => o.Id != id))
        {
            options.Add(new(id, T(TextKeys.Keys.Intake.Location.Unknown)));
        }

        return options;
    }

    private string Signature() => string.Join('\u001f', Name, SelectedLocation?.Id, Kind.Value, Address, Host, Port, Security.Value, UserName, Folder, ProcessedFolder,
        DirectoryTenantId, ClientId, Secret, SendReplies, SmtpHost, SmtpPort, SmtpSecurity.Value, SaveSentCopy, SentFolder, Recognition, SelectedModel.Value);

    private static string? Text(string value) => value.Trim().Length == 0 ? null : value.Trim();

    private static int Whole(decimal? value) => (int)(value ?? 0);
}
