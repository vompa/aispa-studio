using System.Globalization;
using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.WindowsAPI;

namespace AispaStudio.LiveTests;

internal static partial class ReceptionJourney
{
    /// <summary>Die Schritte 4 bis 8 des Spa-Tags: Kassa, Tagesabschluss, Dienstplan, Lager und die Zahlen des Tages.</summary>
    private static partial class Owner
    {
        private const string SoldArticle = "Massageöl Lavendel";

        /// <summary>Ende des Dienstes von morgen; eine Zeit, die in den Demo-Daten nicht vorkommt, damit der Neustart sie wiederfindet.</summary>
        private const string ShiftEnd = "16:40";

        /// <summary>Nummer des Belegs, mit dem der Gutschein eingelöst wurde; der Neustart sucht sie unter „Belege“.</summary>
        private static string? ReceiptNumber;

        /// <summary>„Person, Fr. 18.12.“: Anfang des Namens der Zelle im Wochenplan.</summary>
        private static string? ShiftCell;

        private static IReadOnlyList<LiveTopic> DayTopics =>
        [
            new("owner-pos", "4 Kassa und Gutschein", "Übungskassa: Wertgutschein über 50 € bar verkaufen, beim zweiten Verkauf (Artikel) einlösen", SellAndRedeem),
            new("owner-closing", "5 Tagesabschluss", "Bestand zählen und den Tag abschließen", CloseDay, ["owner-pos"],
                Leaves: "Der Tagesabschluss lässt sich nicht zurücknehmen; Datenbank danach neu laden."),
            new("owner-roster", "6 Dienst für morgen", $"Im Wochenplan für morgen einen Dienst bis {ShiftEnd} eintragen, sofort gültig", PlanShiftTomorrow),
            new("owner-stock", "7 Lagerbewegung", "Wareneingang von 3 Einheiten des ersten Materials buchen", BookStockMovement),
            new("owner-report", "8 Tagesbericht", "Zahlen, Berichte mit Von und Bis heute: Der Umsatz des Tages ist nicht null", OpenDayReport, ["owner-pos"],
                Leaves: "Legt nichts an."),
        ];

        /// <summary>Ein Feld oder Knopf über Name oder AutomationId; die gleichnamige Beschriftung zählt nicht.</summary>
        private static Func<AutomationElement, bool> Input(string nameOrId) => e =>
            (e.Properties.Name.ValueOrDefault == nameOrId || e.Properties.AutomationId.ValueOrDefault == nameOrId)
            && e.Properties.ClassName.ValueOrDefault != "TextBlock";

        private static void Fill(LiveSession s, string nameOrId, string text)
        {
            s.TypeInto(s.Find(Input(nameOrId), $"Feld „{nameOrId}“"), text);
            LiveSession.Press(VirtualKeyShort.TAB);
        }

        private static void SellAndRedeem(LiveSession s, LiveRunContext context)
        {
            OpenPos(s);
            s.Step("4 Die Kassa ist eine Übungskassa", () => s.Expect(NameIs("Übungskassa"), "Hinweis „Übungskassa“"));
            s.Step("4 Wertgutschein über 50,00 € bar verkaufen, Code vom Beleg lesen", () =>
            {
                OpenSalesTab(s, "VouchersTab");
                Fill(s, "VoucherValueBox", "50,00");
                s.Click(Input("SellVoucherButton"), "Knopf „Wertgutschein verkaufen“");
                s.Expect(NameStarts("Noch offen:"), "Hinweis „Noch offen: …“ der offenen Rechnung");
                CloseSalesColumn(s);
                Fill(s, "Bar gegeben", "50,00");
                s.Click(EnabledButton("Bezahlen und Beleg erstellen"), "Freigegebener Knopf „Bezahlen und Beleg erstellen“");
                var line = s.Read(NameStarts("Gutschein "), "Belegzeile „Gutschein …“");
                var code = Regex.Match(line, "[A-Z0-9]{4}-[A-Z0-9]{4}-[A-Z0-9]{4}");
                context.VoucherCode = code.Success ? code.Value : throw new InvalidOperationException($"Kein Gutscheincode in „{line}“.");
            });
            s.Step($"4 Zweiter Verkauf: {SoldArticle}, mit dem Gutschein bezahlen", () =>
            {
                s.Click(Button("Beleg schließen"), "Knopf „Beleg schließen“");
                Thread.Sleep(1200); // Nach dem Beleg baut die Kassa neu auf; ein zu früher Klick geht ins Leere.
                OpenSalesTab(s, "ArticlesTab");
                s.TypeInto(s.Find(Input("SalesSearchBox"), "Suchfeld der Artikel"), SoldArticle);
                s.Click(Class("Button", NameContains(SoldArticle)), $"Trefferzeile „{SoldArticle} …“");
                s.Expect(NameStarts("Noch offen:"), "Hinweis „Noch offen: …“ der offenen Rechnung");
                CloseSalesColumn(s);
                Fill(s, "Gutschein", "24,90");
                Fill(s, "VoucherCodeBox", context.VoucherCode!);
                s.Expect(NameOrHelpContains("Restwert"), "Hinweis „Restwert 50,00 € …“ am Code");
                s.Click(EnabledButton("Bezahlen und Beleg erstellen"), "Freigegebener Knopf „Bezahlen und Beleg erstellen“");
                s.Expect(NameIs("Bezahlt"), "Überschrift „Bezahlt“");
                var title = s.Read(NameStarts("Beleg Nr."), "Text „Beleg Nr. …“");
                var number = Regex.Match(title, @"\d+");
                ReceiptNumber = number.Success ? number.Value : throw new InvalidOperationException($"Keine Belegnummer in „{title}“.");
                s.Click(Button("Beleg schließen"), "Knopf „Beleg schließen“");
            });
            s.Report.AddEvent($"Gutschein {context.VoucherCode} eingelöst mit Beleg Nr. {ReceiptNumber}.");
        }

