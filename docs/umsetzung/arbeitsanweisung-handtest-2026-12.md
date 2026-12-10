# Arbeitsanweisung: Funde aus dem Handtest-Lauf vom 08.12.2026

**Für:** Claude Code im Repository `vompa/aispa-studio`
**Stand:** 08.12.2026, geprüft auf `dev` `bce03f96` (App-Code wie `bf3bb1a3`). In diesem Lauf ist nichts behoben.
**Ablauf:** Code Guardian nach [docs/arbeitsweise.md](../arbeitsweise.md) Abschnitt 9, ein Paket nach dem anderen.

## 1. Ziel

Die Funde aus dem Lauf werden in der Reihenfolge der Pakete in Abschnitt 6 behoben oder vom Auftraggeber verworfen.

Erledigt ist ein Paket, wenn:

1. jeder Fund der Schwere „schwer“ oder „mittel“ einen Test hat, der ohne die Änderung rot ist;
2. die betroffenen Handtestschritte erneut gesehen sind;
3. offene Entscheidungen aus Abschnitt 5 beantwortet sind, soweit das Paket sie braucht.

## 2. Leitplanken

- `CLAUDE.md` gilt vollständig. Texte folgen [texte.md](../gestaltung/texte.md), Meldungen [meldungen.md](../gestaltung/meldungen.md).
- Regeln zum Schutz von Daten sitzen am Server, die Oberfläche spiegelt sie (K1, P1, A6b).
- Chirurgisch ändern, keine Umbauten nebenher.
- Die Ursachen sind meist aus dem Code gelesen. Vor dem Beheben mit einem Test nachstellen.
- Rechtsfragen aus Abschnitt 5 sind offen. Dieses Dokument behauptet keine Rechtslage.

## 3. Umgebung und Verfahren

**Umgebung.** Windows-App aus eigenem Release-Build im Server-Betrieb gegen einen eigenen Compose-Stack mit Demo-Daten, eigenes Benutzerprofil, als Inhaberin, Skalierung 150 %. Web-Ansichten im Browser bei 375 × 812. Kein Claude-Schlüssel, nichts ging nach außen.

**Einstufung.** Zuerst stufte die testende Sitzung ein. Alle Funde ab „schwer“ und die Funde aus dem Code stufte danach Claude Opus neu ein, ohne diese Einstufung zu übernehmen. Wo Opus unsicher war (P11, W1, A6, V9, H10), prüfte Claude Fable ohne beide Urteile. Es gilt: bei „sicher“ das Urteil von Opus; bei „unsicher“ das gemeinsame Urteil. In allen fünf Fällen waren sich beide einig. A6b hat Opus gefunden und als Teil von A6 beschrieben, Fable hat es getrennt eingestuft. Steht in der Spalte nur ein Wert, stammt er von der testenden Sitzung; diese Funde sind nicht nachgeprüft.

**Wirkung:** S Sicherheit, Datenschutz oder Datenverlust · K ein Kunde merkt es im normalen Gebrauch.

**Beweislage:** „nachgestellt“ an der laufenden Oberfläche gesehen · „Code“ nur am Quelltext gelesen. Die Belegbilder liegen nur in der lokalen Laufakte, nicht im Repository.

## 4. Befunde

### 4.1 Schwer

