using System.Globalization;
using System.Text.RegularExpressions;
using AispaStudio.Contracts;

namespace AispaStudio.Api.MailIntake;

/// <summary>Die Benachrichtigung eines Buchungsportals, zerlegt in ihre Felder. Datum und Uhrzeit in Ortszeit des Standorts.</summary>
public sealed record PlatformMailBooking(
    InboundMailKind Kind,
    string Reference,
    DateOnly? Date,
    TimeOnly? Time,
    string? Service,
    string? Staff,
    string? Customer,
    string? Email,
    string? Phone,
    string? Venue,
    PlatformPayment Payment = PlatformPayment.None,
    decimal? Total = null,
    int ServiceCount = 1,
    bool Reminder = false,
    bool KindConfirmed = true);

/// <summary>
/// Liest Buchungs-, Änderungs- und Stornomails von Treatwell (Deutsch und Englisch). Treatwell hat keine offene API;
/// so übernehmen auch andere Anbieter die Buchungen, bis ein Partnervertrag Echtzeit erlaubt.
/// Erwartet Zeilen der Form „Bezeichnung: Wert“; HTML-Mails werden vorher in Text umgewandelt (<see cref="PlainText"/>). Das genaue
/// Format echter Mails ist nicht öffentlich und muss mit Beispielen aus einem Partnerkonto nachgeschärft werden; die Bezeichnungen stehen
/// deshalb gesammelt in <see cref="Labels"/>. Dies ist der Rückfall (ADR 0062), wenn die KI die Mail nicht lesen kann.
/// </summary>
public static partial class TreatwellMail
{
    private static readonly Dictionary<string, string[]> Labels = new()
    {
        ["reference"] = ["reservierungsnummer", "reservation number", "buchungsnummer", "buchungsreferenz", "buchungs-id", "buchungs-nr", "referenz", "referenznummer", "ref", "bestellnummer",
            "booking reference", "booking number", "booking id", "reference", "order number"],
        ["date"] = ["datum", "termin", "datum & uhrzeit", "datum und uhrzeit", "date", "appointment date", "date & time", "date and time"],
        ["time"] = ["uhrzeit", "zeit", "beginn", "time", "start time", "start"],
        ["service"] = ["leistung", "behandlung", "dienstleistung", "service", "treatment"],
        ["staff"] = ["mitarbeiter", "mitarbeiterin", "mitarbeiter/in", "mitarbeiter:in", "therapeut", "therapeutin", "staff", "staff member", "stylist", "therapist"],
        ["customer"] = ["kunde", "kundin", "kunde/kundin", "kund:in", "name", "client", "customer", "client name", "gast", "gastname", "guest", "guest name"],
        ["email"] = ["e-mail", "email", "e-mail-adresse"],
        ["phone"] = ["telefon", "telefonnummer", "handy", "phone", "mobile", "phone number"],
        ["venue"] = ["salon", "standort", "filiale", "venue", "location"],
        ["payment"] = ["zahlungsstatus", "zahlung", "status", "bezahlung", "zahlungsart", "payment", "payment status", "payment method"],
        ["total"] = ["gesamtbetrag", "gesamtpreis", "gesamt", "summe", "zu kassieren", "zu zahlen", "betrag", "preis", "total", "total price", "amount", "amount due"],
        // Eigener Schlüssel: „Total“ gewinnt, auch wenn „Price“ weiter oben steht.
        ["price"] = ["price"],
    };

    private static readonly string[] OnSiteWords = ["im salon", "im spa", "im studio", "vor ort", "barzahlung", "nicht bezahlt", "unbezahlt", "noch offen", "noch zu zahlen",
        "pay at", "pay in", "pay on", "on site", "on-site", "at the salon", "in salon", "to be paid", "unpaid", "not paid"];

    private static readonly string[] PrepaidWords = ["bezahlt", "treatwell pay", "vorab", "vorauszahlung", "prepaid", "paid", "pre-paid"];

