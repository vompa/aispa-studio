using System.Windows.Input;
using AispaStudio.Desktop.Controls;
using AispaStudio.Desktop.Localization;

namespace AispaStudio.Desktop.ViewModels;

/// <summary>Wie schwer eine Meldung ist; je Stufe eine Gruppe in der Seitenleiste „Meldungen“ (aufsteigend: Hinweis, Warnung, Fehler).</summary>
public enum MessageSeverity
{
    Notice,
    Warning,
    Error,
}

/// <summary>Woher eine Meldung kommt; bestimmt Pille, Hilfethema und die eine Aktion.</summary>
public enum MessageKind
{
    Error,
    Break,
    Stock,
    RoomCare,
    DayStart,
    RoomsBelowMinimum,
    Reminder,
    Absence,
    Posted,
    Closure,

    /// <summary>Kalender-Abo (ADR 0075): Änderung nach dem Abruf, Fehler beim Abruf, Erinnerung im November, „Falsch gemeldet“.</summary>
    Subscription,

    /// <summary>Vormerkung aus dem Posteingang, auf die der Gast nicht geantwortet hat (ADR 0083).</summary>
    Hold,

    /// <summary>Raumsperre (ADR 0076) mit offenen Terminen im gesperrten Raum.</summary>
    RoomClosure,

    /// <summary>Fälliger Folgetermin aus einem Mitarbeitergespräch (R05 Slice 110); nennt keinen Inhalt der Personalakte.</summary>
    HrFollowUp,

    /// <summary>Zertifikat in der Erinnerungsfrist oder abgelaufen (R05 Slice 117).</summary>
    Certificate,

    /// <summary>Lageraufgabe für die Person mit der Zuständigkeit Lager (R05 Slice 117).</summary>
    StockDuty,

    /// <summary>Der Gast hat die Absage bekommen, das Zurücknehmen ist gescheitert, ein Ersatztermin fehlt (T-156); nicht ausblendbar.</summary>
    FailedRestore,

    /// <summary>Nachrichten des Posteingangs, die auf die KI warten.</summary>
    InboxAwaitingAi,

    /// <summary>Offene Anfrage mit Absage oder Wunsch für heute oder morgen.</summary>
    InboxUrgent,

    /// <summary>Abruf oder Versand eines Postfachs scheitert, oder es kommt lange keine Mail (T-445).</summary>
    Mailbox,

    /// <summary>Eine WhatsApp-Verbindung ist gestört (T-463).</summary>
    WhatsApp,

    /// <summary>Online gebuchter Termin ohne Karte oder Anzahlung nach Ablauf der Frist; ohne Mailversand storniert ihn der Server nicht (T-467).</summary>
    Unsecured,

    /// <summary>„Jetzt zu tun“: Bereitstellen oder Raumpflege, versäumt (Warnung) oder gleich fällig (Hinweis); eigene Gruppe ganz oben.</summary>
    NowDue,
}

public enum MessageSubjectKind
{
    Person,
    Room,
    Material,
}

/// <summary>Wen oder was eine Meldung betrifft: eine Person, ein Raum oder ein Material; Spaltenköpfe und Filter erkennen sie an der Id.</summary>
public sealed record MessageSubject(MessageSubjectKind Kind, Guid Id, string Name)
{
    public string Icon => Kind switch
    {
        MessageSubjectKind.Person => Icons.User,
        MessageSubjectKind.Room => Icons.Door,
        _ => Icons.Archive,
    };
}

/// <summary>
/// Eine Meldung der Seitenleiste „Meldungen“ (docs/gestaltung/meldungen.md, Schritt 16): Titel, Kurztext, die eine passende Aktion (selten eine zweite) und „Ausblenden“.
/// <see cref="Key"/> erkennt dieselbe Meldung wieder (Quelle plus Betroffener), <see cref="Trigger"/> den Auslöser: „Ausblenden“ blendet sie nur aus,
/// bis sich der Auslöser ändert (z. B. Raumpflege von offen auf überfällig).
/// </summary>
public sealed class MessageItem
{
    public required string Key { get; init; }

    public string Trigger { get; init; } = "";

    public required MessageKind Kind { get; init; }

    public required MessageSeverity Severity { get; init; }

    public required string Title { get; init; }

    public required string Text { get; init; }

    /// <summary>Kurzfassung für den Hinweis am Spaltenkopf, z. B. „Raumpflege überfällig“.</summary>
    public string ShortText { get; init; } = "";

    /// <summary>Weitere Zeilen für die Detailansicht, z. B. die Materialien unter der Mindestmenge.</summary>
    public IReadOnlyList<string> Lines { get; init; } = [];

    public IReadOnlyList<MessageSubject> Subjects { get; init; } = [];

    /// <summary>Wann der Auslöser eintrat (z. B. Ende der Pflegezeit); sonst, wann die App die Meldung zum ersten Mal sah.</summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>„seit 11:10“.</summary>
    public string? SinceText { get; init; }

    /// <summary>Hilfethema und Abschnitt zur Meldungsart für „Was tun?“ ohne KI.</summary>
    public (string Topic, string? Section)? Help { get; init; }

    public string? ActionLabel { get; init; }

    public ICommand? ActionCommand { get; init; }

    /// <summary>Zweite, leisere Aktion, z. B. „Kein Ersatz gewünscht“ (T-180).</summary>
    public string? SecondaryActionLabel { get; init; }

    public ICommand? SecondaryActionCommand { get; init; }

    public ICommand? DismissCommand { get; init; }

    /// <summary>Kästchen „Erledigt“ (nur „Jetzt zu tun“ und nur mit dem Recht zum Abhaken).</summary>
    public ICommand? CheckCommand { get; init; }

