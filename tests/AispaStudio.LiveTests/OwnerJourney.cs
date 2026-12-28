using FlaUI.Core.AutomationElements;

namespace AispaStudio.LiveTests;

/// <summary>Teil von <see cref="ReceptionJourney"/>, damit die Reise der Inhaberin dessen Schritte und Suchbedingungen mitbenutzt.</summary>
internal static partial class ReceptionJourney
{
    public static LiveJourney OwnerJourney => Owner.Journey;

    /// <summary>
    /// „Spa-Tag Inhaberin“: ein Arbeitstag im Einzelplatz, angemeldet als Katrin Aigner. Läuft mit eigenem, leerem Windows-Profil und
    /// braucht eine frische Demo-Datenbank. Die Schrittnummern 1 bis 9 sind die des Spa-Tags
    /// (<c>docs/umsetzung/verwendbar-luecken.md</c>, „Durchlauf in der App“).
    /// </summary>
    private static partial class Owner
    {
        private const string Person = "Katrin Aigner";
        private const string PersonRole = "Inhaberin";

        /// <summary>Der Chip „Storniert n“ am Tag des stornierten Termins; der Neustart muss ihn wiederfinden.</summary>
        private static string? CancelledChip;

        public static LiveJourney Journey { get; } = new(
            "Owner",
            $"Anmelden als {Person} ({PersonRole})",
            SignInOwner,
            [
                new("owner-customer", "2 Kundin anlegen und bearbeiten", "Kundin mit Lauf-Stempel anlegen, Nachnamen ändern, Karte zeigt den neuen Wert", CreateAndEditCustomer),
                new("owner-appointment", "3 Termin anlegen, verschieben, stornieren", "Termin zur ersten freien Zeit, +1 Tag, Storno; geprüft an Karte und „Storniert n“", BookMoveCancel, ["owner-customer"]),
                .. DayTopics,
                new("owner-restart", "9 Neustart der App", "App beenden, mit demselben Profil starten: Anmeldung, Kundin, Storno, Beleg und Dienst sind noch da",RestartAndVerify, ["owner-customer", "owner-appointment"]),
            ]);

        private static void SignInOwner(LiveSession s)
        {
            s.Step("1 Abgemeldet beginnen", () =>
            {
                // Das Profil ist leer. Steht hier ein Konto, wirkt die Umleitung nicht; dann nichts anklicken.
                var first = s.Find(e => e.Properties.Name.ValueOrDefault is { } name
                                        && (name == "Als Testkonto anmelden" || name.StartsWith("Konto ", StringComparison.Ordinal)),
                    "Anmeldung oder Kontoknopf");
                if (first.Properties.Name.ValueOrDefault != "Als Testkonto anmelden")
                {
                    throw new InvalidOperationException("Die App ist trotz leerem Profil angemeldet; das Testprofil wirkt nicht.");
                }
            });
            SignInAs(s, Person, PersonRole);
        }

        private static void CreateAndEditCustomer(LiveSession s, LiveRunContext context)
        {
            CreateCustomer(s, context);
            var changed = $"Geaendert{context.Stamp}";
            s.Step("2 Nachnamen der Kundin ändern und speichern", () =>
            {
                // „…“ im Kopf der Karte; Bearbeiten ist ein Eintrag in dessen Menü.
                s.Click(Class("Button", e => e.Properties.AutomationId.ValueOrDefault == "MoreButton" && e.Properties.Name.ValueOrDefault == "Weitere Aktionen"),
                    "Knopf „Weitere Aktionen“ der Kundenkarte");
                s.ChooseMenuItem("Kundendaten bearbeiten");
                s.TypeInto(s.Find(Class("TextBox", e => e.Properties.AutomationId.ValueOrDefault == "LastNameBox"), "Feld „Nachname“ der Kundenkarte"), changed);
                s.Click(Button("Speichern"), "Knopf „Speichern“");
                s.WaitUntilMissing(Button("Speichern"), "Knopf „Speichern“", TimeSpan.FromSeconds(10));
            });
            s.Step($"2 Die Karte zeigt „{changed}“", () =>
            {
                // Der Kartenkopf zeigt „Vorname Nachname“, die Trefferliste „Nachname, Vorname“; der volle Name trifft also nur die Karte.
                s.Expect(Class("TextBlock", NameIs($"Eva {changed}")), $"Kundenkarte mit „Eva {changed}“");
                s.ExpectMissing(Class("TextBlock", NameContains(context.CustomerName!)), $"Text „{context.CustomerName}“ mit altem Nachnamen");
            });
            context.CustomerName = $"Eva {changed}";
        }