    private static readonly string[] CancelWords = ["storniert", "stornierung", "abgesagt", "absage", "cancelled", "canceled", "cancellation"];
    private static readonly string[] ChangeWords = ["geändert", "änderung", "verschoben", "umgebucht", "rescheduled", "changed", "amended", "updated"];
    // Nur diese Bezeichnungen meinen sicher eine Buchung; „Referenz“ oder „Bestellnummer“ allein stehen auch auf Rechnungen.
    private static readonly string[] BookingNumberLabels = ["buchungsnummer", "buchungsreferenz", "buchungs-id", "buchungs-nr", "reservierungsnummer",
        "booking reference", "booking number", "booking id", "reservation number"];

    private static readonly string[] CancelStatus = ["storniert", "abgesagt", "cancelled", "canceled"];
    private static readonly string[] ChangeStatus = ["geändert", "verschoben", "umgebucht", "rescheduled", "changed", "amended", "updated"];
    private static readonly CultureInfo[] Cultures = [CultureInfo.GetCultureInfo("de-AT"), CultureInfo.GetCultureInfo("de-DE"), CultureInfo.GetCultureInfo("en-GB")];

    /// <summary>Text der Mail: HTML (Tabellenzellen, Listen, Absätze) wird zu Zeilen „Bezeichnung: Wert“, Skripte und Formatvorlagen fallen weg; Text bleibt unverändert.</summary>
    public static string PlainText(string body) => LooksLikeHtml().IsMatch(body) ? Mailboxes.MimeMail.HtmlToText(body) : body;

    private static readonly string[] StatusLabels = ["status", "buchungsstatus", "booking status", "art", "action"];

    /// <summary>Zerlegt die Mail; <c>null</c>, wenn keine Buchungsnummer zu finden ist.</summary>
    public static PlatformMailBooking? Parse(string subject, string body) => Parse(body, KindOf(subject, body));

    /// <summary>Allgemeiner Teil für jedes Portal: die Felder aus „Bezeichnung: Wert“; die Art der Mail bestimmt der Aufrufer.</summary>
    internal static PlatformMailBooking? Parse(string body, InboundMailKind kind)
    {
        body = PlainText(body);
        var fields = new Dictionary<string, string>();
        var payments = new List<string>();
        foreach (var (label, value) in Lines(body))
        {
            var key = Labels.FirstOrDefault(l => l.Value.Contains(label)).Key;
            if (key == "payment")
            {
                payments.Add(value);
            }
            else if (key is not null && !fields.ContainsKey(key))
            {
                fields[key] = value;
            }
        }

        if (!fields.TryGetValue("reference", out var reference) || reference.Length == 0)
        {
            return null;
        }

        var date = fields.TryGetValue("date", out var d) ? ParseDate(d) : null;
        var time = fields.TryGetValue("time", out var t) ? ParseTime(t) : null;
        // Manche Mails schreiben Datum und Uhrzeit in eine Zeile („Termin: 01.03.2027, 10:00 Uhr“).
        time ??= d is null ? null : ParseTime(d);

        return new PlatformMailBooking(
            kind,
            reference.TrimStart('#').Trim(),
            date,
            time,
            fields.GetValueOrDefault("service"),
            fields.GetValueOrDefault("staff"),
            fields.GetValueOrDefault("customer"),
            fields.GetValueOrDefault("email"),
            fields.GetValueOrDefault("phone"),
            fields.GetValueOrDefault("venue"),
            payments.Select(PaymentOf).FirstOrDefault(p => p != PlatformPayment.None),
            ParseMoney(fields.GetValueOrDefault("total") ?? fields.GetValueOrDefault("price")));
    }