    /// <summary>Name des Kästchens für Screenreader.</summary>
    public string? CheckName { get; init; }

    public bool CanCheck => CheckCommand is not null && !IsDone;

    /// <summary>Zählt am Knopf „Meldungen“ mit; gleich Fälliges und versäumte Raumpflege (schon als „Raumpflege überfällig“ gezählt) nicht.</summary>
    public bool Counts { get; init; } = true;

    /// <summary>Klick auf die Karte: die Detailansicht.</summary>
    public ICommand? OpenCommand { get; init; }

    /// <summary>Wurde während der Sitzung erledigt; steht blass in der Gruppe „Erledigt“.</summary>
    public bool IsDone { get; init; }

    public string? DoneText { get; init; }

    public bool HasAction => ActionLabel is not null && ActionCommand is not null;

    public bool HasSecondaryAction => SecondaryActionLabel is not null && SecondaryActionCommand is not null;

    /// <summary>„Ausblenden“ steht nur, wenn sich die Meldung ausblenden lässt (nicht bei „Ersatztermin fehlt“).</summary>
    public bool CanDismiss => DismissCommand is not null;

    public bool IsError => Severity == MessageSeverity.Error && !IsDone;

    public bool IsWarning => Severity == MessageSeverity.Warning && !IsDone;

    public bool IsNotice => Severity == MessageSeverity.Notice && !IsDone;

    /// <summary>Was der Screenreader für den Kopf der Karte liest: Titel und Text.</summary>
    public string AccessibleName => $"{Title}. {Text}";

    public double CardOpacity => IsDone ? 0.6 : 1;

    /// <summary>Die Zeile mit der Uhrzeit steht nur, wenn es eine gibt („Jetzt zu tun“ trägt die Uhrzeit im Titel).</summary>
    public bool ShowSince => !IsDone && SinceText is not null;

    public string Icon => IsDone ? Icons.CheckCircle : Severity switch
    {
        MessageSeverity.Error => Icons.ErrorCircle,
        MessageSeverity.Warning => Icons.Warning,
        _ => Icons.Info,
    };

    /// <summary>Die Pille rechts oben steht nur da, wenn sie etwas anderes sagt als der Titel („Pause“ unter dem Titel „Pause“ nicht; Durchsicht, Befund 17a).</summary>
    public bool ShowKind => !string.Equals(KindText, Title, StringComparison.OrdinalIgnoreCase);

    public ITranslator Texts { get; init; } = Translations.German;

    /// <summary>Text der Pille rechts oben.</summary>
    public string KindText => Texts.Translate(IsDone ? TextKeys.Keys.Messages.Kind.Done : KindKey);

    private string KindKey => Kind switch
    {
        MessageKind.Error => TextKeys.Keys.Messages.Kind.Error,
        MessageKind.Break => TextKeys.Keys.Messages.Kind.Break,
        MessageKind.Stock => TextKeys.Keys.Messages.Kind.Stock,
        MessageKind.RoomCare => TextKeys.Keys.Messages.Kind.RoomCare,
        MessageKind.DayStart => TextKeys.Keys.Messages.Kind.DayStart,
        MessageKind.RoomsBelowMinimum => TextKeys.Keys.Messages.Kind.RoomsBelowMinimum,
        MessageKind.Reminder => TextKeys.Keys.Messages.Kind.Reminder,
        MessageKind.Absence => TextKeys.Keys.Messages.Kind.Absence,
        MessageKind.Subscription => TextKeys.Keys.Messages.Kind.Subscription,
        MessageKind.Closure => TextKeys.Keys.Messages.Kind.Closure,
        MessageKind.RoomClosure => TextKeys.Keys.Messages.Kind.RoomClosure,
        MessageKind.Hold => TextKeys.Keys.Messages.Kind.Hold,
        MessageKind.HrFollowUp => TextKeys.Keys.Messages.Kind.HrFollowUp,
        MessageKind.Certificate => TextKeys.Keys.Messages.Kind.Certificate,
        MessageKind.StockDuty => TextKeys.Keys.Messages.Kind.StockDuty,
        MessageKind.FailedRestore => TextKeys.Keys.Messages.Kind.FailedRestore,
        MessageKind.InboxAwaitingAi or MessageKind.InboxUrgent => TextKeys.Keys.Messages.Kind.Inbox,
        MessageKind.Mailbox => TextKeys.Keys.Messages.Kind.Mailbox,
        MessageKind.WhatsApp => TextKeys.Keys.Messages.Kind.WhatsApp,
        MessageKind.Unsecured => TextKeys.Keys.Messages.Kind.Unsecured,
        MessageKind.NowDue => Severity == MessageSeverity.Warning ? TextKeys.Keys.Messages.Kind.NowDueMissed : TextKeys.Keys.Messages.Kind.NowDueSoon,
        _ => TextKeys.Keys.Messages.Kind.Notice,
    };

    /// <summary>Dieselbe Meldung als erledigt: ohne Aktion, blass, mit der Uhrzeit der Erledigung.</summary>
    public MessageItem AsDone(string doneText) => new()
    {
        Key = Key,
        Trigger = Trigger,
        Kind = Kind,
        Severity = Severity,
        Title = Title,
        Text = Text,
        ShortText = ShortText,
        Lines = Lines,
        Subjects = Subjects,
        Since = Since,
        SinceText = SinceText,
        Help = Help,
        OpenCommand = OpenCommand,
        IsDone = true,
        DoneText = doneText,
    };
}

/// <summary>Eine Gruppe der Seitenleiste: Zwischentitel mit Zähler, darunter die Karten.</summary>
public sealed record MessageGroup(string Title, IReadOnlyList<MessageItem> Items)
{
    public int Count => Items.Count;
}
