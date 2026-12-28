using System.Text;
using AispaStudio.Api.MailIntake;
using AispaStudio.Api.MailIntake.Assistant;
using AispaStudio.Api.MailIntake.Mailboxes;
using AispaStudio.Contracts;
using MimeKit;

namespace AispaStudio.Api.Tests;

/// <summary>Erkennung ohne Datenbank: Treatwell-Format und die regelbasierte Terminannahme.</summary>
public sealed class MailParsingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("X-Spam-Flag: YES", true)]
    [InlineData("X-Spam-Status: Yes, score=18.4", true)]
    [InlineData("X-MS-Exchange-Organization-SCL: 5", true)]
    [InlineData("X-Forefront-Antispam-Report: CIP:192.0.2.1;CTRY:AT;SCL:9;SRV:;", true)]
    [InlineData("X-Spam-Status: No, score=-0.1", false)]
    [InlineData("X-MS-Exchange-Organization-SCL: -1", false)]
    [InlineData("X-Forefront-Antispam-Report: CIP:192.0.2.1;SCL:1;", false)]
    public void Urteil_des_Postfach_Anbieters_markiert_Spam(string header, bool spam) =>
        Assert.Equal(spam, Read($"{header}\nFrom: eva@example.at\n\nHallo").SpamFlagged);

    [Theory]
    [InlineData("From: news@example.com\nList-Unsubscribe: <https://example.com/ab>", true)]
    [InlineData("From: MAILER-DAEMON@mx.example.net", true)]
    [InlineData("From: Postmaster <postmaster@example.org>", true)]
    [InlineData("From: eva@example.at", false)]
    public void Abmeldeadresse_und_Zustelldienst_gelten_als_automatisch(string headers, bool automated) =>
        Assert.Equal(automated, Read($"{headers}\n\nHallo").Automated);

    [Fact]
    public void Aus_einer_HTML_Mail_bleibt_nur_Text_ohne_Links_und_Bilder()
    {
        var mail = Read("""
            From: eva@example.at
            Content-Type: text/html; charset=utf-8

            <p>Hallo, <a href="https://link.example.com/x">hier klicken</a></p><img src="http://bild.example.com/pixel.gif" alt="">
            """);

        Assert.Equal("Hallo, hier klicken", mail.Body);
    }

    [Fact]
    public void Anhaenge_werden_gezaehlt_Signaturbilder_nicht()
    {
        var mail = Read($"""
            From: eva@example.at
            Content-Type: multipart/mixed; boundary="mix"

            --mix
            Content-Type: multipart/related; boundary="rel"

            --rel
            Content-Type: text/html; charset=utf-8

            <p>Hallo</p><img src="cid:logo@example.at">
            --rel
            Content-Type: image/png; name="logo.png"
            Content-Disposition: inline; filename="logo.png"
            Content-ID: <logo@example.at>

            x
            --rel--
            --mix
            Content-Type: application/pdf
            Content-Disposition: attachment; filename="{new string('a', 90)}.pdf"

            x
            --mix
            Content-Type: image/jpeg
            Content-Disposition: attachment; filename="foto.jpg"
            Content-ID: <foto@example.at>

            x
            --mix
            Content-Type: application/pkcs7-signature; name="smime.p7s"
            Content-Disposition: attachment; filename="smime.p7s"

            x
            --mix--
            """);

        Assert.Equal(2, mail.AttachmentCount);
        Assert.Equal([new string('a', 80), "foto.jpg"], mail.AttachmentNames);
    }

    private static IncomingMail Read(string raw)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(raw));
        using var message = MimeMessage.Load(stream, Ct);
        return MimeMail.ToIncoming(message, DateTimeOffset.UnixEpoch, []);
    }

    [Fact]
    public void Treatwell_Mail_auf_Englisch_mit_Datum_und_Uhrzeit_in_einer_Zeile()
    {
        var parsed = TreatwellMail.Parse("Booking confirmed", """
            You have a new booking!
            **Booking reference:** #A1B2C3
            Venue: Wien Innere Stadt
            Service: Hot Stone Massage 75 min
            Date: Monday, 1 March 2027 at 14:30
            Staff member: Lena
            Client: Jane Doe
            Email: jane@example.com
            """);

        Assert.NotNull(parsed);
        Assert.Equal(InboundMailKind.TreatwellBooking, parsed.Kind);
        Assert.Equal("A1B2C3", parsed.Reference);
        Assert.Equal(new DateOnly(2027, 3, 1), parsed.Date);
        Assert.Equal(new TimeOnly(14, 30), parsed.Time);
        Assert.Equal("Lena", parsed.Staff);
        Assert.Equal("jane@example.com", parsed.Email);
    }

    [Theory]
    [InlineData("Buchung storniert", InboundMailKind.TreatwellCancellation)]
    [InlineData("Your booking was rescheduled", InboundMailKind.TreatwellChange)]
    [InlineData("Neue Buchung", InboundMailKind.TreatwellBooking)]
    public void Treatwell_Art_kommt_aus_Betreff_oder_Text(string subject, InboundMailKind kind) =>
        Assert.Equal(kind, TreatwellMail.Parse(subject, "Buchungsnummer: 123\nDatum: 01.03.2027\nUhrzeit: 10:00")!.Kind);

    [Fact]
    public void Total_gewinnt_vor_Price_auch_wenn_Price_zuerst_steht() =>
        Assert.Equal(40.50m, TreatwellMail.Parse("Neue Buchung", "Buchungsnummer: 123\nPrice: 45\nTotal: 40.50")!.Total);

    [Fact]
    public void Ohne_Buchungsnummer_ist_es_keine_Treatwell_Buchung() =>
        Assert.Null(TreatwellMail.Parse("Newsletter", "Entdecken Sie unsere Angebote!\nDatum: heute"));

    [Theory]
    [InlineData("treatwell.de", "buchungen@treatwell.de", true)]
    [InlineData("treatwell.com", "bookings@partner.treatwell.com", true)]
    [InlineData("treatwell.com", "Treatwell <no-reply@mail.TREATWELL.com>", true)]
    [InlineData("treatwell.com", "betrug@treatwell.com.example.net", false)]
    [InlineData("treatwell.com", "gast@nottreatwell.com", false)]
    [InlineData("buchungen@treatwell.at", "buchungen@treatwell.at", true)]
    [InlineData("buchungen@treatwell.at", "andere@treatwell.at", false)]
    [InlineData("buchungen@treatwell.at", "buchungen@partner.treatwell.at", false)]
    public void Absender_Regel_gilt_fuer_genaue_Adresse_oder_Domain_mit_Unterdomains(string pattern, string from, bool expected) =>
        Assert.Equal(expected, SenderRules.Specificity(pattern, from) > 0);

    [Fact]
    public void Genaue_Adresse_geht_vor_Domain_und_laengere_Domain_vor_kuerzerer()
    {
        static SenderRule Rule(string pattern, SenderHandling handling = SenderHandling.Automatic, bool active = true) =>
            new() { Pattern = pattern, Handling = handling, Active = active };
        var rules = new[] { Rule("treatwell.com"), Rule("partner.treatwell.com", SenderHandling.Suggest), Rule("bookings@partner.treatwell.com", SenderHandling.Ignore) };

        Assert.Equal(SenderHandling.Ignore, SenderRules.Best(rules, "bookings@partner.treatwell.com")!.Handling);
        Assert.Equal(SenderHandling.Suggest, SenderRules.Best(rules, "x@partner.treatwell.com")!.Handling);
        Assert.Equal(SenderHandling.Automatic, SenderRules.Best(rules, "x@treatwell.com")!.Handling);
        Assert.Null(SenderRules.Best([Rule("treatwell.com", active: false)], "x@treatwell.com"));
    }

    [Theory]
    [InlineData("Treatwell.DE", "treatwell.de")]
    [InlineData("@treatwell.de", "treatwell.de")]
    [InlineData("*.treatwell.de", "treatwell.de")]
    [InlineData(" Buchungen@Treatwell.at ", "buchungen@treatwell.at")]
    [InlineData("treatwell", null)]
    [InlineData("nur ein text", null)]
    [InlineData("a@b", null)]
    [InlineData("", null)]
    public void Absender_Muster_wird_vereinheitlicht_oder_abgelehnt(string input, string? expected) =>
        Assert.Equal(expected, SenderRules.NormalizePattern(input));

    [Theory]
    [InlineData("*@gmail.*", "gmail.com")]
    [InlineData("buchung*@web.de", "web.de")]
    [InlineData("gmx.at", "gmx.at")]
    [InlineData("buchungen@gmail.com", null)]
    [InlineData("*@treatwell.*", null)]
    [InlineData("portal.example", null)]
    [InlineData("gmx.fr", "gmx.fr")]
    [InlineData("*@hotmail.de", "hotmail.de")]
    [InlineData("*@outlook.co.uk", "outlook.co.uk")]
    [InlineData("proton.me", "proton.me")]
    [InlineData("mailbox.org", "mailbox.org")]
    [InlineData("live.portal.example", null)]
    [InlineData("*@*.portal.de", null)]
    public void Fuer_Freemail_Anbieter_gilt_nur_die_genaue_Adresse(string pattern, string? rejected) =>
        Assert.Equal(rejected is null ? null : $"Für Adressen bei {rejected} bitte die genaue Adresse eintragen.",
            SenderRules.FreemailError(pattern));

    [Theory]
    [InlineData("*@Treatwell.*", "*@treatwell.*")]
    [InlineData("buchung*@portal.example", "buchung*@portal.example")]
    [InlineData("*@*.portal.example", "*@*.portal.example")]
    [InlineData("noreply@*", null)]
    [InlineData("treatwell.*", "treatwell.*")]
    [InlineData("*.treatwell.*", "treatwell.*")]
    [InlineData("*", null)]
    [InlineData("*@*", null)]
    [InlineData("*@*.*", null)]
    [InlineData("*.*", null)]
    [InlineData("*@*.com", null)]
    [InlineData("*@*.co.uk", null)]
    [InlineData("*@*com", null)]
    [InlineData("*@treatwell*", null)]
    [InlineData("ab*@*", null)]
    [InlineData("noreply*", null)]
    [InlineData("a*b*c*d*e*@portal.example", null)]
    [InlineData("buchung *@portal.example", null)]
    [InlineData("buchung?@portal.example", null)]
    [InlineData("portal:*@portal.example", null)]
    [InlineData("info@*.eu", null)]
    [InlineData("buchung*@*.com.au", null)]
    [InlineData("*@*.com.au", null)]
    [InlineData("co.at", null)]
    [InlineData("com.*", null)]
    [InlineData("buchung*@plattform.example", "buchung*@plattform.example")]
    public void Muster_mit_Platzhalter_wird_erlaubt_oder_abgelehnt(string input, string? expected) =>
        Assert.Equal(expected, SenderRules.NormalizePattern(input));

    [Theory]
    [InlineData("*@treatwell.*", "Treatwell <info@treatwell.co.uk>", true)]
    [InlineData("*@treatwell.*", "info@mail.treatwell.de", false)]
    [InlineData("buchung*@portal.example", "buchung@portal.example", true)]
    [InlineData("buchung*@portal.example", "buchung-neu@portal.example", true)]
    [InlineData("buchung*@portal.example", "neue-buchung@portal.example", false)]
    [InlineData("*@*.portal.example", "a@mail.portal.example", true)]
    [InlineData("*@*.portal.example", "a@portal.example", false)]
    [InlineData("treatwell.*", "a@treatwell.de", true)]
    [InlineData("treatwell.*", "a@treatwell.co.uk", true)]
    [InlineData("treatwell.*", "a@treatwell.fremd.example", false)]
    [InlineData("*@treatwell.*", "a@treatwell.fremd.example", false)]
    [InlineData("*@*.treatwell.*", "a@partner.treatwell.de", true)]
    [InlineData("*@treat*.example", "a@treat.well.example", false)]
    [InlineData("treatwell.*", "a@partner.treatwell.de", true)]
    [InlineData("treatwell.*", "a@nottreatwell.de", false)]
    public void Muster_mit_Platzhalter_trifft_nur_passende_Absender(string pattern, string from, bool expected) =>
        Assert.Equal(expected, SenderRules.Specificity(pattern, from) > 0);

    [Fact]
    public void Unter_passenden_Mustern_gewinnt_das_genauere_und_bei_Gleichstand_das_aeltere()
    {
        static SenderRule Rule(string pattern, int day = 1) => new() { Pattern = pattern, CreatedAt = new(2026, 1, day, 0, 0, 0, TimeSpan.Zero) };
        string Best(string from, params SenderRule[] rules) => SenderRules.Best(rules, from)!.Pattern;

        Assert.Equal("buchung@portal.example", Best("buchung@portal.example", Rule("buchung*@portal.example"), Rule("buchung@portal.example")));
        Assert.Equal("buchung*@portal.example", Best("buchung1@portal.example", Rule("portal.example"), Rule("*@portal.example"), Rule("buchung*@portal.example")));
        Assert.Equal("treatwell.de", Best("a@treatwell.de", Rule("*@treatwell.*"), Rule("treatwell.de")));
        Assert.Equal("*@portal.example", Best("ab@portal.example", Rule("ab@*.example", 2), Rule("*@portal.example")));
        Assert.Equal("ab*@portal.example", Best("abcd@portal.example", Rule("*cd@portal.example", 2), Rule("ab*@portal.example", 1)));
    }

    private static readonly DateTimeOffset FixtureReceived = new(2026, 10, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Synthetische_HTML_Mail_mit_Tabelle_wird_von_den_Regeln_gelesen()
    {
        var html = MailFixtures.Load(MailFixtures.BookingTable, "TW-9823711", "24. Oktober 2026 um 14:00 Uhr");

        var parsed = TreatwellMail.Parse("Neue Buchung", html);

        Assert.NotNull(parsed);
        Assert.Equal(InboundMailKind.TreatwellBooking, parsed.Kind);
        Assert.Equal("TW-9823711", parsed.Reference);
        Assert.Equal(new DateOnly(2026, 10, 24), parsed.Date);
        Assert.Equal(new TimeOnly(14, 0), parsed.Time);
        Assert.Equal("Max Mustermann", parsed.Customer);
        Assert.Equal("+43 660 1234567", parsed.Phone);
        Assert.Equal("Lena", parsed.Staff);
        Assert.Equal("Hot-Stone-Massage", parsed.Service);
        Assert.Equal(PlatformPayment.Prepaid, parsed.Payment);
        Assert.Equal(35.00m, parsed.Total);
    }

    [Fact]
    public void Synthetische_HTML_Mail_mit_Liste_wird_von_den_Regeln_gelesen()
    {
        var html = MailFixtures.Load(MailFixtures.BookingList, "TW-4410293", "28. Oktober 2026 um 10:30 Uhr");

        var parsed = TreatwellMail.Parse("Neue Buchung", html);

        Assert.NotNull(parsed);
        Assert.Equal("TW-4410293", parsed.Reference);
        Assert.Equal(new DateOnly(2026, 10, 28), parsed.Date);
        Assert.Equal(new TimeOnly(10, 30), parsed.Time);
        Assert.Equal("Anna Schmidt", parsed.Customer);
        Assert.Equal(PlatformPayment.OnSite, parsed.Payment);
        Assert.Equal(129.00m, parsed.Total);
    }

    [Theory]
    [InlineData(MailFixtures.Cancellation, "Buchung storniert", InboundMailKind.TreatwellCancellation)]
    [InlineData(MailFixtures.Change, "Buchung geändert", InboundMailKind.TreatwellChange)]
    [InlineData(MailFixtures.BookingTable, "Neue Buchung", InboundMailKind.TreatwellBooking)]
    public void Synthetische_Mails_zu_Absage_Aenderung_und_Neubuchung_werden_unterschieden(string fixture, string subject, InboundMailKind kind)
    {
        var parsed = TreatwellMail.Parse(subject, MailFixtures.Load(fixture, "TW-1234567", "24. Oktober 2026 um 14:00 Uhr"));

        Assert.NotNull(parsed);
        Assert.Equal(kind, parsed.Kind);
        Assert.Equal("TW-1234567", parsed.Reference);
    }

    [Fact]
    public void HTML_ohne_Skripte_Formatvorlagen_und_Kommentare_wird_zu_Zeilen()
    {
        var text = TreatwellMail.PlainText(MailFixtures.Load(MailFixtures.BookingTable, "TW-1", "24. Oktober 2026 um 14:00 Uhr"));

        Assert.Contains("Kunde: Max Mustermann", text, StringComparison.Ordinal);
        Assert.Contains("Datum & Uhrzeit: 24. Oktober 2026 um 14:00 Uhr", text, StringComparison.Ordinal);
        Assert.DoesNotContain("padding", text, StringComparison.Ordinal);
        Assert.DoesNotContain("SYNTHETISCH", text, StringComparison.Ordinal);
        Assert.Contains("Annehmen", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Online bezahlt (Treatwell Pay)", PlatformPayment.Prepaid)]
    [InlineData("Bereits bezahlt", PlatformPayment.Prepaid)]
    [InlineData("Paid online", PlatformPayment.Prepaid)]
    [InlineData("Zahlung im Salon", PlatformPayment.OnSite)]
    [InlineData("Noch nicht bezahlt", PlatformPayment.OnSite)]
    [InlineData("Vor Ort bezahlen", PlatformPayment.OnSite)]
    [InlineData("Bar", PlatformPayment.OnSite)]
    [InlineData("Bestätigt", PlatformPayment.None)]
    public void Zahlungsangabe_wird_als_vorab_oder_vor_Ort_erkannt(string text, PlatformPayment expected) =>
        Assert.Equal(expected, TreatwellMail.PaymentOf(text));

    [Theory]
    [InlineData("35,00 €", 35.00)]
    [InlineData("129,00 €", 129.00)]
    [InlineData("€35.00", 35.00)]
    [InlineData("EUR 1.234,50", 1234.50)]
    [InlineData("1.234", 1234)]
    [InlineData("12,5", 12.5)]
    public void Betrag_wird_in_verschiedenen_Schreibweisen_gelesen(string text, double expected) =>
        Assert.Equal((decimal)expected, TreatwellMail.ParseMoney(text));

    [Fact]
    public void KI_Ergebnis_wird_nur_angenommen_wenn_es_in_der_Mail_steht_und_plausibel_ist()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Vienna");
        var text = TreatwellMail.PlainText(MailFixtures.Load(MailFixtures.BookingTable, "TW-9823711", "24. Oktober 2026 um 14:00 Uhr"));
        var good = new PlatformExtraction("new", "#TW-9823711", "Max Mustermann", "+43 660 1234567", null, "2026-10-24", "14:00",
            [new PlatformExtractionTreatment("Hot-Stone-Massage", 60, 35m)], "Lena", 35m, "prepaid", "Wien Innere Stadt");

        var (booking, problem) = PlatformMailReader.Validate(good, "Neue Buchung", text, FixtureReceived, zone);
        Assert.Null(problem);
        Assert.Equal("TW-9823711", booking!.Reference);
        Assert.Equal(PlatformPayment.Prepaid, booking.Payment);
        Assert.Equal(35m, booking.Total);

        string? Problem(PlatformExtraction e, string subject = "Neue Buchung") => PlatformMailReader.Validate(e, subject, text, FixtureReceived, zone).Problem;
        Assert.Contains("steht nicht in der Mail", Problem(good with { BookingNumber = "HACKED-1" }), StringComparison.Ordinal);
        Assert.Contains("keine Buchungsnummer", Problem(good with { BookingNumber = " " }), StringComparison.Ordinal);
        Assert.Contains("nicht plausibel", Problem(good with { Date = "2031-01-01" }), StringComparison.Ordinal);
        Assert.Contains("nicht plausibel", Problem(good with { Date = "2026-01-01" }), StringComparison.Ordinal);
        Assert.Contains("nicht lesbar", Problem(good with { Time = null }), StringComparison.Ordinal);
        Assert.Contains("keine Behandlung", Problem(good with { Treatments = [] }), StringComparison.Ordinal);
        Assert.Contains("Name des Gasts", Problem(good with { GuestName = "Frau Unbekannt" }), StringComparison.Ordinal);
        Assert.Contains("Art der Mail", Problem(good with { Kind = "cancelled" }), StringComparison.Ordinal);
        Assert.Null(Problem(good with { Kind = "cancelled", Date = null, Time = null, Treatments = null }, "Buchung storniert"));
    }

    [Fact]
    public async Task Antwort_in_der_Sprache_des_Gasts_mit_den_Alternativen()
    {
        var draft = await new TemplateBookingAssistant().DraftReplyAsync(new ReplyRequest(
            "fr", ReplyCase.Proposed, "Claire", "Rendez-vous", "", "Spa Test", "Gesichtsbehandlung", "Wien Innere Stadt", null,
            [new DateTime(2027, 3, 1, 10, 0, 0, DateTimeKind.Unspecified)], []), Ct);

        Assert.Equal("Re: Rendez-vous", draft.Subject);
        Assert.StartsWith("Bonjour Claire,", draft.Body, StringComparison.Ordinal);
        Assert.Contains("lundi 1 mars 2027, 10:00", draft.Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("de", "KI-Assistenten")]
    [InlineData("fr", "assistant IA")]
    [InlineData("es", "KI-Assistenten")]
    public void KI_Hinweis_gibt_es_in_jeder_Sprache(string language, string expected) =>
        Assert.Contains(expected, ReplyLanguages.Disclosure(language), StringComparison.Ordinal);
}