        private static void BookMoveCancel(LiveSession s, LiveRunContext context)
        {
            var booked = Book(s, context.CustomerName!);
            var moved = Move(s, booked);
            context.Appointment = moved;
            Cancel(s, moved);
        }

        private static BookedAppointment Book(LiveSession s, string customer)
        {
            var today = default(DateTime);
            BookedAppointment? booked = null;
            var treatment = "";
            OpenCalendar(s);
            s.Step($"3 Termin für {customer} zur ersten freien Zeit buchen", () =>
            {
                s.Click(Button("Heute"), "Knopf „Heute“");
                today = ParseShownDate(ShownDate(s));
                s.Click(NewAppointmentButton(s));
                s.Expect("Kundin oder Kunde suchen");
                ChooseGuest(s, customer);
                // Welche Behandlungen es gibt, hängt am Standort und an der vorbelegten Person; gebucht wird die vorgewählte.
                treatment = SelectedTreatment(s);
                // „Freie Zeit suchen“ bietet nur Zeiten innerhalb einer Dienstzeit an, auch an späteren Tagen.
                s.Click(s.Find(e => e.Properties.Name.ValueOrDefault == "Freie Zeit suchen"
                                    && e.Properties.ClassName.ValueOrDefault == "Button"
                                    && e.Properties.AutomationId.ValueOrDefault != "FreeTimeButton",
                    "Knopf „Freie Zeit suchen“ im Buchungsbereich"));
                var slot = s.Find(FreeSlot, "Erste freie Zeit");
                var begin = FreeSlotBegin(slot);
                s.Click(slot);
                s.Click(s.Find(e => e.Properties.Name.ValueOrDefault?.EndsWith("buchen (Enter)", StringComparison.Ordinal) == true
                                    || e.Properties.Name.ValueOrDefault == "Buchen (Enter)",
                    "Knopf „Buchen“ unter den freien Zeiten"));
                s.Expect(Card(new BookedAppointment(customer, treatment, begin, "", 0), "Gebucht"), $"Kalenderkarte „{begin} {customer}, {treatment}, Gebucht“");
                booked = OnShownDay(s, customer, treatment, begin, today);
            });
            s.Report.AddEvent($"Termin des Laufs: {booked!.CardPrefix} am {booked.Date}.");
            return booked;
        }

        private static string SelectedTreatment(LiveSession s)
        {
            var box = s.Find(Class("ComboBox", e => e.Properties.AutomationId.ValueOrDefault == "BookingTreatmentBox"), "Auswahl „Behandlung“");
            return box.FindAllDescendants()
                       .Where(e => e.Properties.ClassName.ValueOrDefault == "TextBlock")
                       .Select(e => e.Properties.Name.ValueOrDefault)
                       .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                   ?? throw new InvalidOperationException("Im Buchungsbereich ist keine Behandlung vorgewählt.");
        }

        private static BookedAppointment OnShownDay(LiveSession s, string customer, string treatment, string begin, DateTime today)
        {
            var shown = ShownDate(s);
            return new BookedAppointment(customer, treatment, begin, shown, (int)(ParseShownDate(shown) - today).TotalDays);
        }