        /// <summary>Klappt „Artikel und Gutscheine“ bei Bedarf auf (die App merkt sich den Stand) und wählt den Reiter.</summary>
        private static void OpenSalesTab(LiveSession s, string tab)
        {
            if (s.TryFind(Input(tab), TimeSpan.FromSeconds(2)) is null)
            {
                s.Click("SalesColumnHeader");
            }

            s.Click(Input(tab), $"Reiter „{tab}“");
        }

        /// <summary>Bei offener Verkaufsspalte kann „Bezahlen“ rechts außerhalb des Fensters liegen.</summary>
        private static void CloseSalesColumn(LiveSession s)
        {
            Thread.Sleep(1200);
            if (s.TryFind(Input("ArticlesTab"), TimeSpan.FromMilliseconds(500)) is not null)
            {
                s.Click("SalesColumnHeader");
                s.WaitUntilMissing(Input("ArticlesTab"), "Reiter „Artikel“", TimeSpan.FromSeconds(10));
            }
        }

        private static void CloseDay(LiveSession s, LiveRunContext context)
        {
            OpenPos(s);
            s.Step("5 Tagesabschluss durchführen", () =>
            {
                s.Click(Class("TabButton", NameIs("Kassenlade & Abschluss")), "Reiter „Kassenlade & Abschluss“");
                Fill(s, "CountedCashBox", "800,00");
                s.Click(Input("RunDayClosingButton"), "Knopf „Tagesabschluss durchführen“");
                s.Click(Input("ConfirmButton"), "Bestätigung „Tagesabschluss durchführen?“");
                s.Expect(NameContains("Tagesabschluss gespeichert"), "Überschrift „Tagesabschluss gespeichert“");
            });
            // Zurück auf „Kassieren“: die Kassa behält den Reiter.
            s.Step("5 Zurück zum Kassieren", () => s.Click(Class("TabButton", NameIs("Kassieren")), "Reiter „Kassieren“"));
        }

        /// <summary>Gruppe der Verwaltung; im schmalen Fenster steht sie im Überlaufmenü „Mehr“.</summary>
        private static void OpenAdminGroup(LiveSession s, string group)
        {
            s.Click(Navigation(s, "Verwaltung"));
            if (s.TryFind(Class("TabButton", NameIs(group)), TimeSpan.FromSeconds(5)) is { } entry)
            {
                s.Click(entry);
                return;
            }

            s.Click(e => e.Properties.Name.ValueOrDefault?.StartsWith("Mehr", StringComparison.Ordinal) == true
                         && e.Properties.ClassName.ValueOrDefault != "TextBlock", "Überlauf „Mehr“ im Balken der Verwaltung");
            s.ChooseMenuItem(group);
        }

        private static void OpenWeekOfTomorrow(LiveSession s)
        {
            OpenAdminGroup(s, "Team");
            s.Click(Class("TabButton", NameIs("Wochenplan")), "Reiter „Wochenplan“");
            s.Click(Input("ThisWeekButton"), "Knopf „Diese Woche“");
            if (DateTime.Today.DayOfWeek == DayOfWeek.Sunday)
            {
                s.Click(Input("NextWeekButton"), "Knopf „Nächste Woche“");
            }
        }

