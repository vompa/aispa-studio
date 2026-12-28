using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake;

/// <summary>Serverdaten gängiger Anbieter laut deren Hilfeseiten (abgerufen am 24.12.2026); nur bestätigte Einträge.</summary>
internal static class MailProviders
{
    private const string EnableImap = "Schalten Sie zuerst beim Anbieter den Zugriff über IMAP ein.";

    public static IReadOnlyList<MailProviderDto> All { get; } =
    [
        new("Eigener Server", MailboxKind.Imap, null, null, null, null, null, null, null),
        new("Microsoft 365", MailboxKind.Graph, null, null, null, null, null, null,
            "Ein Passwort reicht nicht: Registrieren Sie in Microsoft Entra eine App mit Zugriff auf das Postfach."),
        Imap("Gmail", "imap.gmail.com", "smtp.gmail.com", 465, MailboxSecurity.SslOnConnect,
            "Sie brauchen ein App-Passwort; dafür muss die Bestätigung in zwei Schritten eingeschaltet sein."),
        Imap("GMX", "imap.gmx.net", "mail.gmx.net", 587, MailboxSecurity.StartTls, EnableImap),
        Imap("WEB.DE", "imap.web.de", "smtp.web.de", 587, MailboxSecurity.StartTls, EnableImap),
        Imap("IONOS", "imap.ionos.de", "smtp.ionos.de", 465, MailboxSecurity.SslOnConnect, null),
        Imap("Hetzner Webhosting", "mail.your-server.de", "mail.your-server.de", 587, MailboxSecurity.StartTls, null),
    ];

    private static MailProviderDto Imap(string name, string imapHost, string smtpHost, int smtpPort, MailboxSecurity smtpSecurity, string? note) =>
        new(name, MailboxKind.Imap, imapHost, 993, MailboxSecurity.SslOnConnect, smtpHost, smtpPort, smtpSecurity, note);
}