| Nr | Stelle | Beleg | Ist | Soll | Tester / Opus / Fable | Wirkung | Vorschlag |
|---|---|---|---|---|---|---|---|
| A6b | **Erledigt in T-250.** KI-Zusammenfassung im Tagesstart, Abschnitt „Personal“ | Code: `Reporting/BriefingSummaries.cs:195`, `Reporting/DailyReports.cs:98-101,185-191` | Name im Haus und Stand gehen an Claude, auch „Krankenstand“. Die Hilfe sagt: „Gesundheitsdaten bekommt die KI nicht zu sehen.“ | Abwesenheit ohne Grund („abwesend“) | – / in A6 / schwer | S | Krankenstand in den Fakten für die KI neutral nennen, Test auf `FactsText` |
| K1 | **Erledigt in T-249** (Handtest offen). Paar-Buchung mit „Name folgt“, Termin von Gast 2 | nachgestellt | Das Terminfenster zeigt „Anamnese liegt vor“, den Bogen und die Werbe-Einwilligung der buchenden Person. Tablet und Foto sind angeboten; laut Code landen die Antworten im Bogen der buchenden Person (`AnamnesisStaffEndpoints.cs:308`). Kundenkarte und Auskunft führen den Termin als eigenen. | Für eine unbenannte Person kein Bogen und keine Einwilligung, Ausfüllen erst nach „Namen nachtragen“; der Termin ist als „für Gast 2“ gekennzeichnet | schwer / schwer / – | S K | Anamnese und Einwilligung bei Platzhalter am Server sperren und ausblenden. Hauptschaden: falsche Sicherheit vor der Behandlung |
| P1 | **Erledigt in T-251** (Handtest offen). Terminfenster, Anzahlung bar an der Rezeption bezahlt | nachgestellt | „Anzahlung per Link“ wird angeboten und schickt dem Gast eine Zahlungsaufforderung über den bezahlten Betrag | Kein Angebot, der Server lehnt ab | schwer / schwer / – | K | `Online/DepositRequests.cs:46-55` prüft auch `AppointmentDeposits` (nicht storniert) |
| E1 | Kunden „Exportieren“ und „Kunden importieren …“, Kalender „Terminliste exportieren …“ nach einem Seitenwechsel | nachgestellt (Ursache: Code) | Kein Dialog, keine Datei, keine Meldung, bis die App neu startet | Geht bei jedem Besuch, sonst eine Meldung | schwer / schwer / – | K | Saver und Picker bei jedem Anzeigen neu setzen statt `??=`, „kein Fenster“ melden, Test „Export nach Seitenwechsel“ |
| W1 | **Erledigt in T-253** (Handtest offen). Online-Buchung weniger als 48 Stunden vor dem Termin | nachgestellt | Seite und Mail nennen die Erstattung bei Absage bis 48 Stunden vorher; die Mail nennt eine Frist in der Vergangenheit. Laut Code bleibt die Anzahlung beim Spa, online absagen geht dann nicht. | Vor dem Buchen klar sagen, dass die Frist vorbei ist, oder keine Anzahlung verlangen | schwer / schwer / schwer | K | `Online/OnlineMails.cs:80,420` und Buchungsseite verzweigen |

**Zu E1, laut Code ebenfalls betroffen, nicht nachgestellt:** `AccountingView`, `StockView`, `SubscriptionsView`, `RosterPlanView`, `TimesheetView`, `PayrollView`, damit auch DATEV- und Lohnausgaben. Offen: `PersonCardView`, `PersonDutiesView`, `PersonHrFileView`. Nicht betroffen: Kassa, Verlauf, Berichte. C3 hat vermutlich dieselbe Ursache, das ist nicht geprüft. Die Terminliste wurde nur nach einem Seitenwechsel geprüft.

### 4.2 Mittel