    /// <summary>
    /// Neu, geändert oder abgesagt. Absage und Änderung nur eindeutig: ein Statusfeld, das genau so lautet, oder ein Betreff, der mit der
    /// Formel beginnt. Eine Fußzeile („Stornierung kostenlos bis …“) oder eine Notiz des Gasts macht aus einer Buchung keine Absage.
    /// </summary>
    public static InboundMailKind KindOf(string subject, string body)
    {
        if (BookingNumbers(subject, body).Count > 1)
        {
            return InboundMailKind.TreatwellBooking;
        }

        var status = KindByStatus(body);
        var formula = KindBySubject(subject);
        return status == InboundMailKind.TreatwellCancellation || formula == InboundMailKind.TreatwellCancellation
            ? InboundMailKind.TreatwellCancellation
            : status ?? formula ?? InboundMailKind.TreatwellBooking;
    }

    /// <summary>Absage oder Änderung laut Statusfeld; <c>null</c>, wenn keines genau so lautet.</summary>
    internal static InboundMailKind? KindByStatus(string body)
    {
        var values = StatusValues(body).ToList();
        return values.Any(v => CancelStatus.Contains(v)) ? InboundMailKind.TreatwellCancellation
            : values.Any(v => ChangeStatus.Contains(v)) ? InboundMailKind.TreatwellChange
            : null;
    }

    private static InboundMailKind? KindBySubject(string subject)
    {
        var bare = MailIntakeProcessor.BareSubject(subject);
        return Excused(bare) ? null
            : CancelSubject().IsMatch(bare) ? InboundMailKind.TreatwellCancellation
            : ChangeSubject().IsMatch(bare) ? InboundMailKind.TreatwellChange
            : null;
    }

    /// <summary>
    /// Ob irgendwo ohne Verneinung oder Frist von Absage oder Änderung die Rede ist. Zu schwach, um zu stornieren, aber Grund genug, nicht
    /// als neue Buchung zu übernehmen.
    /// </summary>
    internal static bool MentionsChange(string subject, string body) =>
        PlainText(body).Split('\n').Prepend(subject)
            // Hier weiter als beim Stornieren: die Folge ist nur, dass die Rezeption prüft.
            .Where(line => !Excused(line) || (Cancelled().IsMatch(line) && !Hypothetical().IsMatch(line)))
            .Select(line => line.ToLowerInvariant())
            .Any(line => CancelWords.Concat(ChangeWords).Any(w => line.Contains(w, StringComparison.Ordinal)));

    // Verneinung oder Frist („kostenlose Stornierung bis …“), aber nicht, wenn die Zeile die Absage selbst als Ereignis nennt.
    private static bool Excused(string line) => Negation().IsMatch(line) && !CancelledEvent().IsMatch(line);

    /// <summary>Eine Erinnerung an eine bestehende Buchung ist keine neue.</summary>
    internal static bool IsReminder(string subject, string body) =>
        ReminderSubject().IsMatch(MailIntakeProcessor.BareSubject(subject)) || StatusValues(body).Any(v => v is "erinnerung" or "reminder");

    /// <summary>Die verschiedenen Buchungsnummern aus den beschrifteten Feldern, dazu eine abweichende gleicher Bauart aus dem Betreff.</summary>
    internal static HashSet<string> BookingNumbers(string subject, string body)
    {
        var numbers = Lines(Unquoted(body)).Where(l => BookingNumberLabels.Contains(l.Label))
            .Select(l => Normalized(l.Value.TrimStart('#'))).ToHashSet();
        var prefixes = numbers.Select(n => CodePrefix().Match(n).Value).Where(p => p.Length > 0).ToHashSet();
        numbers.UnionWith(Code().Matches(subject).Select(m => m.Value.ToUpperInvariant())
            .Where(code => prefixes.Contains(CodePrefix().Match(code).Value)));
        return numbers;
    }

