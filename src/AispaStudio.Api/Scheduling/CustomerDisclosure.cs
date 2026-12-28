using System.Globalization;
using AispaStudio.Api.Documents;
using AispaStudio.Api.Online;
using AispaStudio.Api.Reporting;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Scheduling;

/// <summary>
/// Datenschutz-Auskunft nach Art. 15 DSGVO als PDF (PDF-Ausgaben C, ADR 0092): Stammdaten, Kontakt, Wünsche und Vermerke, alle Termine mit Status, Zahlungen, Gutscheine
/// auf den Namen, Terminserien, Nachsorge, die Nachrichten an den Gast, Online-Konto, die Gesundheitsangaben und der Verlauf der Änderungen. Sie nennt immer alle Standorte. Die Anamnese steht nur drin, wenn die aufrufende Person sie in der App sehen darf
/// (<see cref="AccessRight.ViewHealthData"/>); sonst steht ein fester Satz, dass sie vorhanden ist und die Leitung Auskunft gibt.
/// </summary>
internal static class CustomerDisclosure
{
    public const string HealthWithheld = "Gesundheitsangaben: vorhanden, Auskunft durch die Leitung";

    public sealed record Visit(
        DateTimeOffset Start, string Treatment, string Location, AppointmentStatus Status, decimal Price, string Currency, string? Note = null, string? CancelReason = null,
        int? PlaceholderGuest = null);

    /// <summary>„für Gast 2“ an einem Termin, den die Person für einen Gast ohne Namen gebucht hat; sonst null.</summary>
    internal static string? ForGuest(int? placeholderGuest) => placeholderGuest is { } number ? $"für Gast {number}" : null;

    public sealed record Payment(DateTimeOffset IssuedAt, string Number, string Kind, decimal Total, string Way, string Currency);

    /// <summary><c>IsForeign</c>: Der Gast hat damit bezahlt, der Gutschein gehört aber jemand anderem; Code, Stand und Rest sagten etwas über diese Person.</summary>
    public sealed record VoucherLine(
        string Code, string Kind, decimal InitialValue, decimal Balance, VoucherStatus Status, int? UnitsLeft, DateOnly? ValidUntil, string Currency, bool IsForeign = false);

    /// <summary>Gesundheitsangaben: ob ein Bogen vorliegt, und der entschlüsselte Bogen nur für Personen mit dem Recht (sonst null).</summary>
    public sealed record Health(bool Present, AnamnesisRecordDto? Record);

    /// <summary>Eintritt in einen Bereich (Sauna, Ruheraum).</summary>
    public sealed record AreaEntry(DateTimeOffset From, DateTimeOffset Until, string Area, string Location, int Persons, bool Cancelled, string? Note = null, int? PlaceholderGuest = null);

    /// <summary>Einwilligung in Werbung per Mail: Adresse, Stand, Herkunft und die Zeitpunkte als Nachweis.</summary>
    public sealed record Consent(string Email, MarketingConsentState State, string Source, DateTimeOffset RequestedAt, DateTimeOffset? ConfirmedAt, DateTimeOffset? WithdrawnAt);

    /// <summary>Eingegangene Nachricht, die dem Gast zugeordnet ist oder von seiner Adresse oder Nummer kam (Mail, SMS, WhatsApp, Anruf, Treatwell).</summary>
    public sealed record Message(DateTimeOffset ReceivedAt, string Channel, string From, string Subject);

    /// <summary>Wunsch auf der Warteliste.</summary>
    public sealed record WaitWish(DateTimeOffset CreatedAt, DateOnly From, DateOnly Until, string Treatment, string Location, WaitlistStatus Status);

    /// <summary>Nachsorge-Vermerk zu einem Termin.</summary>
    public sealed record FollowUp(DateTimeOffset UpdatedAt, DateTimeOffset AppointmentStart, string Treatment, string Note);

