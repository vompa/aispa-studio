using System.Net.Sockets;
using AispaStudio.Api.Mail;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Contracts;
using MailKit;
using MailKit.Security;
using MimeKit;
using Npgsql;

namespace AispaStudio.Api.Tests;

public sealed class MailboxRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 31, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    // Alter der Mails in Tagen; erwartet: Alter der letzten Mail, wenn das Postfach als still gilt.
    [InlineData(new[] { 10, 11, 12, 13 }, null)]
    [InlineData(new[] { 4, 5, 5, 5, 6 }, 4)]
    [InlineData(new[] { 3, 4, 4, 4, 4 }, null)]
    [InlineData(new[] { 8, 12, 13, 14, 15 }, null)]
    [InlineData(new[] { 13, 17, 18, 19, 20 }, 13)]
    // Die letzte Mail liegt lange zurück: gezählt wird in den 30 Tagen vor ihr, der Hinweis bleibt.
    [InlineData(new[] { 31, 32, 33, 34, 35 }, 31)]
    [InlineData(new[] { 40, 80, 81, 82, 83 }, null)]
    public void Still_ist_ein_Postfach_erst_nach_dem_dreifachen_groessten_Abstand(int[] ages, int? expected) =>
        Assert.Equal(expected is { } days ? Now.AddDays(-days) : null,
            MailboxSilence.QuietSince(ages.Select(a => Now.AddDays(-a)), Now));

    [Fact]
    public void Nach_dem_Einschalten_zaehlt_die_Stille_erst_ab_dann()
    {
        var mails = Enumerable.Range(40, 5).Select(a => Now.AddDays(-a)).ToList();

        Assert.Null(MailboxSilence.QuietSince(mails, Now, enabledAt: Now.AddDays(-1)));
        Assert.Equal(Now.AddDays(-40), MailboxSilence.QuietSince(mails, Now, enabledAt: Now.AddDays(-4)));
    }

    [Theory]
    [InlineData("23502", false)]
    [InlineData("22021", false)]
    [InlineData("08006", true)]
    [InlineData("42P01", true)]
    [InlineData(null, false)]
    public void Voruebergehend_sind_nur_Netz_und_Datenbank_ohne_Fehler_der_Mail(string? sqlState, bool transient)
    {
        var cause = sqlState is null ? null : new PostgresException("x", "ERROR", "ERROR", sqlState);

        Assert.Equal(transient, MailboxPoller.IsTransient(new InvalidOperationException("x", cause)));
    }

    [Fact]
    public void Die_Kennung_der_Testmail_uebersteht_den_Weg_ueber_die_Mail()
    {
        var id = Guid.NewGuid();
        var mail = new OutgoingMail("termine@spa.example", "Testmail", "Text", TestId: id);

        var message = MailMessages.Build(mail, new MailboxAddress("Spa", "termine@spa.example"));

        Assert.Equal(id, MimeMail.ToIncoming(message, Now, []).TestId);
    }

    [Fact]
    public void Jeder_Fehler_gehoert_zu_einem_Schritt_und_nennt_den_Weg()
    {
        Assert.Equal((MailboxCheckStep.SignIn,
                "Die Anmeldung wurde abgelehnt. Zugangsdaten prüfen und speichern; manche Anbieter verlangen ein App-Passwort."),
            MailboxErrors.Describe(new AuthenticationException("535")));
        Assert.Equal((MailboxCheckStep.Server, "Der Server ist nicht erreichbar. Server und Port prüfen, auch die Verschlüsselung."),
            MailboxErrors.Describe(new SocketException()));
        // Fremder Wortlaut gehört ins Log, nicht an das Postfach.
        Assert.Equal((MailboxCheckStep.Server, "Unerwarteter Fehler beim Abruf. Bitte den Betreiber verständigen."),
            MailboxErrors.Describe(new InvalidOperationException("The ImapClient is not connected.")));
        Assert.Equal("Eigener Satz.", MailboxErrors.DescribeSend(new MailboxStepException(MailboxCheckStep.SignIn, "Eigener Satz.")));
        Assert.Equal((MailboxCheckStep.Folder, "Den Ordner „Alt“ gibt es im Postfach nicht. Ordner im Postfach anlegen oder das Feld leeren."),
            MailboxErrors.Describe(new FolderNotFoundException("Alt")));
        Assert.Equal("Die Anmeldung zum Versand wurde abgelehnt. Zugangsdaten prüfen und speichern; manche Anbieter verlangen ein App-Passwort.",
            MailboxErrors.DescribeSend(new AuthenticationException("535")));
    }
}
