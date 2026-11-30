# Handtests: Kunden

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden (Standort Graz Zentrum), **Kunden** öffnen. Fenster mindestens 1440 breit. Abweichungen stehen am Abschnitt.

## Neue Kundin anlegen

Start: **Kunden** › **Neue Kundin / neuer Kunde**.

1. Im Nachnamen „Probe“ eintragen, im E-Mail-Feld „keine-adresse“ tippen und mit Tab verlassen. Danach auf **Anlegen** klicken.
Expected: Unter dem E-Mail-Feld steht rot „Keine gültige E-Mail-Adresse. Mit @ angeben, z. B. name@beispiel.at.“; die Leiste über der Kundenliste bleibt leer. Nach **Anlegen** steht der Cursor im E-Mail-Feld, die Meldung bleibt unter dem Feld, es wird keine Kundin angelegt, links erscheint keine rote Leiste.
Quelle: #046.1, #046.2 (Befunde Kunden A3) · Stand: gesehen 30.11.2026 (zusätzlich erscheint die Karte „Schon vorhanden? Probe“, weil „Probe“ aus einem früheren Test existiert)

2. Die Adresse in „probe@beispiel.at“ ändern und auf **Anlegen** klicken. Die Kundin in der Liste links ansehen.
Expected: Der Fehler verschwindet beim Tippen, die Kundin wird angelegt. Die Zeile heißt „Probe“ ohne Komma am Ende (die Kundin hat nur einen Nachnamen).
Quelle: #046.3, #046.4 (Befunde Kunden A3) · Stand: offen (Kundin „Probe“ besteht bereits, ein Doppel wurde nicht angelegt; die Zeile „Probe“ ohne Komma ist deshalb nicht neu geprüft)

## Kundenkarte ansehen

Start: **Kunden**, „Brigitte Müller“ wählen.

3. Die Kundenkarte bei mindestens 1440 px Breite ansehen.
Expected: „Gut zu wissen“ steht links und ist breiter als „Termine“ rechts (3 : 2). Unter „Termine“ steht der nächste Termin als Kachel mit „Nächster Termin · in … Tagen“, unter „Zuletzt“ stehen drei Termine und rechts „meist bei Lena Huber“. Keine Zeile bricht um.
Quelle: #070.1 (Kundenkarte 3 : 2) · Stand: offen („Brigitte Müller“ gibt es nicht; bei Viktoria Müller bei 1440 Breite gesehen: „Gut zu wissen“ links breiter als „Termine“ rechts, Kachel „Nächster Termin · in 2 Tagen“, drei Termine unter „Zuletzt“, keine Zeile bricht um; „meist bei Lena Huber“ nicht gesehen, rechts heißt der Bereich „Termine“, nicht „Verlauf“)

4. Einen Gast mit „Nicht behandeln“ oder mit Ausfällen öffnen.
Expected: Unter dem Kopf steht ein Hinweisstreifen mit „Nicht behandeln: …“ und darunter der Überschrift „Zuverlässigkeit“ mit den Ausfällen („1 späte Absage“, „N× nicht erschienen“); bei den Wünschen steht kein Warn-Chip mehr.
Quelle: #070.3 (Kundenkarte 3 : 2) · Stand: offen (Viktoria Müller zeigt unter dem Kopf einen Hinweis „Zuverlässigkeit · 1 späte Absage“ statt „Warnung“; ein Gast mit „Nicht behandeln“ wurde nicht gefunden; Erwartung „Warnung“ vermutlich überholt)

5. Einen Gast wählen, der an der Kassa einen Gutschein und einen Artikel ohne Termin gekauft hat (vorher selbst verkaufen, z. B. Massageöl). Mit der Maus auf den Namen im Kopf zeigen, dann auf jeden Chip rechts unter „Termine“.
Expected: Am Namen erscheint die Anrede für Nachrichten. Es stehen Chips „Gutschein … €“ und „Letzter Kauf: <Ware> · <Betrag>“; der Tooltip des Gutscheins nennt die letzten vier Zeichen des Codes, den Restwert und „gültig bis“, der Tooltip des Kaufs die letzten Käufe, neueste zuerst, höchstens fünf (Erwartung überholt: früher „Offene Gutscheine“ und „Letzte Käufe“ als Abschnitte, heute Chips mit Tooltip, siehe `CustomersViewModel.Layout.cs`).
Quelle: #005.1 (T-020), #070.2 (Kundenkarte 3 : 2) · Stand: offen (bei Ádám Aigner steht der Chip „Letzter Kauf: Zirbenkissen · 34,00 €“; ein Gast mit Gutschein wurde nicht gefunden und nicht erzeugt, Tooltips nicht geprüft)