    /// <summary>Buchungsnummer in Vergleichsform: Großbuchstaben, ohne Leerzeichen.</summary>
    internal static string Normalized(string reference) => string.Concat(reference.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>Beschriftete Angaben, die nur eine Buchung hat: Nummer, Datum, Uhrzeit und Leistung oder Gast. Zitate zählen nicht.</summary>
    internal static bool HasBookingFields(string body)
    {
        var text = Unquoted(body);
        return Lines(text).Any(l => BookingNumberLabels.Contains(l.Label))
            && Lines(text).Any(l => Labels["service"].Contains(l.Label) || (l.Label != "name" && Labels["customer"].Contains(l.Label)))
            && Parse(text, InboundMailKind.TreatwellBooking) is { Date: not null, Time: not null };
    }

    // Ohne Zeilen mit „>“ und ohne alles ab der Einleitung der früheren Nachricht.
    private static string Unquoted(string body) =>
        string.Join('\n', PlainText(body).Split('\n')
            .TakeWhile(line => !QuoteStart().IsMatch(line))
            .Where(line => !line.TrimStart().StartsWith('>')));

    // Die Werte der Statusfelder ohne Satzzeichen, z. B. „storniert“ aus „Status: Storniert.“.
    private static IEnumerable<string> StatusValues(string body) =>
        Lines(Unquoted(body)).Where(l => StatusLabels.Contains(l.Label)).Select(l => l.Value.Trim(' ', '.', '!', ',', ';', '*').ToLowerInvariant());

    private static IEnumerable<(string Label, string Value)> Lines(string text) =>
        text.Split('\n').Select(line => FieldLine().Match(line)).Where(m => m.Success)
            .Select(m => (m.Groups["label"].Value.Trim().ToLowerInvariant(), m.Groups["value"].Value.Trim()));

    /// <summary>„Online bezahlt (Treatwell Pay)“ ist vorab bezahlt, „Zahlung im Salon“ wird vor Ort bezahlt; alles andere bleibt unbekannt.</summary>
    public static PlatformPayment PaymentOf(string? value)
    {
        var text = value?.ToLowerInvariant() ?? "";
        return OnSiteWords.Any(w => text.Contains(w, StringComparison.Ordinal)) || BareWord().IsMatch(text) ? PlatformPayment.OnSite
            : PrepaidWords.Any(w => text.Contains(w, StringComparison.Ordinal)) ? PlatformPayment.Prepaid
            : PlatformPayment.None;
    }

    /// <summary>Betrag aus „35,00 €“, „€35.00“, „EUR 1.234,50“; <c>null</c>, wenn keiner zu lesen ist.</summary>
    public static decimal? ParseMoney(string? value)
    {
        if (value is null || Amount().Match(value) is not { Success: true } m)
        {
            return null;
        }

        var text = m.Value.Replace(" ", "", StringComparison.Ordinal);
        var last = text.LastIndexOfAny([',', '.']);
        if (last >= 0)
        {
            var decimals = text.Length - last - 1;
            var integer = text[..last].Replace(".", "", StringComparison.Ordinal).Replace(",", "", StringComparison.Ordinal);
            text = decimals is >= 1 and <= 2 ? $"{integer}.{text[(last + 1)..]}" : integer + text[(last + 1)..];
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var money) ? money : null;
    }

    private static DateOnly? ParseDate(string value)
    {
        if (NumericDate().Match(value) is { Success: true } n
            && DateOnly.TryParseExact(n.Value, ["d.M.yyyy", "dd.MM.yyyy", "yyyy-MM-dd", "d/M/yyyy", "dd/MM/yyyy"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var numeric))
        {
            return numeric;
        }

        // „Montag, 1. März 2027“ oder „Monday, 1 March 2027“: Wochentag und Uhrzeit abschneiden.
        var cleaned = WeekdayPrefix().Replace(value, "");
        cleaned = TimeSuffix().Replace(cleaned, "").Trim().TrimEnd(',');
        foreach (var culture in Cultures)
        {
            if (DateTime.TryParse(cleaned, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
            {
                return DateOnly.FromDateTime(parsed);
            }
        }

        return null;
    }

    private static TimeOnly? ParseTime(string value) =>
        Clock().Match(value) is { Success: true } m
        && int.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture) is var h and <= 23
        && int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture) is var min and <= 59
            ? new TimeOnly(h, min)
            : null;

    [GeneratedRegex(@"^\s*\**\s*(?<label>[\p{L}][\p{L} /:\-&]{1,30}?)\s*\**\s*:\s*\**\s*(?<value>.+?)\s*$")]
    private static partial Regex FieldLine();

    [GeneratedRegex(@"\b(nicht|not|kostenlos\w*|free|bis|until)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negation();

    // „wurde kostenlos storniert“; „kann kostenlos storniert werden“ und „wurde nicht storniert“ sind keine Ereignisse.
    [GeneratedRegex(@"\b(wurde|ist|was|is|has been)\s+((kostenlos|kostenfrei|free of charge|for free)\s+)?(storniert|abgesagt|cancell?ed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CancelledEvent();

    [GeneratedRegex(@"\b(storniert|abgesagt|cancell?ed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cancelled();

    [GeneratedRegex(@"\b(nicht|not|kann|können|can|may|wird|werden|be|wenn|falls|if)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Hypothetical();

    [GeneratedRegex(@"^((buchungs)?(stornierung|absage|cancell?ation)(\s*:|\s+(der|ihrer|einer)\s+(buchung|reservierung)|\s+(des|eines|ihres)\s+termins)"
        + @"|(storniert|abgesagt|cancell?ed)\s*:"
        + @"|((ihre|eine|die|der|your|the|a)\s+)?(buchung|termin|reservierung|booking|appointment|reservation)(\s+#?[\w-]*\d[\w-]*)?"
        + @"(\s+(wurde|ist|was|is|has been))?(\s+(kostenlos|kostenfrei))?\s+(storniert|abgesagt|cancell?ed)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex CancelSubject();

    [GeneratedRegex(@"^((buchungs)?(änderung|verschiebung|umbuchung)(\s*:|\s+(der|ihrer|einer)\s+(buchung|reservierung)|\s+(des|eines|ihres)\s+termins)"
        + @"|(geändert|verschoben|umgebucht|rescheduled|changed|amended|updated)\s*:"
        + @"|((ihre|eine|die|der|your|the|a)\s+)?(buchung|termin|reservierung|booking|appointment|reservation)(\s+#?[\w-]*\d[\w-]*)?"
        + @"(\s+(wurde|ist|was|is|has been))?\s+(geändert|verschoben|umgebucht|rescheduled|changed|amended|updated)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex ChangeSubject();

    [GeneratedRegex(@"^(erinnerung|reminder)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReminderSubject();

    [GeneratedRegex(@"\b[A-Z]{2,5}-?\d{3,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Code();

    [GeneratedRegex(@"^[A-Z]{2,5}-?(?=\d{3,}$)")]
    private static partial Regex CodePrefix();

    [GeneratedRegex(@"^\s*(am\s.+\sschrieb\b.*|on\s.+\swrote\s*:.*|-{3,}\s*(original|ursprüngliche).*)$", RegexOptions.IgnoreCase)]
    private static partial Regex QuoteStart();

    [GeneratedRegex(@"</?\s*(html|body|table|tr|td|p|div|br|ul|li|span|strong|a)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LooksLikeHtml();

    [GeneratedRegex(@"\bbar\b")]
    private static partial Regex BareWord();

    [GeneratedRegex(@"\d[\d.,\s]*\d|\d")]
    private static partial Regex Amount();

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}|\d{1,2}[./]\d{1,2}[./]\d{4}")]
    private static partial Regex NumericDate();

    [GeneratedRegex(@"^\s*[\p{L}]+,\s*")]
    private static partial Regex WeekdayPrefix();

    [GeneratedRegex(@"(?:,|\bum\b|\bat\b)?\s*\d{1,2}[:.]\d{2}.*$")]
    private static partial Regex TimeSuffix();

    [GeneratedRegex(@"(?<!\d)(?<h>\d{1,2})[:.](?<m>\d{2})(?!\d|\.\d)")]
    private static partial Regex Clock();
}