| Nr | Stelle | Beleg | Ist | Soll | Tester / Opus / Fable | Wirkung | Vorschlag |
|---|---|---|---|---|---|---|---|
| P11 | Kassa nach Wiederverbindung | nachgestellt | App „Online“, die offline entstandene Rechnung bleibt offline; Bezahlen gibt einen Ersatzbeleg ohne Signatur, die Nacherfassung folgt | Online wird normal und signiert abgeschlossen | schwer / mittel / mittel | K | Beim Wiederverbinden oder Bezahlen den signierten Weg nehmen (`PosViewModel.cs:1837-1840`). Siehe Frage 2 |
| P2 | Kassa, Beleg nach dem Bezahlen, 1100 × 680 | nachgestellt | Beträge und Gutscheincode fehlen, Texte abgeschnitten | Beleg lesbar | schwer / mittel / – | K | Mindestbreite der Belegspalte oder eine Spalte |
| L1 | Lager, Ablaufwarnungen nach Wareneingang | nachgestellt | Eine neue Charge mit nahem Ablauf fehlt; Verbrauch von vor dem Eingang zählt gegen sie (`Stock/Stock.cs:600,741`) | Frische Ware mit nahem Ablauf wird gewarnt | schwer / mittel / – | K | Ein Eingang kann nur durch späteren Verbrauch aufgebraucht sein; „zuerst ablaufend“ bleibt |
| L2 | Lager, Bestand mit Detailleiste, 1280 breit | nachgestellt | Materialnamen auf drei Buchstaben gekürzt, Knopf abgeschnitten | Name lesbar | schwer / mittel / – | K | Leiste erst ab Inhaltsbreite 882 neben der Liste |
| T1 | Alle PDFs (gesehen: Dienstplan, Management-Bericht) | nachgestellt | „Marić“ wird „Mari?“ (`Documents/DocumentBuilder.cs:25,180`) | Namen mit ć, č, đ, ł, ő, ğ richtig | schwer / mittel / – | K | Unicode-Kodierung für die eingebettete Schrift; ADR 0092 nachziehen |
| A6 | **Erledigt in T-258.** KI-Zusammenfassung im Tagesstart, „Handlungsbedarf“ und „Gäste“ | Code: `DailyReports.cs:115,135,140` | Gastnamen gehen an Claude, auch mit „Erstbesuch ohne Gesundheitsfragebogen“ (Stand eines Formulars, kein Inhalt) | Entscheidung, siehe Frage 4 | – / mittel / mittel | S | Nach der Entscheidung Namen weglassen oder Hilfe ergänzen |
| H2 | Berichte-Kopf, 1100 × 680, „Sehr groß“ | nachgestellt | Hinweise und letzter Reiter rechts abgeschnitten | Hinweis bricht um | mittel | K | Hinweis unter die Überschrift |
| H3 | Pflichtberichte, Arbeitszeit | nachgestellt | „48.8 h“ mit Punkt | „48,8 h“ | mittel | K | Deutsche Formatierung, weitere Stellen suchen |
| K3 | „Paar oder Spa-Tag“, anderes Datum im Feld „Wann“ | nachgestellt | Kopf, Vorschau und Knopf zeigen den alten Tag | Gewählter Tag sichtbar | mittel | K | Datum in Kopf und Knopf, Kalender springt mit |
| K6 | Terminfenster, gesperrte Knöpfe „Erledigt“, „Nicht erschienen“ | nachgestellt | Kein Hinweis beim Zeigen | „Verfügbar ab dem Tag des Termins.“ | mittel | K | Mit dem Knopf „Drucken“ der Kassa vergleichen, dort geht es |
| C1 | Neue Kundin, E-Mail „probe@“ | nachgestellt | Wird ohne Meldung angelegt | Fehler am Feld | mittel | K | Client und Server wie `CustomerAccounts.IsValidEmail` prüfen |
| C2 | Kundenkarte, Verlauf nach Auskunft | nachgestellt | Kein Name der Person | „… erstellt von …“ | mittel | S | Namen im Verlauf zeigen |
| C3 | Kundenkarte, „Daten als Datei (JSON)“ | nachgestellt | Dreimal kein Speicherdialog, keine Meldung | Speicherdialog | mittel | K | Mit E1 nachstellen |
| P3 | Rechnung mit Empfänger als PDF | nachgestellt | Befristung des Gutscheins fehlt | Wie auf Bildschirm und Bon | mittel | K | Zeile im Rechnungsdokument ergänzen |
| P4 | Kassa nach Storno | nachgestellt | Alter Stand bis „Aktualisieren“ | Sofort sichtbar | mittel | K | Reiter neu laden |
| P12 | „Einchecken und kassieren“ ohne Verbindung, erster Versuch | nachgestellt | Rückfrage verspricht die Rechnung, danach Fehlerleiste | Klare Aussage, was vorgemerkt ist | mittel | K | „Einchecken vorgemerkt“ |
| P13 | „Heute abzurechnen“ nach Ersatzbeleg | nachgestellt | Bezahlter Termin bleibt offen stehen | Sofort „Erledigt“ | mittel | K | Liste neu laden |
| B1 | Management-PDF, Vergleich mit anderen Spas | nachgestellt | Steht im PDF, obwohl das Häkchen fehlt; die Hilfe sagt das Gegenteil | Nur mit Häkchen, oder Hilfe ändern | mittel | K | Wahl an den Export geben, Excel und Word mitprüfen |
| B2 | Management-PDF, Aufbau | nachgestellt | „Das fällt auf“ steht am Ende | Nach Titel und Zeitraum | mittel | K | Reihenfolge ändern, lange Listen ans Ende |
| B7 | Berichte, gesperrtes „Mit KI auswerten“ | nachgestellt | Kein Hinweis | Tooltip mit Grund | mittel | K | Wie K6 |
| A3 | Assistent, Hinweis „Unvollständig“ | nachgestellt | Nennt „Stammdaten › …“, die App hat „Verwaltung › …“ | Weg wie in der App | mittel | K | Alle „Stammdaten ›“-Texte im Server anpassen |
| W2 | **Erledigt in T-253** (Handtest offen). Kundenbereich nach Ablauf der Stornofrist | nachgestellt | „Bitte rufen Sie uns an.“ ohne Nummer | Nummer als Link | mittel | K | `tel:`-Link des Standorts |