6. Einen Gast ohne Gutscheine und Käufe wählen.
Expected: Es stehen keine Chips für Gutscheine und Käufe; rechts steht nur „Termine“ mit „Demnächst“ und „Zuletzt“.
Quelle: #005.2 (T-020) · Stand: gesehen 30.11.2026

7. Das Fenster schmaler ziehen, bis die Karte unter 720 px breit ist.
Expected: „Termine“ rutscht in voller Breite unter „Gut zu wissen“.
Quelle: #070.4 (Kundenkarte 3 : 2) · Stand: offen

8. In Windows unter **Einstellungen** › **Anzeige** die Skalierung auf 125 %, danach auf 150 % stellen und die Schritte 3 und 7 wiederholen.
Expected: Die Teilung bleibt 3 : 2, kein Text ist abgeschnitten, die Kachel und die Chips bleiben lesbar.
Quelle: #070.5 (Kundenkarte 3 : 2) · Stand: offen

## Kennzeichen

Start: ein Gast mit zwei Terminen „Nicht erschienen“ in den letzten 12 Monaten; **Kunden** öffnen und den Gast wählen.

9. Im Abschnitt **Kennzeichen** den Vorschlag ansehen.
Expected: Es steht „Vorschlag: Leitung informieren“ mit „In den letzten 12 Monaten 2-mal nicht erschienen.“
Quelle: #100.1 (Vorschläge für Kennzeichen) · Stand: offen

10. **Verwerfen** klicken, die Karte neu öffnen. Danach als Rezeption dieselbe Karte öffnen.
Expected: Der Vorschlag kommt nicht wieder. Als Rezeption ist der Vorschlag nie zu sehen.
Quelle: #100.2 (Vorschläge für Kennzeichen) · Stand: offen

## Datenschutz-Auskunft

Start: eine Kundin mit Eintritt, Wartelisteneintrag, Werbe-Einwilligung und zugeordneter Mail wählen.

11. Im Menü **…** der Kundenkarte **Auskunft als PDF** wählen und das PDF speichern.
Expected: Nach „Termine“ stehen „Eintritte“ und „Warteliste“, nach „Gutscheine auf den Namen“ stehen „Einwilligung in Werbung“ (Stand, Adresse, Zeitpunkte) und „Nachrichten“ (Zeitpunkt, Kanal, Absender, Betreff, kein Wortlaut). Keine Tabelle läuft über den Rand.
Quelle: #078.1 (Datenschutz-Auskunft) · Stand: Sonderumgebung: Windows-Speicherdialog und PDF-Betrachter

12. Dasselbe für eine Kundin ohne diese Daten.
Expected: „Keine Eintritte.“, „Keine Einträge auf der Warteliste.“, „Keine Einwilligung gespeichert.“, „Keine Nachrichten zugeordnet.“
Quelle: #078.2 (Datenschutz-Auskunft) · Stand: durch Test belegt: CustomerDisclosureTests.Ohne_Eintritte_Warteliste_Einwilligung_und_Nachrichten_nennt_die_Auskunft_das_ausdruecklich

## Gast anonymisieren

Start: einen Testgast mit Termin in der Vergangenheit, Notiz und Mailadresse anlegen.

13. Kundenkarte öffnen, Menü **…**, **Gast anonymisieren …**, **Abbrechen**.
Expected: Nichts passiert, der Gast bleibt.
Quelle: #069.1 (Gast anonymisieren) · Stand: gesehen 30.11.2026 (Dialog „Gast anonymisieren?“ mit Fokus auf Abbrechen, Enter schließt ohne Änderung; Testgast hatte keinen Termin in der Vergangenheit)