    /// <summary>Terminserie des Gastes; <paramref name="Problem"/> nennt, warum der nächste Termin nicht gebucht werden konnte.</summary>
    public sealed record SeriesLine(string Treatment, string Location, int IntervalWeeks, string? Problem);

    /// <summary>Nachricht an den Gast: gesendetes Dokument (Bestätigung, Beleg) oder Absage; Adresse leer bei Druck, Übergabe und Absage, Text nur bei der Absage.</summary>
    public sealed record SentMessage(DateTimeOffset At, string Way, string To, string Subject, string? Text);

    /// <summary>Früher erstellte Auskunft: Zeitpunkt und Vorname der Person, die sie erstellt hat.</summary>
    public sealed record PriorDisclosure(DateTimeOffset At, string? By);

    public sealed record Data(
        Customer Customer,
        IReadOnlyList<string> OtherEmails,
        CustomerPreference? Preferences,
        IReadOnlyList<string> Flags,
        IReadOnlyList<Visit> Visits,
        IReadOnlyList<Payment> Payments,
        IReadOnlyList<VoucherLine> Vouchers,
        bool HasAccount,
        Health Health,
        IReadOnlyList<HistoryEntry> History,
        IReadOnlyList<AreaEntry>? AreaEntries = null,
        Consent? Marketing = null,
        IReadOnlyList<Message>? Messages = null,
        IReadOnlyList<WaitWish>? WaitWishes = null,
        IReadOnlyList<FollowUp>? FollowUps = null,
        IReadOnlyList<SeriesLine>? Series = null,
        IReadOnlyList<SentMessage>? SentMessages = null,
        string? Country = null,
        IReadOnlyList<PriorDisclosure>? PriorDisclosures = null);

    public static string FileName(Customer customer) => DocumentFiles.PdfName("Auskunft", customer.LegalName);

    public static byte[] Build(Data data, DocumentHeader header)
    {
        var customer = data.Customer;
        var zone = header.Zone;
        var pdf = new DocumentBuilder(PaperFormat.A4Portrait, header);
        pdf.Title("Auskunft über gespeicherte Daten");
        pdf.Paragraph($"Auskunft nach {DisclosureNotice.Basis(data.Country)} für {customer.LegalName}. Sie zeigt alle Daten, die {header.SpaName} zu dieser Person gespeichert hat.", muted: true);
        pdf.Heading("Stammdaten");
        pdf.KeyValues(Master(customer, zone));
        pdf.Heading("Kontakt");
        pdf.KeyValues(Contact(data.Customer, data.OtherEmails));
        pdf.Heading("Wünsche und Vermerke");
        if (Wishes(data.Customer, data.Preferences, data.Flags) is { Count: > 0 } wishes)
        {
            pdf.KeyValues(wishes);
        }
        else
        {
            pdf.Paragraph("Keine gespeichert.");
        }

        Visits(pdf, data.Visits, zone);
        FollowUps(pdf, data.FollowUps ?? [], zone);
        Series(pdf, data.Series ?? []);
        AreaEntries(pdf, data.AreaEntries ?? [], zone);
        WaitWishes(pdf, data.WaitWishes ?? [], zone);
        Payments(pdf, data.Payments, zone);
        Vouchers(pdf, data.Vouchers);
        Marketing(pdf, data.Marketing, zone);
        Messages(pdf, data.Messages ?? [], zone);
        SentMessages(pdf, data.SentMessages ?? [], zone);
        PriorDisclosures(pdf, data.PriorDisclosures ?? [], zone);
        pdf.Heading("Online-Konto");
        pdf.Paragraph(data.HasAccount ? "Ja, es gibt ein Online-Konto zu dieser Person." : "Nein, es gibt kein Online-Konto zu dieser Person.");
        HealthSection(pdf, data.Health, zone);
        pdf.Heading("Verlauf der Änderungen");
        if (data.History.Count == 0)
        {
            pdf.Paragraph("Keine Änderungen vermerkt.");
        }
        else
        {
            pdf.Table([new("Wann", 2), new("Änderung", 6)], data.History.Select(h => DocumentRow.Of(DocumentBuilder.DateTime(h.At, zone), Printable(h.Text))));
        }

        pdf.Heading("Angaben zur Verarbeitung");
        pdf.KeyValues(DisclosureNotice.Rows(data.Country, header.SpaName));
        return pdf.Build();
    }