        private static void PlanShiftTomorrow(LiveSession s, LiveRunContext context)
        {
            var tomorrow = DateTime.Today.AddDays(1);
            var day = $"{CultureInfo.GetCultureInfo("de-AT").DateTimeFormat.GetAbbreviatedDayName(tomorrow.DayOfWeek).TrimEnd('.')}. {tomorrow.Day}.{tomorrow.Month}.";
            s.Step($"6 Wochenplan: Dienst am {day} bis {ShiftEnd} eintragen", () =>
            {
                OpenWeekOfTomorrow(s);
                // Am liebsten eine leere Zelle, sonst ein Dienst am Standort des Plans; Abwesenheiten und Dienste anderswo bleiben unberührt.
                var cell = s.TryFind(Class("Button", NameContains($", {day}: nicht eingeteilt")), TimeSpan.FromSeconds(5))
                           ?? s.Find(Class("Button", e => e.Properties.Name.ValueOrDefault is { } name
                                                          && Regex.IsMatch(name, $@", {Regex.Escape(day)}: Dienst [\d:]+ bis [\d:]+ Uhr$")),
                               $"Zelle mit „{day}“ ohne Eintrag oder mit einem Dienst am Standort");
                var cellName = cell.Properties.Name.ValueOrDefault!;
                var person = cellName[..cellName.IndexOf($", {day}:", StringComparison.Ordinal)];
                s.Click(cell);
                if (s.TryFind(Input("Dienst 1 Ende"), TimeSpan.FromSeconds(2)) is null)
                {
                    s.Click(Input("AddShiftButton"), "Knopf „Dienst hinzufügen“");
                }

                Fill(s, "Dienst 1 Ende", ShiftEnd);
                s.Click(Input("ImmediateBox"), "Haken „Sofort gültig, ohne Veröffentlichen“");
                s.Click(Button("Speichern"), "Knopf „Speichern“");
                if (s.TryFind(Button("Trotzdem speichern"), TimeSpan.FromSeconds(3)) is { } anyway)
                {
                    s.Click(anyway);
                }

                ShiftCell = $"{person}, {day}";
                ExpectShift(s);
            });
            s.Report.AddEvent($"Dienst bis {ShiftEnd}: {ShiftCell}.");
        }

        private static void ExpectShift(LiveSession s) =>
            s.Expect(e => e.Properties.Name.ValueOrDefault is { } name
                          && name.StartsWith($"{ShiftCell}:", StringComparison.Ordinal)
                          && name.Contains($"bis {ShiftEnd} Uhr", StringComparison.Ordinal)
                          && !name.Contains("Entwurf", StringComparison.Ordinal),
                $"Zelle „{ShiftCell}: Dienst … bis {ShiftEnd} Uhr“, nicht als Entwurf");

        private static void BookStockMovement(LiveSession s, LiveRunContext context)
        {
            s.Step("7 Lager: Wareneingang von 3 Einheiten buchen", () =>
            {
                OpenAdminGroup(s, "Lager");
                s.Click(Input("BookMovementButton"), "Knopf „Bewegung buchen“");
                s.Click(Input("ReceiptTab"), "Art „Wareneingang“");
                s.Click(Input("MovementItemField"), "Auswahl „Material“");
                s.Click(e => e.Properties.ClassName.ValueOrDefault == "ComboBoxItem", "Erstes Material der Auswahl");
                s.TypeInto(s.Find(Input("MovementAmountField"), "Feld „Menge“"), "3");
                s.Click(Input("BookButton"), "Knopf „Buchen“");
                s.Expect(Toast("Gebucht"), "Meldung „Gebucht: …“");
            });
        }

        private static void OpenDayReport(LiveSession s, LiveRunContext context)
        {
            s.Step("8 Tagesbericht: Zahlen mit Von und Bis heute zeigen den Umsatz des Tages", () =>
            {
                OpenAdminGroup(s, "Zahlen");
                s.Click(Input("ReportManagementTab"), "Reiter „Berichte“");
                var today = DateTime.Today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                Fill(s, "ManagementFromField", today);
                Fill(s, "ManagementUntilField", today);
                s.Expect(NameIs("Umsatz ohne Gutscheinverkauf"), "Kachel „Umsatz ohne Gutscheinverkauf“");
                // Die Kopfzeile von „Umsatz im Verlauf“ endet mit „Summe n €“; bei einem Tag ist das der Umsatz des Tages.
                var line = s.Read(e => e.Properties.Name.ValueOrDefault is { } name
                                       && Regex.IsMatch(name, @"Summe [\d.  ]*\d,\d\d")
                                       && !Regex.IsMatch(name, @"Summe 0,00"),
                    "Zeile „… Summe n €“ mit einem Umsatz über null");
                s.Report.AddEvent($"Tagesbericht {today}: {line}");
            });
        }

        /// <summary>Teil des Neustart-Schritts; geprüft wird nur, was in diesem Lauf entstanden ist.</summary>
        private static void VerifyDayAfterRestart(LiveSession s, LiveRunContext context)
        {
            if (context.Done.Contains("owner-pos"))
            {
                s.Step($"9 Beleg Nr. {ReceiptNumber} ist noch da", () =>
                {
                    s.Click(Navigation(s, "Kassa"));
                    s.Click(Class("TabButton", NameIs("Belege")), "Reiter „Belege“");
                    s.Expect(Class("ListBoxItem", e => Regex.IsMatch(e.Properties.Name.ValueOrDefault ?? "", $@"(?<!\d){ReceiptNumber}(?!\d)")
                                                      && e.Properties.Name.ValueOrDefault!.Contains("24,90", StringComparison.Ordinal)),
                        $"Zeile des Belegs {ReceiptNumber} über 24,90 €");
                });
            }

            if (context.Done.Contains("owner-roster"))
            {
                s.Step($"9 Der Dienst „{ShiftCell}“ bis {ShiftEnd} ist noch da", () =>
                {
                    OpenWeekOfTomorrow(s);
                    ExpectShift(s);
                });
            }
        }
    }
}
