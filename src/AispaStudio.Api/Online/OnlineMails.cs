using System.Globalization;
using AispaStudio.Api.Mail;
using AispaStudio.Api.Scheduling;
using AispaStudio.Contracts;

namespace AispaStudio.Api.Online;

/// <summary>
/// Texte der Mails aus dem Kundenbereich auf Deutsch, Englisch, Französisch oder Italienisch (<see cref="OnlineLanguage"/>).
/// Bewusst schlicht: Text zuerst, gut vorlesbar.
/// </summary>
internal static class OnlineMails
{
    /// <summary>Standort mit Anschrift und Telefon, soweit gepflegt, eine Angabe je Zeile.</summary>
    public static string Place(OnlineAppointment appointment)
    {
        var c = appointment.LocationContact;
        var town = string.Join(" ", new[] { c.PostalCode, c.City }.Where(x => !string.IsNullOrEmpty(x)));
        return string.Join("\n", new[] { appointment.LocationName, c.Street, town, c.Phone }.Where(x => !string.IsNullOrEmpty(x)));
    }

    /// <summary>
    /// Zeile „Anreise“ der Terminbestätigung: der Anreise-Text des Standorts und, wenn eine Anschrift gepflegt ist, der Link zur Routenplanung (Ziel: die Anschrift, Start:
    /// der Standort des Geräts, den die Karten-App selbst erfragt). Ohne Anreise-Text entfällt der Abschnitt ganz.
    /// </summary>
    public static string Route(OnlineAppointment appointment, string lang)
    {
        var c = appointment.LocationContact;
        if (string.IsNullOrWhiteSpace(c.Directions))
        {
            return "";
        }

        var (directions, plan) = lang switch
        {
            "en" => ("Getting here", "Plan your route"),
            "fr" => ("Accès", "Planifier l’itinéraire"),
            "it" => ("Come arrivare", "Pianifica il percorso"),
            _ => ("Anreise", "Route planen"),
        };
        var town = string.Join(" ", new[] { c.PostalCode, c.City }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var destination = string.Join(", ", new[] { c.Street, town }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var link = destination.Length == 0 ? "" : $"\n{plan}: https://www.google.com/maps/dir/?api=1&destination={Uri.EscapeDataString(destination)}";
        return $"\n\n{directions}: {c.Directions.Trim()}{link}";
    }

    public static OutgoingMail LinkCode(string to, string code, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Your confirmation code: {code}",
            $"Your code to connect or disconnect a sign-in with Google or Apple is: {code}\n\nIt is valid for 10 minutes. If you did not request it, do not pass it on."),
        "fr" => new(to, $"Votre code de confirmation : {code}",
            $"Votre code pour associer ou dissocier une connexion Google ou Apple est : {code}\n\nIl est valable 10 minutes. Si vous ne l’avez pas demandé, ne le communiquez à personne."),
        "it" => new(to, $"Il suo codice di conferma: {code}",
            $"Il suo codice per collegare o scollegare un accesso con Google o Apple è: {code}\n\nÈ valido per 10 minuti. Se non l’ha richiesto, non lo comunichi a nessuno."),
        _ => new(to, $"Ihr Bestätigungscode: {code}",
            $"Ihr Code, um eine Anmeldung mit Google oder Apple zu verbinden oder zu lösen: {code}\n\nEr gilt 10 Minuten. Falls Sie ihn nicht angefordert haben, geben Sie ihn nicht weiter."),
    };

    public static OutgoingMail CurrentAddressCode(string to, string code, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Your confirmation code: {code}",
            $"Your code to replace the e-mail address of your customer account is: {code}\n\nIt is valid for 10 minutes. If you did not request it, do not pass it on."),
        "fr" => new(to, $"Votre code de confirmation : {code}",
            $"Votre code pour remplacer l’adresse e-mail de votre compte client est : {code}\n\nIl est valable 10 minutes. Si vous ne l’avez pas demandé, ne le communiquez à personne."),
        "it" => new(to, $"Il suo codice di conferma: {code}",
            $"Il suo codice per sostituire l’indirizzo e-mail del suo account cliente è: {code}\n\nÈ valido per 10 minuti. Se non l’ha richiesto, non lo comunichi a nessuno."),
        _ => new(to, $"Ihr Bestätigungscode: {code}",
            $"Ihr Code, um die E-Mail-Adresse Ihres Kundenkontos zu ersetzen: {code}\n\nEr gilt 10 Minuten. Falls Sie ihn nicht angefordert haben, geben Sie ihn nicht weiter."),
    };