    private static List<(string, string)> Master(Customer customer, TimeZoneInfo zone)
    {
        var rows = new List<(string, string)> { ("Name", customer.LegalName) };
        Add(rows, "Rufname", customer.PreferredName);
        Add(rows, "Anrede", customer.Salutation switch
        {
            CustomerSalutation.Female => "Frau",
            CustomerSalutation.Male => "Herr",
            CustomerSalutation.Diverse => "Divers",
            _ => null,
        });
        Add(rows, "Pronomen", customer.Pronouns);
        Add(rows, "Geburtsdatum", customer.BirthDate is { } birth ? DocumentBuilder.Date(birth) : null);
        Add(rows, "Anschrift", Join('\n', customer.Street, Join(' ', customer.PostalCode, customer.City), customer.Country));
        Add(rows, "Sprache (Kürzel)", customer.Language);
        Add(rows, "Rechnungsempfänger", Join('\n', customer.BillingName, customer.BillingAddress, customer.BillingVatId is null ? null : $"UID {customer.BillingVatId}"));
        Add(rows, "Stammrabatt", customer.DiscountPercent is { } discount ? $"{DocumentBuilder.Number(discount)} %" : null);
        Add(rows, "Gespeichert seit", customer.CreatedAt == default ? null : DocumentBuilder.Date(customer.CreatedAt, zone));
        return rows;
    }

    internal static List<(string, string)> Contact(Customer customer, IReadOnlyList<string> otherEmails)
    {
        var rows = new List<(string, string)>();
        Add(rows, "E-Mail", Join('\n', [customer.Email, .. otherEmails]));
        Add(rows, "Telefon", customer.Phone);
        if (rows.Count == 0)
        {
            rows.Add(("Kontakt", "Keine Kontaktdaten gespeichert."));
        }

        return rows;
    }

    internal static List<(string, string)> Wishes(Customer customer, CustomerPreference? preferences, IReadOnlyList<string> flags)
    {
        var rows = new List<(string, string)>();
        Add(rows, "Notiz", customer.Note);
        Add(rows, "Vermerk der Rezeption", customer.ReceptionNote);
        if (preferences is { } p)
        {
            Add(rows, "Druck", p.Pressure);
            Add(rows, "Öl oder Duft", p.Scent);
            Add(rows, "Raumtemperatur", p.RoomTemperature);
            Add(rows, "Musik", p.Music);
            Add(rows, "Ruhe", p.PrefersQuiet switch { true => "Ja, lieber ruhig", false => "Nein", null => null });
            Add(rows, "Schwerpunkte", p.FocusAreas);
            Add(rows, "Aussparen", p.AvoidAreas);
            Add(rows, "Sonstiges", p.Other);
        }

        Add(rows, "Kennzeichen", Join('\n', [.. flags]));
        return rows;
    }