### 4.3 Leicht

| Nr | Stelle | Ist → Soll |
|---|---|---|
| V9 | Abrufprotokoll (Code; Tester / Opus / Fable: – / leicht / leicht, S) | `/anamnesis/check` und `GET /api/reports/locations/{id}/day-plan` (`ReportEndpoints.cs:27-61,103`) entschlüsseln den Bogen ohne Eintrag und liefern nur ja oder nein. Das entspricht ADR 0013, Nachtrag 19.11.2026. Der Tagesplan als PDF liest keine Gesundheitsdaten. Siehe Frage 5 |
| H10 | Erster Start mit neuem Profil (Protokoll und Code; – / leicht / leicht) | `app.log` meldet „konnten nicht gelöscht werden“, weil der Ordner fehlt → fehlender Ordner ist kein Fehler |
| H1 | Firmendaten, „Sehr groß“ | Feldlabel abgeschnitten → umbrechen |
| H4 | Berichte, „Groß“ | „Gutscheinverkau/f“, fünfte Kachel angeschnitten → Umbruch an der Wortgrenze |
| H7 | Toast „Schriftgröße nicht gespeichert“ | bleibt stehen → schließt nach erfolgreicher Wahl |
| H9 | Hilfe | „Erste Schritte“ zweimal → ein Eintrag |
| K2 | Paar mit „Name folgt“ | heißt „Spa-Tag 1/2“ → als Paar erkennen |
| K4 | Terminfenster, Geburtstag | Platzhalter abgeschnitten |
| C4 | „Gespeichert: …“ | nennt den vorgeschlagenen statt des gewählten Dateinamens |
| P5 | „Heute abzurechnen“ | „nicht eingecheckt“ und „fertig seit“ zugleich |
| P7 | Tooltips in der Kassa | bleiben stehen und verdecken Eingabefelder |
| P8 | Gutschein „Einzulösen bis“ in Österreich | Beispieldatum unter fünf Jahren |
| P9 | Kassa ohne Rechnung | „Alles gedeckt“ |
| P10 | Verschieben ohne Dienst | „Name: ist …“, Meldung bleibt stehen |
| P14 | Tagesabschluss-PDF und Beleg | verschiedene Anschrift, Zahl ohne Tausenderpunkt |
| L3 | Lager, Mengenfehler | Du-Form |
| L4 | Lager, „Nicht gebucht“ | verdeckt ein Feld und bleibt stehen |
| L6 | Lagerdetail | „8.9.2027“ statt „08.09.2027“ |
| T3 | Wochenplan maximiert | großer Leerraum über der Tabelle |
| B3 | Management-PDF | Wörter mitten umbrochen |
| B4 | Management-PDF, beste Gäste | Spalte „Letzter Besuch“ leer, Gäste mit 0 Besuchen |
| B5 | Offene Gutscheine | „Leistungsgutschein“ statt „Behandlungsgutschein“ |
| B6 | Berichte, Reiterwechsel | neuer Reiter öffnet mitten auf der Seite |
| V1 | Verlauf, Zahlungszeile | „von <kassierende Person>“ → „kassiert von“ |
| V2 | Verlauf | „Beleg Nr. … Nr. …“ doppelt |
| V3 | Verlauf, Anzahlung bar | Pille „Online“ |
| V4 | Anfragen | „Sprache de“ |
| V6 | Kosten | Feldlabel abgeschnitten |
| A1 | „KI und Hilfe“, Kopf | je Seite andere Form |
| A4 | Assistent | „Quelle unten“, sie steht oben |
| A5 | Assistent, Terminliste | Zeilen abgeschnitten, „Alle zeigen“ bringt eine Zeile |
| E2 | Import-Dialog, Schritt 3 | Esc schließt nicht |
| E3 | Import, Datumsformat | schlägt „JJJJ-MM-TT“ vor, übernimmt auch TT.MM.JJJJ; Handtest berichtigt, Feld erklären |
| W3 | Online-Buchung, Preis | 79 € und 69 € ohne Erklärung |
| W4 | Online-Buchung und Mail | „(Europe/Vienna)“ |
| W5 | „Mein Tag“, „Mit Passwort anmelden“ | führt auf eine Seite ohne Passwortfeld (nur diese Einrichtung geprüft) |