    public static OutgoingMail ContactCode(string to, string code, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Your confirmation code: {code}",
            $"Your code to confirm this e-mail address for your customer account is: {code}\n\nIt is valid for 10 minutes. If you did not request it, you can ignore this email."),
        "fr" => new(to, $"Votre code de confirmation : {code}",
            $"Votre code pour confirmer cette adresse e-mail pour votre compte client est : {code}\n\nIl est valable 10 minutes. Si vous ne l’avez pas demandé, vous pouvez ignorer cet e-mail."),
        "it" => new(to, $"Il suo codice di conferma: {code}",
            $"Il suo codice per confermare questo indirizzo e-mail per il suo account cliente è: {code}\n\nÈ valido per 10 minuti. Se non l’ha richiesto, può ignorare questa e-mail."),
        _ => new(to, $"Ihr Bestätigungscode: {code}",
            $"Ihr Code, um diese E-Mail-Adresse für Ihr Kundenkonto zu bestätigen: {code}\n\nEr gilt 10 Minuten. Falls Sie ihn nicht angefordert haben, können Sie diese Mail ignorieren."),
    };

    public static OutgoingMail LinkAdded(string to, string provider, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Sign-in with {provider} connected",
            $"You can now sign in to your customer account with {provider}. If this was not you, sign in with a code by e-mail and disconnect it under “My appointments”."),
        "fr" => new(to, $"Connexion {provider} associée",
            $"Vous pouvez désormais vous connecter à votre compte client avec {provider}. Si ce n’était pas vous, connectez-vous avec un code par e-mail et dissociez-la sous « Mes rendez-vous »."),
        "it" => new(to, $"Accesso con {provider} collegato",
            $"Ora può accedere al suo account cliente con {provider}. Se non è stato lei, acceda con un codice via e-mail e lo scolleghi in «I miei appuntamenti»."),
        _ => new(to, $"Anmeldung mit {provider} verbunden",
            $"Sie können sich jetzt mit {provider} in Ihrem Kundenkonto anmelden. Waren Sie das nicht, melden Sie sich mit einem Code per Mail an und lösen die Verbindung unter „Meine Termine“."),
    };

    public static OutgoingMail LinkRemoved(string to, string provider, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Sign-in with {provider} disconnected",
            $"{provider} is no longer connected to your customer account. You can still sign in with a code by e-mail."),
        "fr" => new(to, $"Connexion {provider} dissociée",
            $"{provider} n’est plus associée à votre compte client. Vous pouvez toujours vous connecter avec un code par e-mail."),
        "it" => new(to, $"Accesso con {provider} scollegato",
            $"{provider} non è più collegato al suo account cliente. Può sempre accedere con un codice via e-mail."),
        _ => new(to, $"Anmeldung mit {provider} gelöst",
            $"{provider} ist nicht mehr mit Ihrem Kundenkonto verbunden. Mit einem Code per Mail melden Sie sich weiterhin an."),
    };

    public static OutgoingMail ContactChanged(string to, string address, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, "New address for your customer account",
            $"Your customer account now uses {address}. If this was not you, please call us."),
        "fr" => new(to, "Nouvelle adresse de votre compte client",
            $"Votre compte client utilise désormais {address}. Si ce n’était pas vous, veuillez nous appeler."),
        "it" => new(to, "Nuovo indirizzo del suo account cliente",
            $"Il suo account cliente ora usa {address}. Se non è stato lei, ci chiami."),
        _ => new(to, "Neue Adresse für Ihr Kundenkonto",
            $"Ihr Kundenkonto nutzt jetzt {address}. Waren Sie das nicht, rufen Sie uns bitte an."),
    };

    public static OutgoingMail SignInCode(string to, string code, string? language) => GuestLanguage.Normalize(language) switch
    {
        "en" => new(to, $"Your sign-in code: {code}",
            $"""
             Your sign-in code is: {code}

             It is valid for 10 minutes. If you did not request it, you can ignore this email.
             """),
        "fr" => new(to, $"Votre code de connexion : {code}",
            $"""
             Votre code de connexion est : {code}

             Il est valable 10 minutes. Si vous ne l’avez pas demandé, vous pouvez ignorer cet e-mail.
             """),
        "it" => new(to, $"Il suo codice di accesso: {code}",
            $"""
             Il suo codice di accesso è: {code}

             È valido per 10 minuti. Se non l’ha richiesto, può ignorare questa e-mail.
             """),
        _ => new(to, $"Ihr Anmeldecode: {code}",
            $"""
             Ihr Anmeldecode lautet: {code}

             Er gilt 10 Minuten. Falls Sie ihn nicht angefordert haben, können Sie diese Mail ignorieren.
             """),
    };

    public static OutgoingMail Confirmation(
        string to, GuestName guest, OnlineAppointment appointment, string manageUrl, string anamnesisUrl, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(appointment.Start, appointment.TimeZone, lang);
        var deadline = Format(appointment.CancellableUntil, appointment.TimeZone, lang);
        var price = appointment.Price.ToString("0.00", OnlineLanguage.Culture(lang));
        var card = DepositText(appointment, deadline, manageUrl, lang) + CardText(appointment, deadline, manageUrl, lang);
        var hint = appointment.GuestHint is { } h ? $"{h}\n\n" : "";
        // Ist die Stornofrist schon beim Buchen vorbei, steht kein Datum in der Vergangenheit da.
        var view = (lang, appointment.CanCancel) switch
        {
            ("en", true) => $"View or cancel your appointment (online until {deadline}):",
            ("en", false) => "View your appointment:",
            ("fr", true) => $"Consulter ou annuler votre rendez-vous (en ligne jusqu’au {deadline}) :",
            ("fr", false) => "Consulter votre rendez-vous :",
            ("it", true) => $"Visualizzare o annullare l’appuntamento (online fino a {deadline}):",
            ("it", false) => "Visualizzare l’appuntamento:",
            (_, true) => $"Termin ansehen oder stornieren (online bis {deadline} Uhr):",
            _ => "Termin ansehen:",
        };
        return lang switch
        {
            "en" => new(to, $"Booking confirmed: {appointment.TreatmentName} on {when}",
                $"""
                 Hello {guest.FirstName},

                 your appointment is booked:

                 {appointment.TreatmentName}
                 {when}
                 {Place(appointment)}
                 {price} {appointment.Currency}{Route(appointment, lang)}

                 {hint}Please fill in the short health questionnaire before your visit:
                 {anamnesisUrl}

                 {card}{view}
                 {manageUrl}

                 We look forward to seeing you.
                 """),
            "fr" => new(to, $"Rendez-vous confirmé : {appointment.TreatmentName} le {when}",
                $"""
                 Bonjour {guest.FirstName},

                 Votre rendez-vous est réservé :

                 {appointment.TreatmentName}
                 {when}
                 {Place(appointment)}
                 {price} {appointment.Currency}{Route(appointment, lang)}

                 {hint}Merci de remplir le court questionnaire de santé avant votre visite :
                 {anamnesisUrl}

                 {card}{view}
                 {manageUrl}

                 Nous nous réjouissons de vous accueillir.
                 """),
            "it" => new(to, $"Appuntamento confermato: {appointment.TreatmentName}, {when}",
                $"""
                 Buongiorno {guest.FirstName},

                 il suo appuntamento è prenotato:

                 {appointment.TreatmentName}
                 {when}
                 {Place(appointment)}
                 {price} {appointment.Currency}{Route(appointment, lang)}

                 {hint}Prima della visita la preghiamo di compilare il breve questionario sulla salute:
                 {anamnesisUrl}

                 {card}{view}
                 {manageUrl}

                 Saremo lieti di accoglierla.
                 """),
            _ => new(to, $"Termin bestätigt: {appointment.TreatmentName} am {when}",
                $"""
                 Guten Tag {guest.GreetingName},

                 Ihr Termin ist gebucht:

                 {appointment.TreatmentName}
                 {when} Uhr
                 {Place(appointment)}
                 {price} {appointment.Currency}{Route(appointment, lang)}

                 {hint}Bitte füllen Sie vor Ihrem Besuch den kurzen Gesundheitsfragebogen aus:
                 {anamnesisUrl}

                 {card}{view}
                 {manageUrl}

                 Wir freuen uns auf Sie.
                 """),
        };
    }

    public static OutgoingMail Cancelled(string to, GuestName guest, OnlineAppointment appointment, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(appointment.Start, appointment.TimeZone, lang);
        return lang switch
        {
            "en" => new(to, $"Appointment cancelled: {appointment.TreatmentName} on {when}",
                $"""
                 Hello {guest.FirstName},

                 your appointment "{appointment.TreatmentName}" on {when} at {appointment.LocationName} has been cancelled.
                 """),
            "fr" => new(to, $"Rendez-vous annulé : {appointment.TreatmentName} le {when}",
                $"""
                 Bonjour {guest.FirstName},

                 Votre rendez-vous « {appointment.TreatmentName} » du {when} ({appointment.LocationName}) a été annulé.
                 """),
            "it" => new(to, $"Appuntamento annullato: {appointment.TreatmentName}, {when}",
                $"""
                 Buongiorno {guest.FirstName},

                 il suo appuntamento «{appointment.TreatmentName}» presso {appointment.LocationName}, previsto per {when}, è stato annullato.
                 """),
            _ => new(to, $"Termin storniert: {appointment.TreatmentName} am {when}",
                $"""
                 Guten Tag {guest.GreetingName},

                 Ihr Termin „{appointment.TreatmentName}“ am {when} Uhr in {appointment.LocationName} ist storniert.
                 """),
        };
    }

    public static OutgoingMail Moved(string to, GuestName guest, OnlineAppointment appointment, string manageUrl, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(appointment.Start, appointment.TimeZone, lang);
        return lang switch
        {
            "en" => new(to, $"Appointment moved: {appointment.TreatmentName} on {when}",
                $"""
                 Hello {guest.FirstName},

                 your appointment "{appointment.TreatmentName}" at {appointment.LocationName} is now on {when}.

                 View, confirm or cancel your appointment:
                 {manageUrl}
                 """),
            "fr" => new(to, $"Rendez-vous déplacé : {appointment.TreatmentName} le {when}",
                $"""
                 Bonjour {guest.FirstName},

                 Votre rendez-vous « {appointment.TreatmentName} » ({appointment.LocationName}) a lieu désormais le {when}.

                 Consulter, confirmer ou annuler votre rendez-vous :
                 {manageUrl}
                 """),
            "it" => new(to, $"Appuntamento spostato: {appointment.TreatmentName}, {when}",
                $"""
                 Buongiorno {guest.FirstName},

                 il suo appuntamento «{appointment.TreatmentName}» presso {appointment.LocationName} è ora previsto per {when}.

                 Visualizzare, confermare o annullare l’appuntamento:
                 {manageUrl}
                 """),
            _ => new(to, $"Termin verschoben: {appointment.TreatmentName} am {when}",
                $"""
                 Guten Tag {guest.GreetingName},

                 Ihr Termin „{appointment.TreatmentName}“ in {appointment.LocationName} ist jetzt am {when} Uhr.

                 Termin ansehen, bestätigen oder absagen:
                 {manageUrl}
                 """),
        };
    }

    public static OutgoingMail WaitlistJoined(string to, GuestName guest, WaitlistEntryDto entry, string manageUrl, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var range = Range(entry, lang);
        return lang switch
        {
            "en" => new(to, $"You are on the waiting list: {entry.TreatmentName}",
                $"""
                 Hello {guest.FirstName},

                 you are on the waiting list for "{entry.TreatmentName}" at {entry.LocationName}, {range}.
                 As soon as an appointment becomes available, we will email you. Whoever books first gets it.

                 View or leave the waiting list:
                 {manageUrl}
                 """),
            "fr" => new(to, $"Vous êtes sur la liste d’attente : {entry.TreatmentName}",
                $"""
                 Bonjour {guest.FirstName},

                 Vous figurez sur la liste d’attente pour « {entry.TreatmentName} » ({entry.LocationName}), {range}.
                 Dès qu’un rendez-vous se libère, nous vous écrivons. Il revient à la première personne qui réserve.

                 Consulter votre inscription ou quitter la liste d’attente :
                 {manageUrl}
                 """),
            "it" => new(to, $"È in lista d’attesa: {entry.TreatmentName}",
                $"""
                 Buongiorno {guest.FirstName},

                 è in lista d’attesa per «{entry.TreatmentName}» presso {entry.LocationName}, {range}.
                 Non appena si libera un appuntamento, le scriveremo. L’appuntamento va alla prima persona che prenota.

                 Visualizzare l’iscrizione o uscire dalla lista d’attesa:
                 {manageUrl}
                 """),
            _ => new(to, $"Sie stehen auf der Warteliste: {entry.TreatmentName}",
                $"""
                 Guten Tag {guest.GreetingName},

                 Sie stehen auf der Warteliste für „{entry.TreatmentName}“ in {entry.LocationName}, {range}.
                 Sobald ein Termin frei wird, schreiben wir Ihnen. Wer zuerst bucht, bekommt ihn.

                 Eintrag ansehen oder austragen:
                 {manageUrl}
                 """),
        };
    }

    public static OutgoingMail WaitlistOffer(
        string to, GuestName guest, string treatmentName, string locationName, string timeZone,
        IReadOnlyList<DateTimeOffset> times, string bookUrl, string manageUrl, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var zone = LocalTime.Zone(timeZone);
        var culture = OnlineLanguage.Culture(lang);
        var day = TimeZoneInfo.ConvertTime(times[0], zone).ToString(lang == "de" ? "dddd, d. MMMM yyyy" : lang == "en" ? "dddd, d MMMM yyyy" : "dddd d MMMM yyyy", culture);
        var list = string.Join(", ", times.Select(t => TimeZoneInfo.ConvertTime(t, zone).ToString("HH:mm", culture)));
        return lang switch
        {
            "en" => new(to, $"Appointment available: {treatmentName} on {day}",
                $"""
                 Hello {guest.FirstName},

                 an appointment for "{treatmentName}" at {locationName} has become available on {day}.
                 Free times: {list}

                 Book now (whoever books first gets it):
                 {bookUrl}

                 Leave the waiting list:
                 {manageUrl}
                 """),
            "fr" => new(to, $"Rendez-vous disponible : {treatmentName} le {day}",
                $"""
                 Bonjour {guest.FirstName},

                 Un rendez-vous pour « {treatmentName} » ({locationName}) s’est libéré le {day}.
                 Horaires libres : {list}

                 Réserver maintenant (le rendez-vous revient à la première personne qui réserve) :
                 {bookUrl}

                 Quitter la liste d’attente :
                 {manageUrl}
                 """),
            "it" => new(to, $"Appuntamento disponibile: {treatmentName}, {day}",
                $"""
                 Buongiorno {guest.FirstName},

                 si è liberato un appuntamento per «{treatmentName}» presso {locationName}: {day}.
                 Orari liberi: {list}

                 Prenotare ora (l’appuntamento va alla prima persona che prenota):
                 {bookUrl}

                 Uscire dalla lista d’attesa:
                 {manageUrl}
                 """),
            _ => new(to, $"Termin frei: {treatmentName} am {day}",
                $"""
                 Guten Tag {guest.GreetingName},

                 für „{treatmentName}“ in {locationName} ist am {day} ein Termin frei geworden.
                 Freie Zeiten: {list} Uhr

                 Jetzt buchen (wer zuerst bucht, bekommt den Termin):
                 {bookUrl}

                 Von der Warteliste austragen:
                 {manageUrl}
                 """),
        };
    }

    /// <summary>Absatz zur Ausfallgebühr in der Bestätigung, nur wenn der Standort eine Karte verlangt.</summary>
    private static string CardText(OnlineAppointment appointment, string deadline, string manageUrl, string lang)
    {
        if (appointment.CardGuarantee is not { } g)
        {
            return "";
        }

        var fee = g.FeeAmount.ToString("0.00", OnlineLanguage.Culture(lang));
        var hold = g.HoldUntil is { } until ? Format(until, appointment.TimeZone, lang) : null;
        var charge = $"{fee} {g.Currency}";
        var terms = (lang, appointment.CanCancel) switch
        {
            ("en", true) => $"No-show fee: if you do not come or cancel after {deadline}, we charge {charge} ({g.FeePercent} % of the price). ",
            ("en", false) => $"No-show fee: {DeadlinePassed(lang)} If you cancel or do not come, we charge {charge} ({g.FeePercent} % of the price). ",
            ("fr", true) => $"Frais d’annulation : en cas d’absence ou d’annulation après le {deadline}, nous facturons {charge} ({g.FeePercent} % du prix). ",
            ("fr", false) => $"Frais d’annulation : {DeadlinePassed(lang)} Si vous annulez ou ne venez pas, nous facturons {charge} ({g.FeePercent} % du prix). ",
            ("it", true) => $"Penale: in caso di mancata presentazione o di annullamento dopo il {deadline} addebitiamo {charge} ({g.FeePercent} % del prezzo). ",
            ("it", false) => $"Penale: {DeadlinePassed(lang)} Se annulla o non si presenta, addebitiamo {charge} ({g.FeePercent} % del prezzo). ",
            (_, true) => $"Ausfallgebühr: Wenn Sie nicht kommen oder nach {deadline} Uhr absagen, berechnen wir {charge} ({g.FeePercent} % des Preises). ",
            _ => $"Ausfallgebühr: {DeadlinePassed(lang)} Wenn Sie absagen oder nicht kommen, berechnen wir {charge} ({g.FeePercent} % des Preises). ",
        };
        return HoldText(hold, lang) + terms + lang switch
        {
            "en" => $"Please save a card for this; it is only charged in that case:\n{manageUrl}\n\n",
            "fr" => $"Merci d’enregistrer une carte à cet effet ; elle n’est débitée que dans ce cas :\n{manageUrl}\n\n",
            "it" => $"La preghiamo di registrare una carta; viene addebitata solo in questo caso:\n{manageUrl}\n\n",
            _ => $"Bitte hinterlegen Sie dafür eine Karte; belastet wird nur in diesem Fall:\n{manageUrl}\n\n",
        };
    }

    private static string DeadlinePassed(string lang) => lang switch
    {
        "en" => "The deadline for cancelling this appointment free of charge has already passed.",
        "fr" => "Le délai d’annulation gratuite de ce rendez-vous est déjà dépassé.",
        "it" => "Il termine per annullare gratuitamente questo appuntamento è già scaduto.",
        _ => "Die Frist für eine kostenlose Absage ist für diesen Termin schon abgelaufen.",
    };

    private static string HoldText(string? hold, string lang) => hold is null
        ? ""
        : lang switch
        {
            "en" => $"Please save the card by {hold}; otherwise the appointment will be cancelled automatically.\n",
            "fr" => $"Merci d’enregistrer la carte avant le {hold} ; sinon, le rendez-vous sera annulé automatiquement.\n",
            "it" => $"La preghiamo di registrare la carta entro il {hold}; altrimenti l’appuntamento verrà annullato automaticamente.\n",
            _ => $"Bitte hinterlegen Sie die Karte bis {hold} Uhr, sonst wird der Termin automatisch storniert.\n",
        };

    /// <summary>Absatz zur Anzahlung in der Bestätigung, nur wenn eine verlangt wird.</summary>
    private static string DepositText(OnlineAppointment appointment, string deadline, string manageUrl, string lang)
    {
        if (appointment.Deposit is not { } d)
        {
            return "";
        }

        var amount = d.Amount.ToString("0.00", OnlineLanguage.Culture(lang));
        var hold = d.PayUntil is { } until ? Format(until, appointment.TimeZone, lang) : null;
        var full = d.Percent >= 100;
        var holdText = hold is null
            ? ""
            : lang switch
            {
                "en" => $"Please pay by {hold}; otherwise the appointment will be cancelled automatically.\n",
                "fr" => $"Merci de payer avant le {hold} ; sinon, le rendez-vous sera annulé automatiquement.\n",
                "it" => $"La preghiamo di pagare entro il {hold}; altrimenti l’appuntamento verrà annullato automaticamente.\n",
                _ => $"Bitte bezahlen Sie bis {hold} Uhr, sonst wird der Termin automatisch storniert.\n",
            };
        var sum = $"{amount} {d.Currency}";
        var refund = (lang, appointment.CanCancel) switch
        {
            ("en", true) => $"If you cancel by {deadline}, you get it back; if you do not come or cancel later, it is kept. ",
            ("en", false) => $"{DeadlinePassed(lang)} If you cancel or do not come, the spa keeps the {(full ? "prepayment" : "deposit")} of {sum}. If the spa cancels, you get it back. ",
            ("fr", true) => $"En cas d’annulation avant le {deadline}, il vous est remboursé ; en cas d’absence ou d’annulation tardive, il est conservé. ",
            ("fr", false) => $"{DeadlinePassed(lang)} Si vous annulez ou ne venez pas, le spa conserve {(full ? "le prépaiement" : "l’acompte")} de {sum}. Si le spa annule, il vous est remboursé. ",
            ("it", true) => $"Se annulla entro il {deadline} le viene rimborsato; in caso di mancata presentazione o annullamento tardivo viene trattenuto. ",
            ("it", false) => $"{DeadlinePassed(lang)} Se annulla o non si presenta, la spa trattiene {(full ? "il pagamento anticipato" : "l’acconto")} di {sum}. Se annulla la spa, l’importo le viene rimborsato. ",
            (_, true) => $"Bei Absage bis {deadline} Uhr bekommen Sie sie zurück; wenn Sie nicht kommen oder später absagen, bleibt sie beim Spa. ",
            _ => $"{DeadlinePassed(lang)} Wenn Sie absagen oder nicht kommen, bleibt die {(full ? "Vorauszahlung" : "Anzahlung")} von {sum} beim Spa. Sagt das Spa ab, bekommen Sie sie zurück. ",
        };
        return holdText + lang switch
        {
            "en" => $"{(full ? "Prepayment" : "Deposit")}: {sum} ({d.Percent} % of the price), deducted from the price at the spa. {refund}Pay here:\n{manageUrl}\n\n",
            "fr" => $"{(full ? "Prépaiement" : "Acompte")} : {sum} ({d.Percent} % du prix), déduit du prix sur place. {refund}Payer ici :\n{manageUrl}\n\n",
            "it" => $"{(full ? "Pagamento anticipato" : "Acconto")}: {sum} ({d.Percent} % del prezzo), detratto dal prezzo in sede. {refund}Paghi qui:\n{manageUrl}\n\n",
            _ => $"{(full ? "Vorauszahlung" : "Anzahlung")}: {sum} ({d.Percent} % des Preises), wird im Spa vom Preis abgezogen. {refund}Hier bezahlen:\n{manageUrl}\n\n",
        };
    }

    /// <summary>Anzahlungsbeleg nach der Zahlung (Belegerteilung per Mail).</summary>
    public static OutgoingMail DepositReceived(
        string to, GuestName guest, string treatment, DateTimeOffset start, string timeZone, string location, decimal amount, string currency,
        int percent, string receipt, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(start, timeZone, lang);
        var sum = amount.ToString("0.00", OnlineLanguage.Culture(lang));
        var full = percent >= 100;
        return lang switch
        {
            "en" => new(to, $"{(full ? "Prepayment" : "Deposit")} received for {treatment}",
                $"""
                 Hello {guest.FirstName},

                 thank you, we have received your {(full ? "prepayment" : "deposit")} of {sum} {currency} for this appointment:

                 {treatment}
                 {when}
                 {location}

                 Receipt: {receipt}

                 It will be deducted from the price when you pay at the spa.
                 """),
            "fr" => new(to, $"{(full ? "Prépaiement" : "Acompte")} reçu pour {treatment}",
                $"""
                 Bonjour {guest.FirstName},

                 Merci, nous avons bien reçu votre {(full ? "prépaiement" : "acompte")} de {sum} {currency} pour ce rendez-vous :

                 {treatment}
                 {when}
                 {location}

                 Quittance : {receipt}

                 Il sera déduit du prix lors du paiement sur place.
                 """),
            "it" => new(to, $"{(full ? "Pagamento anticipato" : "Acconto")} ricevuto per {treatment}",
                $"""
                 Buongiorno {guest.FirstName},

                 grazie, abbiamo ricevuto {(full ? "il suo pagamento anticipato" : "il suo acconto")} di {sum} {currency} per questo appuntamento:

                 {treatment}
                 {when}
                 {location}

                 Ricevuta: {receipt}

                 Verrà detratto dal prezzo al momento del pagamento in sede.
                 """),
            _ => new(to, $"{(full ? "Vorauszahlung" : "Anzahlung")} erhalten: {treatment}",
                $"""
                 Guten Tag {guest.GreetingName},

                 danke, wir haben Ihre {(full ? "Vorauszahlung" : "Anzahlung")} von {sum} {currency} für diesen Termin erhalten:

                 {treatment}
                 {when} Uhr
                 {location}

                 Beleg: {receipt}

                 Beim Bezahlen im Spa ziehen wir sie vom Preis ab.
                 """),
        };
    }

    /// <summary>Der online gebuchte Termin wurde automatisch storniert, weil in der Frist keine Karte hinterlegt wurde.</summary>
    /// <summary>
    /// Erinnerung kurz vor Ablauf der Frist: Für den Termin fehlt noch die Karte für die Ausfallgebühr (oder mit <paramref name="deposit"/> die Anzahlung).
    /// Servicemail zur Buchung, keine Werbung.
    /// </summary>
    public static OutgoingMail HoldReminder(string to, GuestName guest, OnlineAppointment appointment, DateTimeOffset until, string manageUrl, string? language, bool deposit)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(appointment.Start, appointment.TimeZone, lang);
        var deadline = Format(until, appointment.TimeZone, lang);
        return lang switch
        {
            "en" => new(to, $"Please complete your booking: {appointment.TreatmentName} on {when}",
                $"""
                 Hello {guest.FirstName},

                 {(deposit ? "the deposit" : "the card for the no-show fee")} for your appointment "{appointment.TreatmentName}" on {when} at {appointment.LocationName} is still missing.

                 Please {(deposit ? "pay the deposit" : "save your card")} by {deadline}. Otherwise the appointment will be cancelled automatically; nothing will be charged.

                 {manageUrl}
                 """),
            "fr" => new(to, $"Merci de finaliser votre réservation : {appointment.TreatmentName} le {when}",
                $"""
                 Bonjour {guest.FirstName},

                 {(deposit ? "L’acompte" : "La carte pour les frais d’absence")} pour votre rendez-vous « {appointment.TreatmentName} » le {when} ({appointment.LocationName}) manque encore.

                 Merci {(deposit ? "de régler l’acompte" : "d’enregistrer votre carte")} avant le {deadline}. Sinon, le rendez-vous sera annulé automatiquement ; rien ne sera débité.

                 {manageUrl}
                 """),
            "it" => new(to, $"La preghiamo di completare la prenotazione: {appointment.TreatmentName}, {when}",
                $"""
                 Buongiorno {guest.FirstName},

                 per il suo appuntamento "{appointment.TreatmentName}" di {when} presso {appointment.LocationName} manca ancora {(deposit ? "l’acconto" : "la carta per la penale di mancata presentazione")}.

                 La preghiamo di {(deposit ? "versare l’acconto" : "registrare la carta")} entro {deadline}. In caso contrario l’appuntamento verrà annullato automaticamente; non verrà addebitato nulla.

                 {manageUrl}
                 """),
            _ => new(to, $"Bitte Buchung abschließen: {appointment.TreatmentName} am {when}",
                $"""
                 Guten Tag {guest.GreetingName},

                 für Ihren Termin „{appointment.TreatmentName}“ am {when} in {appointment.LocationName} fehlt noch {(deposit ? "die Anzahlung" : "die Karte für die Ausfallgebühr")}.

                 Bitte {(deposit ? "bezahlen Sie die Anzahlung" : "hinterlegen Sie die Karte")} bis {deadline}. Sonst wird der Termin automatisch storniert; es wird nichts abgebucht.

                 {manageUrl}
                 """),
        };
    }

    public static OutgoingMail Released(string to, GuestName guest, OnlineAppointment appointment, string bookUrl, string? language, bool deposit = false)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(appointment.Start, appointment.TimeZone, lang);
        if (deposit)
        {
            return ReleasedUnpaid(to, guest, appointment, when, bookUrl, lang);
        }

        return lang switch
        {
            "en" => new(to, $"Appointment cancelled automatically: {appointment.TreatmentName} on {when}",
                $"""
                 Hello {guest.FirstName},

                 no card was saved for your appointment "{appointment.TreatmentName}" on {when} at {appointment.LocationName}, so the appointment was cancelled automatically. Nothing was charged.

                 You are welcome to book again:
                 {bookUrl}
                 """),
            "fr" => new(to, $"Rendez-vous annulé automatiquement : {appointment.TreatmentName} le {when}",
                $"""
                 Bonjour {guest.FirstName},

                 Aucune carte n’ayant été enregistrée pour votre rendez-vous « {appointment.TreatmentName} » du {when} ({appointment.LocationName}), le rendez-vous a été annulé automatiquement. Rien n’a été débité.

                 Vous pouvez réserver à nouveau :
                 {bookUrl}
                 """),
            "it" => new(to, $"Appuntamento annullato automaticamente: {appointment.TreatmentName}, {when}",
                $"""
                 Buongiorno {guest.FirstName},

                 per il suo appuntamento «{appointment.TreatmentName}» presso {appointment.LocationName}, previsto per {when}, non è stata registrata alcuna carta, quindi l’appuntamento è stato annullato automaticamente. Non è stato addebitato nulla.

                 Può prenotare di nuovo qui:
                 {bookUrl}
                 """),
            _ => new(to, $"Termin automatisch storniert: {appointment.TreatmentName} am {when}",
                $"""
                 Guten Tag {guest.GreetingName},

                 für Ihren Termin „{appointment.TreatmentName}“ am {when} Uhr in {appointment.LocationName} wurde keine Karte hinterlegt. Der Termin wurde deshalb automatisch storniert; abgebucht wurde nichts.

                 Gerne können Sie neu buchen:
                 {bookUrl}
                 """),
        };
    }

    private static OutgoingMail ReleasedUnpaid(string to, GuestName guest, OnlineAppointment appointment, string when, string bookUrl, string lang) => lang switch
    {
        "en" => new(to, $"Appointment cancelled automatically: {appointment.TreatmentName} on {when}",
            $"""
             Hello {guest.FirstName},

             the deposit for your appointment "{appointment.TreatmentName}" on {when} at {appointment.LocationName} was not paid, so the appointment was cancelled automatically. Nothing was charged.

             You are welcome to book again:
             {bookUrl}
             """),
        "fr" => new(to, $"Rendez-vous annulé automatiquement : {appointment.TreatmentName} le {when}",
            $"""
             Bonjour {guest.FirstName},

             L’acompte pour votre rendez-vous « {appointment.TreatmentName} » du {when} ({appointment.LocationName}) n’ayant pas été payé, le rendez-vous a été annulé automatiquement. Rien n’a été débité.

             Vous pouvez réserver à nouveau :
             {bookUrl}
             """),
        "it" => new(to, $"Appuntamento annullato automaticamente: {appointment.TreatmentName}, {when}",
            $"""
             Buongiorno {guest.FirstName},

             l’acconto per il suo appuntamento «{appointment.TreatmentName}» presso {appointment.LocationName}, previsto per {when}, non è stato pagato, quindi l’appuntamento è stato annullato automaticamente. Non è stato addebitato nulla.

             Può prenotare di nuovo qui:
             {bookUrl}
             """),
        _ => new(to, $"Termin automatisch storniert: {appointment.TreatmentName} am {when}",
            $"""
             Guten Tag {guest.GreetingName},

             die Anzahlung für Ihren Termin „{appointment.TreatmentName}“ am {when} Uhr in {appointment.LocationName} wurde nicht bezahlt. Der Termin wurde deshalb automatisch storniert; abgebucht wurde nichts.

             Gerne können Sie neu buchen:
             {bookUrl}
             """),
    };

    /// <summary>
    /// Die Rezeption bittet nach einer Buchung am Telefon oder vor Ort, eine Karte für die Ausfallgebühr zu hinterlegen. Zugestimmt
    /// wird erst auf der Seite hinter dem Link.
    /// </summary>
    /// <summary>Die Rezeption bittet um die Anzahlung für einen Termin, den sie gebucht hat; der Link führt zur Terminseite mit der Zahlung.</summary>
    public static OutgoingMail DepositRequest(
        string to, GuestName guest, string treatment, DateTimeOffset start, string timeZone, string location, decimal amount, string currency,
        int percent, string url, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(start, timeZone, lang);
        var sum = amount.ToString("0.00", OnlineLanguage.Culture(lang));
        return lang switch
        {
            "en" => new(to, $"Deposit for {treatment}",
                $"""
                 Hello {guest.FirstName},

                 for your appointment

                 {treatment}
                 {when}
                 {location}

                 we ask for a deposit of {sum} {currency} ({percent} % of the price). It is deducted when you pay for the treatment.

                 Pay the deposit:
                 {url}
                 """),
            "fr" => new(to, $"Acompte pour {treatment}",
                $"""
                 Bonjour {guest.FirstName},

                 pour votre rendez-vous

                 {treatment}
                 {when}
                 {location}

                 nous vous demandons un acompte de {sum} {currency} ({percent} % du prix). Il sera déduit lors du paiement du soin.

                 Régler l’acompte :
                 {url}
                 """),
            "it" => new(to, $"Acconto per {treatment}",
                $"""
                 Buongiorno {guest.FirstName},

                 per il suo appuntamento

                 {treatment}
                 {when}
                 {location}

                 le chiediamo un acconto di {sum} {currency} ({percent} % del prezzo). Verrà detratto al pagamento del trattamento.

                 Versare l’acconto:
                 {url}
                 """),
            _ => new(to, $"Anzahlung für {treatment}",
                $"""
                 Guten Tag {guest.GreetingName},

                 für Ihren Termin

                 {treatment}
                 {when}
                 {location}

                 bitten wir um eine Anzahlung von {sum} {currency} ({percent} % des Preises). Sie wird beim Bezahlen der Behandlung abgezogen.

                 Anzahlung bezahlen:
                 {url}
                 """),
        };
    }

    /// <summary>
    /// Behandlung für eine Mail an die buchende Person, wenn der Termin einem Gast ohne Namen gehört: „Massage – für Gast 2 Ihrer Buchung“.
    /// Die buchende Person zahlt für ihre Gäste ohne Namen (Auftraggeber, 18.11.2026).
    /// </summary>
    public static string ForGuest(string treatment, int? guest, string? language) => guest is not { } number ? treatment
        : GuestLanguage.Normalize(language) switch
        {
            "en" => $"{treatment} – for guest {number} of your booking",
            "fr" => $"{treatment} – pour l’invité {number} de votre réservation",
            "it" => $"{treatment} – per l’ospite {number} della sua prenotazione",
            _ => $"{treatment} – für Gast {number} Ihrer Buchung",
        };

    public static OutgoingMail CardRequest(
        string to, GuestName guest, string treatment, DateTimeOffset start, string timeZone, string location, decimal amount, string currency,
        int percent, int deadlineHours, bool deadlinePassed, string url, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(start, timeZone, lang);
        var fee = amount.ToString("0.00", OnlineLanguage.Culture(lang));
        // Wie die Zustimmungsseite: Eine schon abgelaufene Frist wird gesagt, nicht als künftige genannt.
        var condition = (lang, deadlinePassed) switch
        {
            ("en", false) => $"If you do not come or cancel less than {deadlineHours} hours beforehand,",
            ("en", true) => $"{DeadlinePassed(lang)} If you cancel or do not come,",
            ("fr", false) => $"En cas d’absence ou d’annulation moins de {deadlineHours} heures à l’avance,",
            ("fr", true) => $"{DeadlinePassed(lang)} Si vous annulez ou ne venez pas,",
            ("it", false) => $"In caso di mancata presentazione o di annullamento con meno di {deadlineHours} ore di anticipo",
            ("it", true) => $"{DeadlinePassed(lang)} Se annulla o non si presenta,",
            (_, false) => $"Wenn Sie nicht kommen oder weniger als {deadlineHours} Stunden vorher absagen,",
            _ => $"{DeadlinePassed(lang)} Wenn Sie absagen oder nicht kommen,",
        };
        return lang switch
        {
            "en" => new(to, $"Please save a card for {treatment}",
                $"""
                 Hello {guest.FirstName},

                 for your appointment

                 {treatment}
                 {when}
                 {location}

                 we ask you to save a card. {condition} we charge a no-show fee of {fee} {currency} ({percent} % of the price). Otherwise the card is not charged.

                 Agree and save a card:
                 {url}
                 """),
            "fr" => new(to, $"Merci d’enregistrer une carte pour {treatment}",
                $"""
                 Bonjour {guest.FirstName},

                 Pour votre rendez-vous

                 {treatment}
                 {when}
                 {location}

                 nous vous demandons d’enregistrer une carte. {condition} nous facturons des frais d’annulation de {fee} {currency} ({percent} % du prix). Sinon, la carte n’est pas débitée.

                 Accepter et enregistrer une carte :
                 {url}
                 """),
            "it" => new(to, $"Registri una carta per {treatment}",
                $"""
                 Buongiorno {guest.FirstName},

                 per il suo appuntamento

                 {treatment}
                 {when}
                 {location}

                 le chiediamo di registrare una carta. {condition} addebitiamo una penale di {fee} {currency} ({percent} % del prezzo). Altrimenti la carta non viene addebitata.

                 Accettare e registrare una carta:
                 {url}
                 """),
            _ => new(to, $"Bitte Karte hinterlegen: {treatment}",
                $"""
                 Guten Tag {guest.GreetingName},

                 für Ihren Termin

                 {treatment}
                 {when} Uhr
                 {location}

                 bitten wir Sie, eine Karte zu hinterlegen. {condition} berechnen wir eine Ausfallgebühr von {fee} {currency} ({percent} % des Preises). Sonst wird die Karte nicht belastet.

                 Zustimmen und Karte hinterlegen:
                 {url}
                 """),
        };
    }

    /// <summary>Beleg zur belasteten Ausfallgebühr (Belegerteilung per Mail).</summary>
    public static OutgoingMail NoShowFeeCharged(
        string to, GuestName guest, string treatment, DateTimeOffset start, string timeZone, string location, decimal amount, string currency,
        string receipt, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var when = Format(start, timeZone, lang);
        var fee = amount.ToString("0.00", OnlineLanguage.Culture(lang));
        return lang switch
        {
            "en" => new(to, $"No-show fee for {treatment}",
                $"""
                 Hello {guest.FirstName},

                 as agreed when booking, we have charged the no-show fee of {fee} {currency} to your saved card for this appointment:

                 {treatment}
                 {when}
                 {location}

                 Receipt: {receipt}

                 If you have any questions, please contact us.
                 """),
            "fr" => new(to, $"Frais d’annulation pour {treatment}",
                $"""
                 Bonjour {guest.FirstName},

                 Comme convenu lors de la réservation, nous avons débité les frais d’annulation de {fee} {currency} sur votre carte enregistrée pour ce rendez-vous :

                 {treatment}
                 {when}
                 {location}

                 Quittance : {receipt}

                 Pour toute question, n’hésitez pas à nous contacter.
                 """),
            "it" => new(to, $"Penale per {treatment}",
                $"""
                 Buongiorno {guest.FirstName},

                 come concordato alla prenotazione, abbiamo addebitato la penale di {fee} {currency} sulla sua carta registrata per questo appuntamento:

                 {treatment}
                 {when}
                 {location}

                 Ricevuta: {receipt}

                 Per qualsiasi domanda non esiti a contattarci.
                 """),
            _ => new(to, $"Ausfallgebühr für {treatment}",
                $"""
                 Guten Tag {guest.GreetingName},

                 wie bei der Buchung vereinbart, haben wir die Ausfallgebühr von {fee} {currency} für diesen Termin von Ihrer hinterlegten Karte abgebucht:

                 {treatment}
                 {when} Uhr
                 {location}

                 Beleg: {receipt}

                 Bei Fragen melden Sie sich gerne bei uns.
                 """),
        };
    }

    /// <summary>Bestätigt die Erstattung einer Online-Zahlung, mit dem Stornobeleg (Belegerteilung per Mail).</summary>
    public static OutgoingMail PaymentRefunded(
        string to, GuestName guest, OnlinePaymentSource source, string location, decimal amount, string currency, string receipt, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var sum = amount.ToString("0.00", OnlineLanguage.Culture(lang));
        var what = (source, lang) switch
        {
            (OnlinePaymentSource.Voucher, "en") => "your gift voucher",
            (OnlinePaymentSource.Deposit, "en") => "your deposit",
            (_, "en") => "the no-show fee",
            (OnlinePaymentSource.Voucher, "fr") => "votre bon cadeau",
            (OnlinePaymentSource.Deposit, "fr") => "votre acompte",
            (_, "fr") => "les frais d’annulation",
            (OnlinePaymentSource.Voucher, "it") => "il suo buono regalo",
            (OnlinePaymentSource.Deposit, "it") => "il suo acconto",
            (_, "it") => "la penale",
            (OnlinePaymentSource.Voucher, _) => "Ihren Gutschein",
            (OnlinePaymentSource.Deposit, _) => "Ihre Anzahlung",
            _ => "die Ausfallgebühr",
        };
        return lang switch
        {
            "en" => new(to, $"Refund from {location}",
                $"""
                 Hello {guest.FirstName},

                 we have cancelled {what} and refunded {sum} {currency} to the original payment method. Depending on your bank, it may take a few days to appear.

                 Cancellation receipt: {receipt}

                 If you have any questions, please contact us.
                 """),
            "fr" => new(to, $"Remboursement de {location}",
                $"""
                 Bonjour {guest.FirstName},

                 Nous avons annulé {what} et remboursé {sum} {currency} sur le moyen de paiement d’origine. Selon votre banque, le crédit peut prendre quelques jours.

                 Quittance d’annulation : {receipt}

                 Pour toute question, n’hésitez pas à nous contacter.
                 """),
            "it" => new(to, $"Rimborso da {location}",
                $"""
                 Buongiorno {guest.FirstName},

                 abbiamo annullato {what} e rimborsato {sum} {currency} sul metodo di pagamento originale. A seconda della banca, l’accredito può richiedere alcuni giorni.

                 Ricevuta di storno: {receipt}

                 Per qualsiasi domanda non esiti a contattarci.
                 """),
            _ => new(to, $"Rückerstattung von {location}",
                $"""
                 Guten Tag {guest.GreetingName},

                 wir haben {what} storniert und {sum} {currency} auf das ursprüngliche Zahlungsmittel zurückerstattet. Je nach Bank dauert die Gutschrift einige Tage.

                 Stornobeleg: {receipt}

                 Bei Fragen melden Sie sich gerne bei uns.
                 """),
        };
    }

    public static OutgoingMail VoucherIssued(string to, GuestName guest, VoucherOrderDto order, string receipt, string bookUrl, string? language)
    {
        var lang = GuestLanguage.Normalize(language);
        var amount = order.Amount.ToString("0.00", OnlineLanguage.Culture(lang));
        var what = (order.TreatmentName, lang) switch
        {
            ({ } treatment, "en") => $"for \"{treatment}\"",
            ({ } treatment, "fr") => $"pour « {treatment} »",
            ({ } treatment, "it") => $"per «{treatment}»",
            ({ } treatment, _) => $"für „{treatment}“",
            (null, "en") => $"worth {amount} {order.Currency}",
            (null, "fr") => $"d’une valeur de {amount} {order.Currency}",
            (null, "it") => $"del valore di {amount} {order.Currency}",
            (null, _) => $"im Wert von {amount} {order.Currency}",
        };
        var recipient = order.RecipientName is { } name
            ? lang switch { "en" => $"For: {name}\n", "fr" => $"Pour : {name}\n", "it" => $"Per: {name}\n", _ => $"Für: {name}\n" }
            : "";
        var message = order.Message is { } text ? $"\n{text}\n" : "";
        var expiry = order.ValidUntil is { } until
            ? lang switch
            {
                "en" => $"Redeemable until: {until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}\n",
                "fr" => $"Valable jusqu’au : {until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}\n",
                "it" => $"Da utilizzare entro il: {until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}\n",
                _ => $"Einzulösen bis {until.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}\n",
            }
            : "";
        return lang switch
        {
            "en" => new(to, $"Your gift voucher for {order.LocationName}",
                $"""
                 Hello {guest.FirstName},

                 thank you for your purchase. Here is your gift voucher {what} ({amount} {order.Currency} paid):

                 Voucher code: {order.Code}
                 {expiry}{recipient}{message}
                 Redeemable at {order.LocationName}, when booking at reception or on site.
                 Book an appointment: {bookUrl}

                 Receipt: {receipt}
                 """),
            "fr" => new(to, $"Votre bon cadeau pour {order.LocationName}",
                $"""
                 Bonjour {guest.FirstName},

                 Merci pour votre achat. Voici votre bon cadeau {what} ({amount} {order.Currency} payés) :

                 Code du bon : {order.Code}
                 {expiry}{recipient}{message}
                 Valable à {order.LocationName}, à présenter lors du paiement à la réception.
                 Réserver un rendez-vous : {bookUrl}

                 Quittance : {receipt}
                 """),
            "it" => new(to, $"Il suo buono regalo per {order.LocationName}",
                $"""
                 Buongiorno {guest.FirstName},

                 grazie per il suo acquisto. Ecco il suo buono regalo {what} ({amount} {order.Currency} pagati):

                 Codice del buono: {order.Code}
                 {expiry}{recipient}{message}
                 Valido presso {order.LocationName}, da presentare al momento del pagamento alla reception.
                 Prenotare un appuntamento: {bookUrl}

                 Ricevuta: {receipt}
                 """),
            _ => new(to, $"Ihr Gutschein für {order.LocationName}",
                $"""
                 Guten Tag {guest.GreetingName},

                 vielen Dank für Ihren Einkauf. Hier ist Ihr Gutschein {what} ({amount} {order.Currency} bezahlt):

                 Gutscheincode: {order.Code}
                 {expiry}{recipient}{message}
                 Einlösbar in {order.LocationName}, beim Bezahlen an der Rezeption.
                 Termin buchen: {bookUrl}

                 Beleg: {receipt}
                 """),
        };
    }

    private static string Range(WaitlistEntryDto entry, string lang)
    {
        var culture = OnlineLanguage.Culture(lang);
        var pattern = lang switch { "de" => "dd.MM.yyyy", "en" => "d MMM yyyy", _ => "d.M.yyyy" };
        var from = entry.From.ToString(pattern, culture);
        var until = entry.Until.ToString(pattern, culture);
        var part = (entry.DayPart, lang) switch
        {
            (DayPart.Morning, "en") => ", mornings",
            (DayPart.Morning, "fr") => ", le matin",
            (DayPart.Morning, "it") => ", al mattino",
            (DayPart.Morning, _) => ", vormittags",
            (DayPart.Afternoon, "en") => ", afternoons",
            (DayPart.Afternoon, "fr") => ", l’après-midi",
            (DayPart.Afternoon, "it") => ", al pomeriggio",
            (DayPart.Afternoon, _) => ", nachmittags",
            (DayPart.Evening, "en") => ", evenings",
            (DayPart.Evening, "fr") => ", le soir",
            (DayPart.Evening, "it") => ", la sera",
            (DayPart.Evening, _) => ", abends",
            _ => "",
        };
        // Italienisch ohne „dal/al“, weil vor 8 und 11 sonst „dall’/all’“ nötig wäre.
        return lang switch
        {
            "en" => $"{from} to {until}{part}",
            "fr" => $"du {from} au {until}{part}",
            "it" => $"nel periodo {from}–{until}{part}",
            _ => $"{from} bis {until}{part}",
        };
    }

    /// <summary>Wochentag, Datum und Uhrzeit in der Zeitzone des Standorts; „Uhr“ setzt der deutsche Text selbst dazu.</summary>
    private static string Format(DateTimeOffset utc, string timeZone, string lang)
    {
        var local = TimeZoneInfo.ConvertTime(utc, LocalTime.Zone(timeZone));
        var pattern = lang switch
        {
            "en" => "dddd, d MMMM yyyy, HH:mm",
            "fr" => "dddd d MMMM yyyy 'à' HH:mm",
            "it" => "dddd d MMMM yyyy 'alle' HH:mm",
            _ => "dddd, d. MMMM yyyy, HH:mm",
        };
        return local.ToString(pattern, OnlineLanguage.Culture(lang));
    }
}
