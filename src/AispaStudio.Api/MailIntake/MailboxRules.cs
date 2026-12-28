using System.Net.Sockets;
using System.Security.Cryptography;
using AispaStudio.Contracts;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;

namespace AispaStudio.Api.MailIntake;

/// <summary>Ab wann ein Postfach auffällig still ist: länger ohne Mail als das Dreifache des größten Abstands, mindestens drei Tage.</summary>
internal static class MailboxSilence
{
    public const int WindowDays = 30;
    private const int MinimumMails = 5;
    private static readonly TimeSpan MinimumSilence = TimeSpan.FromDays(3);

    /// <summary>
    /// Die letzte Mail, wenn es seither zu lange still ist; sonst null. Der übliche Abstand kommt aus den <see cref="WindowDays"/> Tagen vor
    /// der letzten Mail, damit der Hinweis bleibt, bis wieder eine kommt. Gezählt wird die Stille frühestens ab dem Einschalten.
    /// </summary>
    public static DateTimeOffset? QuietSince(IEnumerable<DateTimeOffset> received, DateTimeOffset now, DateTimeOffset? enabledAt = null)
    {
        var all = received.Order().ToList();
        var times = all.Where(t => t > all[^1].AddDays(-WindowDays)).ToList();
        if (times.Count < MinimumMails)
        {
            return null;
        }

        var longest = times.Zip(times.Skip(1), (earlier, later) => later - earlier).Max();
        var limit = longest * 3 > MinimumSilence ? longest * 3 : MinimumSilence;
        var silentFrom = enabledAt > times[^1] ? enabledAt.Value : times[^1];
        return now - silentFrom > limit ? times[^1] : null;
    }
}

/// <summary>Fehler, bei dem schon feststeht, in welchem Prüfschritt er auftrat.</summary>
internal sealed class MailboxStepException(MailboxCheckStep step, string message) : Exception(message)
{
    public MailboxCheckStep Step { get; } = step;
}

/// <summary>Wann ein Postfach als „wird nicht abgerufen“ gilt; für das Spa und die Betreiber-Übersicht gleich.</summary>
internal static class MailboxHealth
{
    public const int FailuresBeforeAlert = 2;

    // Ein einzelner Aussetzer zählt nicht; eine abgelehnte Anmeldung heilt nicht von selbst und zählt sofort.
    public static bool ReceiveFailed(SpaMailbox box, DateTimeOffset now, TimeSpan grace) =>
        box.LastError is not null
        && (box.SignInRejected
            || (box.ConsecutiveFailures >= FailuresBeforeAlert && now - new[] { box.LastSuccessAt, box.EnabledAt, box.UpdatedAt }.Max() > grace));

    /// <summary>
    /// Eingeschaltet, aber seit <paramref name="limit"/> gar nicht abgerufen: Der Takt steht, ein Fehler am Postfach ist das nicht.
    /// Vor dem Serverstart (<paramref name="startedAt"/>) konnte niemand abrufen; diese Zeit zählt nicht.
    /// </summary>
    public static bool Stalled(SpaMailbox box, DateTimeOffset now, TimeSpan limit, DateTimeOffset startedAt) =>
        box.Enabled && now - new[] { box.LastCheckedAt, box.EnabledAt, box.UpdatedAt, startedAt }.Max() > limit;
}

/// <summary>
/// Kennzeichnet eine Ausnahme, deren Meldung ein eigener deutscher Satz ist und gezeigt werden darf. Der Typ bleibt, damit
/// bestehende Fänger (z. B. <see cref="InvalidOperationException"/>) sie weiter erkennen.
/// </summary>
internal static class OwnSentence
{
    private const string Key = "AispaStudio.OwnSentence";

    public static TException Marked<TException>(TException ex)
        where TException : Exception
    {
        ex.Data[Key] = true;
        return ex;
    }

    public static bool Has(Exception ex) => ex.Data.Contains(Key);
}

/// <summary>
/// Zu welchem Prüfschritt ein Fehler gehört und was man dagegen tun kann. Nur eigene Sätze werden gezeigt, unbekannte Fehler
/// bekommen einen festen Satz; der Wortlaut gehört ins Log.
/// </summary>
internal static class MailboxErrors
{
    private const string Rejected = "Zugangsdaten prüfen und speichern; manche Anbieter verlangen ein App-Passwort.";
    private const string Unreachable = "Server und Port prüfen, auch die Verschlüsselung.";
    private const string UnreadablePassword = "Das gespeicherte Passwort lässt sich nicht lesen. Geben Sie es neu ein.";

    public static (MailboxCheckStep Step, string Message) Describe(Exception ex) => ex switch
    {
        MailboxStepException step => (step.Step, step.Message),
        AuthenticationException => (MailboxCheckStep.SignIn, $"Die Anmeldung wurde abgelehnt. {Rejected}"),
        FolderNotFoundException folder =>
            (MailboxCheckStep.Folder, $"Den Ordner „{folder.FolderName}“ gibt es im Postfach nicht. Ordner im Postfach anlegen oder das Feld leeren."),
        CryptographicException => (MailboxCheckStep.SignIn, UnreadablePassword),
        _ when IsConnection(ex) => (MailboxCheckStep.Server, $"Der Server ist nicht erreichbar. {Unreachable}"),
        ImapCommandException => (MailboxCheckStep.Server, "Der Server hat den Abruf abgelehnt. Postfach und Ordner prüfen."),
        _ when OwnSentence.Has(ex) => (MailboxCheckStep.Server, ex.Message),
        _ => (MailboxCheckStep.Server, "Unerwarteter Fehler beim Abruf. Bitte den Betreiber verständigen."),
    };

    public static string DescribeSend(Exception ex) => ex switch
    {
        MailboxStepException step => step.Message,
        AuthenticationException => $"Die Anmeldung zum Versand wurde abgelehnt. {Rejected}",
        CryptographicException => UnreadablePassword,
        _ when IsConnection(ex) => $"Der Versandserver ist nicht erreichbar. {Unreachable}",
        SmtpCommandException => "Der Versandserver hat die Mail abgelehnt. Absenderadresse und Postfach prüfen.",
        _ when OwnSentence.Has(ex) => ex.Message,
        _ => "Unerwarteter Fehler beim Versand. Bitte den Betreiber verständigen.",
    };

    private static bool IsConnection(Exception ex) => ex is SocketException or SslHandshakeException or IOException
        or ImapProtocolException or SmtpProtocolException or NotSupportedException or HttpRequestException { StatusCode: null };
}