Ohne Nummer: Beim Laden der Buchung meldete die Konsole zweimal einen Skript-Ladefehler und 401; ohne sichtbare Folge, Ursache nicht geprüft. H6 ist zurückgezogen (Fehlbedienung beim Test).

### 4.4 Design- und Bedienvorschläge

| Nr | Vorschlag |
|---|---|
| H5 | „KI und Hilfe“ in der Kassa neben statt über „Bezahlen“ |
| H8 | „Verbindung prüfen“ gibt eine Rückmeldung |
| K5 | Sauna-Chip „max. 0 / 12“ statt „bis 0 / 12“ |
| P6 | Bei „Empfänger übernehmen?“ mit ungeprüfter UID ist „Zurück“ vorausgewählt |
| L5 | Bestellvorschlag mit Spaltenköpfen, höchstens eine Nachkommastelle |
| B8 | Offene Gutscheine gekürzt mit „alle zeigen“ |
| B9 | Cent-Abweichung zwischen den Netto-Summen benennen |
| V5 | Anfragen ohne Claude erkennen den Ort, wenn er eindeutig ist |
| V7 | „Marge zum Listenpreis“ und „Marge aus Belegen“ unterscheiden |
| V8 | Kostenrechnung auf höchstens zwei Nachkommastellen |
| A2 | Kontaktdaten nicht als Satz und Tabelle zugleich |

## 5. Entscheidungen und Fachfragen (offen, Auftraggeber)

1. **T2, Dienstplan-Aushang (entschieden 08.12.2026: nur „abwesend“, Notizen auf Wunsch; erledigt in T-258):** Er nennt „Krank“ samt interner Notiz. So ist er bestellt ([arbeitsanweisung-pdf-ausgaben.md](arbeitsanweisung-pdf-ausgaben.md)), also kein Programmfehler (Tester: schwer, Opus: Vorschlag, S). Vorschlag: am Aushang nur „abwesend“, Notizen nur auf Wunsch.
2. **P11, Kasse:** Ist ein Ersatzbeleg bei erreichbarer Kasse zulässig (RKSV)? Frage an die Steuerberatung. Wenn nein, wird P11 schwer.
3. **W1, Verbraucherrecht:** Darf eine Anzahlung verlangt werden, die von Anfang an nicht erstattbar ist, und wie muss das dastehen?
4. **A6 und A6b (entschieden 08.12.2026: Gastnamen und Krankenstand gehen nicht an die KI, Namen von Mitarbeitenden bleiben; die Fragen an die Datenschutzberatung bleiben offen):** Sollen Gast- und Personalnamen in den Tagesstart für die KI? Der Satz „Gästenamen und Gesundheitsdaten gehen nie an die KI“ in [ADR 0008](../entscheidungen/0008-ki-schlaegt-vor-mensch-bestaetigt.md) steht im Nachtrag zum Management-Bericht; der Tagesstart schickt Namen absichtlich. Ob Krankenstand und Fragebogenstand besondere Datenarten sind und was der noch offene Vertrag zur Auftragsverarbeitung abdecken muss, klärt die Datenschutzberatung. Nach Einschätzung der Prüfung ist ein namentlich genannter Krankenstand ein Gesundheitsdatum.
5. **V9:** Soll schon das Entschlüsseln protokolliert werden (wie beim Assistenten, ADR 0013, Nachtrag 08.12.2026) oder erst der Abruf der Hinweise (Nachtrag 19.11.2026)?

### Einschätzung zu den Fragen 2, 3 und 5 (08.12.2026)

Drei KI-Reviewer haben die Fragen unabhängig beantwortet: Steuer- und Kassenrecht, Prüfbehörde und Gast, Betrieb und Technik. Das ist **keine Rechtsberatung**. Die Quellen haben die Reviewer abgerufen, nicht ein zweites Mal geprüft. Entschieden ist damit noch nichts.