14. Dem Gast einen Termin morgen buchen, dann erneut **Gast anonymisieren …** und **Endgültig anonymisieren**.
Expected: Meldung „Der Gast lässt sich noch nicht anonymisieren. Offen: 1 künftiger Termin …“.
Quelle: #069.2 (Gast anonymisieren) · Stand: gesehen 30.11.2026 (Meldung „Der Gast lässt sich noch nicht anonymisieren. Offen: 1 künftiger Termin. Bitte zuerst stornieren oder abschließen.“; die Karte zeigte danach weiter „Noch keine Termine“, obwohl der Termin schon gebucht war)

15. Den Termin stornieren und erneut anonymisieren.
Expected: Die Karte schließt; die Suche nach dem Namen findet nichts. Im Kalender und im Verlauf steht der alte Termin mit „Gelöschter Gast“, ohne Notiz und Stornogrund; „Kundenkarte öffnen“ zeigt „Anonymisiert am …“ ohne Bearbeiten, Buchen und Kassieren.
Quelle: #069.3 (Gast anonymisieren) · Stand: offen (gesehen: Karte schloss, die Suche „Müller“ findet den Gast nicht; im Verlauf stehen „Gelöschter Gast“ bei Storno, Buchung, „Neuer Kunde“ und „Kundendaten“, im Storno-Panel ohne Notiz und Grund; „Kundenkarte öffnen“ zeigt „Anonymisiert am 30.11.2026“ ohne Bearbeiten, Buchen und Kassieren; offen: der Kalender zeigt den stornierten Termin nicht mehr, ein alter vergangener Termin fehlte)

## Mit anderer Rolle

16. Als Therapeutin anmelden und denselben Gast aus Schritt 5 öffnen.
Expected: Die Chips für Gutscheine und Käufe fehlen (kein Recht zu buchen).
Quelle: #005.3 (T-020) · Stand: Sonderumgebung: Rollenwechsel

17. Bei einem Gast mit zwei gemeldeten Verspätungen von 10 Minuten als Rezeption bei „Braucht mehr Zeit“ **Übernehmen** klicken.
Expected: Das Kennzeichen steht mit der Begründung als Grund; ein neuer Termin bekommt 10 Minuten Puffer.
Quelle: #100.3 (Vorschläge für Kennzeichen) · Stand: Sonderumgebung: Rollenwechsel

18. Als Rezeption anmelden und das Menü der Kundenkarte öffnen.
Expected: Im Menü gibt es keinen Eintrag **Gast anonymisieren …**.
Quelle: #069.4 (Gast anonymisieren) · Stand: Sonderumgebung: Rollenwechsel

## Zwei Geräte

Start: Windows-App auf zwei Geräten (oder zwei Windows-Konten) als Inhaberin anmelden; auf beiden **Kunden** öffnen und denselben Gast ohne künftige Termine suchen.

19. Auf Gerät A die Kundenkarte öffnen, **…** und **Gast anonymisieren …** wählen, bestätigen. Danach die Verbindung von Gerät A trennen und den Namen suchen.
Expected: Die Suche ohne Verbindung findet den Gast nicht; andere Gäste findet sie.
Quelle: #117.1 (Anonymisierter Gast ohne Verbindung) · Stand: Sonderumgebung: zweiter PC

20. Auf Gerät B höchstens 10 Minuten warten oder die App neu starten, dann die Verbindung trennen und den Namen suchen.
Expected: Auch Gerät B findet den Gast nicht; im Kalender steht an seinen alten Terminen nach dem Neuladen „Gelöschter Gast“.
Quelle: #117.2 (Anonymisierter Gast ohne Verbindung) · Stand: Sonderumgebung: zweiter PC

## Gestrichen

- #004 alle Schritte (T-019): abgeschlossen ☑
- #008 alle Schritte (T-023): abgeschlossen ☑
- #009 alle Schritte (T-024): abgeschlossen ☑
- #015 alle Schritte (T-031): abgeschlossen ☑ (Kundenübersicht im Kalender und in **Anfragen**)
- #077 alle Schritte (Kundenmaske „Schon vorhanden?“ mit Grund): abgeschlossen ☑
- #143 alle Schritte (T-109): abgeschlossen ☑ (betrifft Team, Behandlungen und Lager, thematisch nicht Kunden)

Result: ☐