        private static BookedAppointment Move(LiveSession s, BookedAppointment booked)
        {
            BookedAppointment? moved = null;
            OpenPanel(s, booked);
            s.Step("3 Termin verschieben: die Karte steht an einem späteren Tag", () =>
            {
                s.Click(Button("Verschieben …"), "Knopf „Verschieben …“");
                MoveDaysForward(s);
                // Die Meldung kommt vor dem Tageswechsel; ohne dieses Warten träfe die Prüfung die Karte am alten Tag.
                s.Expect(e => e.Properties.AutomationId.ValueOrDefault == "DateLine" && LiveSession.TextOf(e) != booked.Date, $"ein anderer Tag als {booked.Date}");
                s.Expect(Card(booked, "Gebucht"), "Karte mit Status „Gebucht“ am neuen Tag");
                moved = OnShownDay(s, booked.Customer, booked.Treatment, booked.Begin, ParseShownDate(booked.Date).AddDays(-booked.DaysAhead));
                if (moved.DaysAhead <= booked.DaysAhead)
                {
                    throw new InvalidOperationException($"Der Kalender zeigt {moved.Date}, erwartet einen Tag nach {booked.Date}.");
                }
            });
            s.Report.AddEvent($"Verschoben von {booked.Date} auf {moved!.Date}.");
            return moved;
        }

        private static void Cancel(LiveSession s, BookedAppointment booked)
        {
            LiveSession.FocusCalendar();
            var before = s.TryFind("HeadCancelled", TimeSpan.FromSeconds(1)) is { } chip ? CountIn(chip) : 0;
            OpenPanel(s, booked);
            BeginCancel(s);
            s.Step("3 Termin stornieren: Karte weg, „Storniert n“ um eins höher", () =>
            {
                s.Click("ConfirmButton");
                var expected = $"Storniert {before + 1}";
                s.Expect(Class("Button", e => e.Properties.AutomationId.ValueOrDefault == "HeadCancelled" && e.Properties.Name.ValueOrDefault == expected),
                    $"Chip „{expected}“");
                s.ExpectMissing(Card(booked), $"Karte „{booked.CardPrefix}“");
                CancelledChip = expected;
            });
        }

        private static int CountIn(AutomationElement chip) =>
            int.Parse(new string((chip.Properties.Name.ValueOrDefault ?? "").Where(char.IsAsciiDigit).ToArray()), System.Globalization.CultureInfo.InvariantCulture);

        private static void RestartAndVerify(LiveSession s, LiveRunContext context)
        {
            var customer = context.CustomerName!;
            var booked = context.Appointment!;
            s.Step($"9 App beenden und neu starten: weiter als {Person} angemeldet", () =>
            {
                s.Restart();
                s.Expect(NameStarts($"Konto {Person}, {PersonRole}"), $"Kontoknopf „Konto {Person}, {PersonRole} …“");
            });
            s.Step($"9 Kundin {customer} ist mit dem geänderten Nachnamen noch da", () =>
            {
                s.Click(Navigation(s, "Kunden"));
                var lastName = customer["Eva ".Length..];
                SearchFor(s, lastName);
                s.Click(s.Find(CustomerRow(lastName), $"Trefferzeile „{lastName}“"));
                s.Expect(Class("TextBlock", NameIs(customer)), $"Kundenkarte mit „{customer}“");
            });
            s.Step($"9 Der Storno am {booked.Date} ist noch da", () =>
            {
                s.Click(Navigation(s, "Kalender"));
                ShowDay(s, booked, startFromToday: true);
                s.Expect(Class("Button", e => e.Properties.AutomationId.ValueOrDefault == "HeadCancelled" && e.Properties.Name.ValueOrDefault == CancelledChip),
                    $"Chip „{CancelledChip}“");
                s.ExpectMissing(Card(booked), $"Karte „{booked.CardPrefix}“");
            });
            VerifyDayAfterRestart(s, context);
        }
    }
}