    private static void Visits(DocumentBuilder pdf, IReadOnlyList<Visit> visits, TimeZoneInfo zone)
    {
        pdf.Heading("Termine");
        if (visits.Count == 0)
        {
            pdf.Paragraph("Keine Termine.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Behandlung", 3), new("Standort", 2), new("Status", 2), new("Preis", 1.5, DocumentAlign.Right)],
            visits.OrderByDescending(v => v.Start).Select(v => DocumentRow.Of(
                DocumentBuilder.DateTime(v.Start, zone), Join('\n', v.Treatment, ForGuest(v.PlaceholderGuest), v.Note, string.IsNullOrWhiteSpace(v.CancelReason) ? null : $"Stornogrund: {v.CancelReason}")!, v.Location, StatusLabel(v.Status),
                $"{DocumentBuilder.Money(v.Price, v.Currency)} {v.Currency}")));
    }

    private static void FollowUps(DocumentBuilder pdf, IReadOnlyList<FollowUp> followUps, TimeZoneInfo zone)
    {
        pdf.Heading("Nachsorge");
        if (followUps.Count == 0)
        {
            pdf.Paragraph("Keine Nachsorge vermerkt.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Termin", 4), new("Vermerk", 5)],
            followUps.OrderByDescending(f => f.UpdatedAt).Select(f => DocumentRow.Of(
                DocumentBuilder.DateTime(f.UpdatedAt, zone), $"{f.Treatment}, {DocumentBuilder.DateTime(f.AppointmentStart, zone)}", f.Note)));
    }

    private static void Series(DocumentBuilder pdf, IReadOnlyList<SeriesLine> series)
    {
        pdf.Heading("Terminserien");
        if (series.Count == 0)
        {
            pdf.Paragraph("Keine Terminserien.");
            return;
        }

        pdf.Table(
            [new("Behandlung", 3), new("Standort", 2), new("Rhythmus", 2), new("Hinweis", 4)],
            series.Select(s => DocumentRow.Of(s.Treatment, s.Location, s.IntervalWeeks == 1 ? "Jede Woche" : $"Alle {s.IntervalWeeks} Wochen", s.Problem ?? "–")));
    }

    private static void AreaEntries(DocumentBuilder pdf, IReadOnlyList<AreaEntry> entries, TimeZoneInfo zone)
    {
        pdf.Heading("Eintritte");
        if (entries.Count == 0)
        {
            pdf.Paragraph("Keine Eintritte.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Bereich", 3), new("Standort", 2), new("Personen", 1, DocumentAlign.Right), new("Status", 2)],
            entries.OrderByDescending(e => e.From).Select(e => DocumentRow.Of(
                DocumentBuilder.DateTime(e.From, zone), Join('\n', e.Area, ForGuest(e.PlaceholderGuest))!, e.Location, e.Persons.ToString(CultureInfo.InvariantCulture),
                Join('\n', e.Cancelled ? "Storniert" : "Gebucht", e.Note)!)));
    }

    private static void WaitWishes(DocumentBuilder pdf, IReadOnlyList<WaitWish> wishes, TimeZoneInfo zone)
    {
        pdf.Heading("Warteliste");
        if (wishes.Count == 0)
        {
            pdf.Paragraph("Keine Einträge auf der Warteliste.");
            return;
        }

        pdf.Table(
            [new("Eingetragen", 2), new("Zeitraum", 3), new("Behandlung", 3), new("Standort", 2), new("Stand", 2)],
            wishes.OrderByDescending(w => w.CreatedAt).Select(w => DocumentRow.Of(
                DocumentBuilder.Date(w.CreatedAt, zone), $"{DocumentBuilder.Date(w.From)} bis {DocumentBuilder.Date(w.Until)}", w.Treatment, w.Location, WaitLabel(w.Status))));
    }

    public static string WaitLabel(WaitlistStatus status) => status switch
    {
        WaitlistStatus.Waiting => "Wartet",
        WaitlistStatus.Booked => "Gebucht",
        _ => "Beendet",
    };

    /// <summary>Werbe-Einwilligung mit den Zeitpunkten, die als Nachweis gespeichert sind; ohne Zeile der feste Satz, dass keine vorliegt.</summary>
    private static void Marketing(DocumentBuilder pdf, Consent? consent, TimeZoneInfo zone)
    {
        pdf.Heading("Einwilligung in Werbung");
        if (consent is null)
        {
            pdf.Paragraph("Keine Einwilligung gespeichert.");
            return;
        }

        var rows = new List<(string, string)> { ("Stand", ConsentLabel(consent.State)), ("Mailadresse", consent.Email), ("Erfasst über", consent.Source) };
        rows.Add(("Angefragt am", DocumentBuilder.DateTime(consent.RequestedAt, zone)));
        if (consent.ConfirmedAt is { } confirmed)
        {
            rows.Add(("Bestätigt am", DocumentBuilder.DateTime(confirmed, zone)));
        }

        if (consent.WithdrawnAt is { } withdrawn)
        {
            rows.Add(("Widerrufen am", DocumentBuilder.DateTime(withdrawn, zone)));
        }

        pdf.KeyValues(rows);
    }

    public static string ConsentLabel(MarketingConsentState state) => state switch
    {
        MarketingConsentState.Pending => "Angefragt, noch nicht bestätigt",
        MarketingConsentState.Confirmed => "Erteilt",
        MarketingConsentState.Withdrawn => "Widerrufen",
        MarketingConsentState.Refused => "Abgelehnt",
        _ => "Keine",
    };

    /// <summary>Nachrichten des Gastes mit Zeitpunkt, Kanal, Absender und Betreff; der Wortlaut steht im Posteingang und wird auf Wunsch eigens herausgegeben.</summary>
    private static void Messages(DocumentBuilder pdf, IReadOnlyList<Message> messages, TimeZoneInfo zone)
    {
        pdf.Heading("Nachrichten");
        if (messages.Count == 0)
        {
            pdf.Paragraph("Keine Nachrichten zugeordnet.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Kanal", 1.5), new("Absender", 3), new("Betreff", 4)],
            messages.OrderByDescending(m => m.ReceivedAt).Select(m => DocumentRow.Of(DocumentBuilder.DateTime(m.ReceivedAt, zone), m.Channel, m.From, m.Subject)));
    }

    /// <summary>Nachrichten, die das Haus dem Gast geschickt hat (Bestätigungen, Belege, Absagen), mit Weg, Adresse und Betreff; bei Absagen auch der Text.</summary>
    private static void SentMessages(DocumentBuilder pdf, IReadOnlyList<SentMessage> messages, TimeZoneInfo zone)
    {
        pdf.Heading("Nachrichten an Sie");
        if (messages.Count == 0)
        {
            pdf.Paragraph("Keine Nachrichten an Sie gespeichert.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Weg", 1.5), new("Adresse", 3), new("Betreff und Text", 4)],
            messages.OrderByDescending(m => m.At).Select(m => DocumentRow.Of(
                DocumentBuilder.DateTime(m.At, zone), m.Way, string.IsNullOrWhiteSpace(m.To) ? "–" : m.To, Join('\n', m.Subject, m.Text) ?? "–")));
    }

    /// <summary>Früher erstellte Auskünfte als Nachweis, wann und von wem; die gerade erzeugte nennt sich nicht selbst.</summary>
    private static void PriorDisclosures(DocumentBuilder pdf, IReadOnlyList<PriorDisclosure> disclosures, TimeZoneInfo zone)
    {
        pdf.Heading("Frühere Auskünfte");
        if (disclosures.Count == 0)
        {
            pdf.Paragraph("Keine früheren Auskünfte vermerkt.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Erstellt von", 3)],
            disclosures.OrderByDescending(d => d.At).Select(d => DocumentRow.Of(DocumentBuilder.DateTime(d.At, zone), d.By ?? "–")));
    }

    private static void Payments(DocumentBuilder pdf, IReadOnlyList<Payment> payments, TimeZoneInfo zone)
    {
        pdf.Heading("Zahlungen");
        if (payments.Count == 0)
        {
            pdf.Paragraph("Keine Zahlungen.");
            return;
        }

        pdf.Table(
            [new("Wann", 2), new("Beleg", 3), new("Zahlung", 2), new("Betrag", 1.5, DocumentAlign.Right)],
            payments.OrderByDescending(p => p.IssuedAt).Select(p => DocumentRow.Of(
                DocumentBuilder.DateTime(p.IssuedAt, zone), $"{p.Kind} Nr. {p.Number}", p.Way, $"{DocumentBuilder.Money(p.Total, p.Currency)} {p.Currency}")));
    }

    private static void Vouchers(DocumentBuilder pdf, IReadOnlyList<VoucherLine> vouchers)
    {
        pdf.Heading("Gutscheine");
        if (vouchers.Count == 0)
        {
            pdf.Paragraph("Keine Gutscheine.");
            return;
        }

        pdf.Table(
            [new("Code", 3), new("Art", 2), new("Status", 1.5), new("Gültig bis", 1.5), new("Rest", 2, DocumentAlign.Right)],
            vouchers.Select(v => v.IsForeign ? DocumentRow.Of($"… {v.Code[^4..]}", v.UnitsLeft is null ? "Gutschein" : "Paket", "Verwendet", "–", "–") : DocumentRow.Of(
                v.Code, v.UnitsLeft is null ? "Gutschein" : "Paket", VoucherStatusLabel(v.Status), v.ValidUntil is { } until ? DocumentBuilder.Date(until) : "–",
                v.UnitsLeft is { } left ? $"{left} Behandlungen" : $"{DocumentBuilder.Money(v.Balance, v.Currency)} {v.Currency}")));
    }

    private static void HealthSection(DocumentBuilder pdf, Health health, TimeZoneInfo zone)
    {
        pdf.Heading("Gesundheitsangaben");
        if (!health.Present)
        {
            pdf.Paragraph("Keine Gesundheitsangaben gespeichert.");
        }
        else if (health.Record is not { } record)
        {
            pdf.Paragraph(HealthWithheld);
        }
        else
        {
            var questions = AnamnesisForm.Definition("de").Questions.ToDictionary(q => q.Key);
            pdf.Paragraph($"Anamnesebogen vom {DocumentBuilder.Date(record.SubmittedAt, zone)} ({record.Channel}), unterschrieben von {record.Signature}.", muted: true);
            pdf.Table(
                [new("Frage", 5), new("Antwort", 3)],
                record.Answers.Select(a => DocumentRow.Of(
                    questions.TryGetValue(a.Key, out var question) ? question.Label : a.Key,
                    string.Join(" – ", new[] { a.Yes switch { true => "Ja", false => "Nein", null => null }, a.Details }.Where(t => !string.IsNullOrWhiteSpace(t))) is { Length: > 0 } text ? text : "–")));
        }
    }

    /// <summary>Der Pfeil im Verlauf („alt → neu“) steht im Dokument als „nach“.</summary>
    private static string Printable(string text) => text.Replace("→", "nach", StringComparison.Ordinal);

    public static string StatusLabel(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Booked => "Gebucht",
        AppointmentStatus.CheckedIn => "Eingecheckt",
        AppointmentStatus.Completed => "Erledigt",
        AppointmentStatus.NoShow => "Nicht erschienen",
        _ => "Storniert",
    };

    public static string FlagLabel(CustomerFlagKind kind) => kind switch
    {
        CustomerFlagKind.MoreTime => "Braucht mehr Zeit",
        CustomerFlagKind.InformManagement => "Leitung informieren",
        CustomerFlagKind.NotWithMe => "Nicht bei einer bestimmten Person",
        _ => "Nicht mehr buchen",
    };

    private static string VoucherStatusLabel(VoucherStatus status) => status switch
    {
        VoucherStatus.Active => "Gültig",
        VoucherStatus.Redeemed => "Eingelöst",
        _ => "Ungültig",
    };

    internal static void Add(List<(string, string)> rows, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            rows.Add((key, value.Trim()));
        }
    }

    internal static string? Join(char separator, params string?[] parts) =>
        string.Join(separator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim())) is { Length: > 0 } text ? text : null;
}