**Frage 2, P11 (3 von 3: nicht zulässig; Sicherheit mittel bis hoch)**
- Händische Belege erlaubt § 17 Abs. 5 RKSV nur bei einem Ausfall; maßgeblich ist der Zeitpunkt der Zahlung (§ 132a BAO). P11 gilt damit als schwer.
- Ursache: Das Merkmal Ersatzbeleg hängt an der Rechnung (`PosViewModel.Substitute.cs:199`, zurückgesetzt erst bei `SetBill(null)`), beim Bezahlen wird die Verbindung nicht geprüft.
- Weg, hier uneinig: Zwei wollen die Rechnung am Server anlegen und normal abschließen. Einer will die Eingabe in einem Aufruf an `substitute-receipts` senden (eine Transaktion, je Id nur einmal, signierter Beleg); der Ersatzbeleg folgt dann nur ohne Antwort. Empfehlung der leitenden Sitzung: der Weg in einem Aufruf.
- Offen für die Steuerberatung: Ist eine fehlende Verbindung zwischen Empfangs-PC und Server ein Ausfall der Registrierkasse? Darf der Hinweis „Nacherfassung zu Ersatzbeleg“ entfallen, wenn kein Ersatzbeleg entstand?
- Quellen (abgerufen 08.12.2026): [RKSV](https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=20009390), [§ 132a BAO](https://www.ris.bka.gv.at/NormDokument.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10003940&Paragraf=132a). Zum BMF-Erlass nennen die Reviewer verschiedene Fassungen; die geltende ist vor einer Berufung darauf zu prüfen.

**Frage 3, W1 (3 von 3: grundsätzlich zulässig, der heutige Text nicht; Sicherheit mittel)**
- Seite und Mail versprechen eine Erstattung bis zu einer Frist, die schon vorbei ist. Eine unklare Klausel ist unwirksam (§ 6 Abs. 3 KSchG), dann ist auch das Einbehalten angreifbar.
- Ändern: eigener Text vor dem Zahlknopf und in der Mail, ohne vergangenes Datum: Die Stornofrist ist abgelaufen, die Anzahlung wird bei Absage oder Nichterscheinen nicht erstattet. Dazu der Hinweis, dass kein Rücktrittsrecht besteht (§ 18 Abs. 1 Z 10 FAGG, Information nach §§ 4 und 8). Am vorsichtigsten: Der Betrieb kann die Anzahlung für kurzfristige Buchungen abschalten.
- Einbehalt kann gerichtlich gemäßigt werden (§ 7 KSchG); Erspartes und anderweitig Erworbenes ist anzurechnen (§ 1168 ABGB, § 27a KSchG).
- Offen für die Rechtsberatung: zulässige Höhe (vor allem 100 Prozent), Anrechnung bei neu vergebenem Termin, ob eine Spa-Behandlung eine Freizeitdienstleistung ist, Wortlaut, UWG.
- Quellen (abgerufen 08.12.2026): [FAGG](https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=20008847), [KSchG](https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10002462), [§ 1168 ABGB](https://www.ris.bka.gv.at/NormDokument.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10001622&Paragraf=1168).

**Frage 5, V9 (3 von 3: nicht jedes Entschlüsseln protokollieren; Sicherheit mittel bis niedrig)**
- Vorschlag für ADR 0013: Protokolliert wird, was eine Person oder ein Modell an Inhalt erfährt. Ein Eintrag je Aufruf des Tagesplans würde das Protokoll entwerten.
- Ausnahme: Das Allergie-Kennzeichen sagt selbst etwas über die Gesundheit. Höchstens ein Eintrag je Person, Gast und Tag, oder erst auf Klick zeigen.
- Auf Dauer: die Ja/Nein-Kennzeichen beim Speichern des Bogens berechnen; dann entschlüsselt der Tagesplan nichts.
- Eine ausdrückliche Pflicht zum Protokoll von Lesezugriffen fand keiner. Der Wortlaut der DSGVO (Art. 5, 24, 32) ließ sich nicht abrufen und ist **ungeprüft**. § 50 DSG gilt nach einem Reviewer nur für Sicherheits- und Strafbehörden ([DSG](https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10001597), abgerufen 08.12.2026).
- Geprüft und kein Fehler: „Anamnese prüfen“ hängt nicht eigens am Leserecht, jede Rolle mit Kalenderrecht hat es aber (`Access/Roles.cs`); das Backoffice erreicht den Tagesplan nicht.

Deutschland und die Schweiz sind nicht geprüft.

## 6. Pakete und Reihenfolge

| Paket | Inhalt | Funde | Braucht Antwort |
|---|---|---|---|
| 1 Gesundheitsdaten | Platzhalter-Gast sperren, Krankenstand aus den KI-Fakten | K1, A6b, A6 | A6: Frage 4 |
| 2 Geld und Zusagen | Anzahlung, Stornofrist | P1, W1, W2 | Wortlaut W1: Frage 3 |
| 3 Export und Dokumente | Saver und Picker, Zeichensatz, Rechnung, Management-PDF | E1, C3, T1, P3, B1, B2, C4 | – |
| 4 Kassa ohne Verbindung | Wiederverbinden, Listen neu laden | P11, P4, P12, P13 | Frage 2 für die Dringlichkeit |
| 4b Anzahlung kassieren (T-265) | Knopf im Terminfenster nach ADR 0047, Rezeption sieht „bezahlt“ (entschieden 08.12.2026: nach Paket 4) | Fund aus Paket 2 | – |
| 5 Breiten und Hinweise | Beleg, Lager, Berichte-Kopf, gesperrte Knöpfe | P2, L2, H2, K6, B7 | – |
| 6 Regeln und Texte | Chargen, E-Mail, Verlauf, Datum, Wege, Zahlen | L1, C1, C2, K3, H3, A3 | – |
| 7 Kleinkram | Abschnitt 4.3 und angenommene Vorschläge aus 4.4 | – | Fragen 1 und 5 |

## 7. Stand der Handtests

Die Spalten zählen die Schritte der [Themendateien](handtests/README.md). „Heute“ heißt: an diesem Tag neu als gesehen oder nicht bestanden eingetragen. Früher gesehene Schritte, die im Rundgang nur berührt wurden, behalten ihr altes Datum.

| Thema | Schritte | heute gesehen | heute nicht bestanden | weiter offen | Sonderumgebung |
|---|---:|---:|---:|---:|---:|
| Leiste, Schrift, Start | 36 | 5 | 1 | 5 | 10 |
| Kalender | 77 | 6 | 1 | 24 | 5 |
| Kunden | 20 | 2 | 0 | 7 | 6 |
| Kassa | 51 | 6 | 1 | 12 | 20 |
| Kassa einrichten | 23 | 0 | 0 | 0 | 6 |
| Lager | 11 | 0 | 0 | 2 | 0 |
| Team | 39 | 3 | 0 | 13 | 3 |
| Berichte | 61 | 0 | 2 | 12 | 27 |
| Verwaltung | 22 | 0 | 0 | 5 | 6 |
| Verlauf und Anfragen | 41 | 1 | 0 | 21 | 0 |
| Hilfe und Assistent | 38 | 0 | 0 | 9 | 17 |
| Export, Import, PDF | 67 | 7 | 2 | 44 | 14 |
| Web-Ansichten | 25 | 3 | 0 | 18 | 4 |
| Sonderumgebungen | 72 | 0 | 0 | 1 | 71 |

Zwei weitere Schritte stehen schon seit früher auf „nicht bestanden“ (Kalender 6, Berichte 13); sie wurden nicht erneut geprüft.

Im [Eingang](handtests.md): T-173 bestanden; T-189 (Schritte 4 und 5) und T-239 (Schritt 1) nicht bestanden. Teilweise geprüft und weiter offen: T-147, T-148, T-149, T-166, T-183, T-197, T-205, T-219, T-237, T-241, T-242, T-245.

## 8. Nicht geprüft

- TSE, Drucker, Azure, echter Server und DNS, zweiter PC, Versand nach außen.
- Alles mit Claude-Schlüssel, darunter T-247 und die KI-Zusammenfassungen. A6 und A6b sind deshalb nur am Code belegt.
- Einzelplatz und Sonderfälle: gar nicht durchgeführt.
- Kalender, zweites Paket (Ausfall-Assistent, T-156, T-180) und T-186, T-213.
- Rollenwechsel: Rezeption und Standortleitung (unter anderem T-158, T-182, T-185, T-187, T-196).
- Kassa einrichten: in diesem Lauf nicht angefasst.
- Excel- und Word-Ausgaben, Zwischenablage, geänderte Windows-Textgröße.
- Weitere Eingangsblöcke ohne Eintrag in Abschnitt 7.

**Hinweise zum Stand:** Die CI von `bf3bb1a3` war bei Beginn in den Ansichtstests rot; T-248 (`bce03f96`) hat die Tests angepasst; die CI dieses Standes ist grün. Die zwei Container-Images des Teststacks liegen über 200 MB (`postgres:17-alpine` 278 MB, API 259 MB); sie liefen nur lokal.
