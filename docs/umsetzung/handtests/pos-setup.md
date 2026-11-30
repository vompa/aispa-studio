# Handtests: Kassa einrichten

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, Ressource `windows-app`, als Inhaberin in einem isolierten Test-Spa mit Standort und je einer österreichischen und deutschen Übungskassa; keine echten Umsätze verwenden. Bei mehreren PCs zuerst auf jedem PC alle Ersatzbelege derselben Kassa abgleichen, auch abgelehnte Einträge klären. Abweichungen stehen am Abschnitt.

Geprüft am 28.11.2026 in einer eigenen Testumgebung, siehe [Kassa-Handtest vom 28.11.2026](../kassa-handtest-2026-11-28.md); die Prüfliste dort nennt je Schritt, was nativ bedient und was nur durch Test geprüft ist. Offen bleiben die Schritte mit eigener Umgebung (echter Anbieter, Dezembertermine, Papierdruck) und die Befunde des Berichts vor einer Freigabe.

## Kassa anlegen

1. **Verwaltung** › **Kassa & Geld** › **Kassen** öffnen und **Kassa anlegen** wählen.
Expected: Der eigene Assistent öffnet. Nur erlaubte Standorte stehen zur Wahl; **Zurück** und **Schließen** sind während der laufenden Anlage gesperrt.
Quelle: #154.1 (T-142) · Stand: gesehen 28.11.2026 (Sperre von Zurück und Schließen während der Anlage und der Rechtefilter nur durch Test geprüft)

2. Österreich und danach Deutschland mit dem jeweiligen Testanbieter ausprobieren. Die Übungsbestätigung zunächst leer lassen und die Anlage versuchen, danach bestätigen.
Expected: Ohne ausdrückliche Bestätigung wird keine Kassa angelegt. Nach Bestätigung und gültigen Daten entsteht genau eine Kassa mit Startbeleg und festem Übungshinweis. Erneutes Anlegen ist auf dem Abschluss nicht möglich.
Quelle: #154.2 (T-142) · Stand: gesehen 28.11.2026

3. In der Schweiz eine echte Kassa ohne Signatureinrichtung anlegen; den Übungsweg gesondert ausprobieren.
Expected: Die gewählte Art bleibt nach der Anlage unveränderlich. Für den Echtbetrieb einer bisher geübten Kassa wird eine neue Kassa mit neuer Kennung angelegt.
Quelle: #154.3 (T-142) · Stand: gesehen 28.11.2026 (nur isolierte Testdaten)

## Übungsbeleg und lange Kassa-ID

4. An einer Übungskassa (Österreich oder Deutschland) einen Testverkauf abschließen. Das Beleg-PDF, den Beleg und seine Zweitschrift ansehen.
Expected: PDF und Zweitschrift zeigen dauerhaft „ÜBUNGSKASSA – kein gültiger Beleg“; die Maske zeigt das feste Übungsband und „Test-Signatur“.
Quelle: #151.1 (T-138), #152.5 (T-141) · Stand: gesehen 28.11.2026

5. Den Testbon in 32 und 42 Spalten ausgeben, mit einer 50-stelligen Kassa-ID.
Expected: Die vollständige Kennung bleibt lesbar; Übungshinweis und Betrag sind vorhanden. Der physische Bondrucker wird gesondert in Schritt 23 geprüft.
Quelle: #151.2 (T-138) · Stand: gesehen 28.11.2026 (Druckdaten mit 32 und 42 Zeichen; Papier siehe Schritt 23)

6. Für die deutsche Übungskassa den TSE-Export anfordern und das Archiv öffnen.
Expected: Der Auftrag wird fertig; die Protokolle tragen die vollständige Kassa-ID im Dateinamen.
Quelle: #151.3 (T-138) · Stand: gesehen 28.11.2026

## Kassenverwaltung und Anbieter

7. **Verwaltung** › **Kassa & Geld** › **Kassen** öffnen, mit der Tastatur eine Kassa auswählen und den Anbieterabschnitt öffnen.
Expected: Land, Übungsstatus und Zustand sind lesbar; eine fremde Kassa lässt sich nicht außer Betrieb nehmen. Anbieter und Verbindungsprüfung sind sichtbar; bei den eingebauten Anbietern werden keine erfundenen Zugangsfelder angezeigt (die eingebauten Testanbieter haben keine Zugangsfelder, reale Anbieter sind nicht angebunden).
Quelle: #152.1 (T-141), #153.1 (T-139) · Stand: gesehen 28.11.2026 (fremde Stelle nur durch Test geprüft)

8. **Verbindung prüfen** wählen, danach mit einem Rezeptionskonto denselben Verwaltungsweg aufrufen.
Expected: Die Inhaberin erhält das Prüfergebnis. Die Rezeption kann keine Anbieterzugänge lesen, ändern oder löschen.
Quelle: #153.2 (T-139) · Stand: gesehen 28.11.2026

9. Bei einer späteren echten Anbindung den providerbezogenen Ablauf mit dessen Testzugang prüfen: speichern, nur konfigurierten Stand erneut laden, Verbindung prüfen, löschen und Ausfallbeleg erzeugen.
Expected: Kein Geheimnis wird zurückgelesen oder protokolliert. Nach Löschen bleiben die Daten gelöscht. Mit den eingebauten feldlosen Testanbietern ist dieser Fall nicht vor Ort ausführbar; die automatisierten Integrationstests nutzen dafür ausschließlich einen Testadapter (Tests zu den Zugangsdaten: `FiscalCredentialsTests`).
Quelle: #153.3 (T-139) · Stand: Sonderumgebung: Kasse mit TSE (kein echter Anbieter angebunden; die Adapterfälle sind laut Bericht vom 28.11.2026 durch Integrationstests belegt)

## Außerbetriebnahme und Offline-Stand

10. Einen lokalen Ersatzbeleg dieser Kassa vormerken und die Außerbetriebnahme versuchen.
Expected: Kein Abschluss wird gesendet; der Hinweis führt zum Abgleich. Ein ungelöster abgelehnter Ersatzbeleg sperrt den Vorgang ebenfalls.
Quelle: #152.2 (T-141) · Stand: gesehen 28.11.2026

11. Den Ersatzbeleg nacherfassen und die (letzte bereite) Kassa mit der Rückfrage außer Betrieb nehmen; danach die Firmendaten öffnen.
Expected: Die Kassa ist inaktiv. Nach Wegfall der letzten Kassa ist keine alte Rechnung mehr zum Kassieren offen; bei weiteren aktiven Kassen bleibt der passende Rechnungswechsel möglich. Die eigene Karte der Firmendaten wechselt von „Bereit“ zu „Offen“; bei einer verwendbaren Übungskassa zeigt sie „Übungsbetrieb“ und bleibt sichtbar.
Quelle: #152.3 (T-141), #154.4 (T-142) · Stand: gesehen 28.11.2026

12. Die App schließen, die Verbindung im isolierten Test trennen und die App neu starten.
Expected: Die außer Betrieb genommene Kassa steht auch im gespeicherten Stand inaktiv; sie kann nicht für einen neuen Ersatzbeleg gewählt werden.
Quelle: #152.4 (T-141) · Stand: gesehen 28.11.2026

13. Einen Statusabruf im isolierten Test einmal scheitern lassen und danach die Firmendaten erneut öffnen.
Expected: Der letzte erfolgreiche Kartenstand bleibt sichtbar, der Hinweis bietet Wiederholen. Nach Erholung wird der aktuelle Zustand angezeigt; eine erfolgreich angelegte Kassa wird nicht erneut angelegt.
Quelle: #154.5 (T-142) · Stand: gesehen 28.11.2026

## Länderabschnitte: FinanzOnline und ELSTER

Start: wie oben, mit österreichischer und deutscher Übungskassa; ausschließlich Übungsdaten, als berechtigte Inhaberin.

14. Für die österreichische Kassa **Registrierungsdaten laden** wählen. Ein Feld über **Kopieren** in einen lokalen Testeditor übernehmen.
Expected: Der übernommene Wert entspricht dem gewählten Feld. Der Abschnitt warnt vor der Registrierung einer Übungskassa. Keine Werte werden an FinanzOnline übertragen.
Quelle: #156.1 (T-143) · Stand: gesehen 28.11.2026

15. Die Verbindung der App trennen. Den Abruf und das Kopieren wiederholen, die Kassa wechseln und die Kassenverwaltung offline erneut öffnen.
Expected: Alte Schlüsselwerte erscheinen nicht erneut. Kopieren und Nachladen sensibler Werte sind offline gesperrt. Die übrigen erlaubten Offline-Ansichten bleiben benutzbar.
Quelle: #156.2 (T-143) · Stand: gesehen 28.11.2026

16. Die Verbindung wiederherstellen, die Startbelegprüfung bestätigen und die Kassenverwaltung erneut öffnen. Datum und Person kontrollieren, dann **Zurücknehmen** wählen. Danach die deutsche Übungskassa ansehen.
Expected: Die Bestätigung bleibt beim Wiederöffnen erhalten. Nach dem Zurücknehmen steht die Prüfung wieder offen. Die deutsche Übungskassa zeigt den Hinweis zur Meldung über ELSTER und keine FinanzOnline-Felder.
Quelle: #156.3 (T-143) · Stand: gesehen 28.11.2026

## Jahresbeleg (Österreich)

Start: zwei österreichische Übungskassen mit Testumsätzen im Dezember. Den manuellen Weg ab dem tatsächlichen 15. Dezember prüfen; für frühere Simulationen gibt es den kontrollierten API-Testhost mit `MovableTime` in den automatisierten Tests. Die Rechneruhr bleibt unverändert.

17. Ab dem 15. Dezember an der ersten Kassa **Jahresbeleg erstellen** wählen und den angezeigten Beleg öffnen. Den Vorgang mit demselben Stand erneut versuchen.
Expected: Es gibt genau einen gültigen signierten Abschluss für das vorbereitete Jahr.
Quelle: #155.1 (T-140) · Stand: Sonderumgebung: Kasse mit TSE (nur ab dem tatsächlichen 15. Dezember; am 28.11.2026 mit vorgegebener Zeit durch Test geprüft)

18. Diesen Beleg als geprüft bestätigen und an derselben Kassa einen weiteren Dezemberumsatz kassieren. Den Jahresbeleg erneut erstellen.
Expected: Abschluss und Prüfung werden wieder offen. Der neue Jahresbeleg enthält den aktualisierten Zähler. Erst eine Bestätigung dieses Belegs zeigt die Prüfung wieder als erledigt.
Quelle: #155.2 (T-140) · Stand: Sonderumgebung: Kasse mit TSE (nur ab dem tatsächlichen 15. Dezember; am 28.11.2026 mit vorgegebener Zeit durch Test geprüft)

19. Im vorbereiteten Fall eines offenen früheren Jahres mit falschem Zähler oder uneindeutiger Historie den Prüfstand öffnen.
Expected: Der Fall bleibt erkennbar offen. Der unklare Beleg lässt sich nicht als gültiger Vorjahresabschluss bestätigen.
Quelle: #155.3 (T-140) · Stand: Sonderumgebung: Kasse mit TSE (braucht einen vorbereiteten Fiskalbestand; am 28.11.2026 durch Test geprüft)

20. Die zweite Übungskassa am tatsächlichen 31. Dezember über 23:30 Uhr Ortszeit mit laufender API beobachten, ohne Systemzeit oder Zeitzone zu verstellen. Den ersten Folgebeleg an einer separaten vorbereiteten Kassa mit ausgefallenem Zeitplan prüfen.
Expected: Der Zeitplan erzeugt einen fehlenden Abschluss bei laufender API. Beim ausgefallenen Zeitplan löst der erste Folgebeleg die Nachholung aus. Jeweils Abschlussjahr, Belegnummer und Zähler dokumentieren.
Quelle: #155.4 (T-140) · Stand: Sonderumgebung: Kasse mit TSE (nur am tatsächlichen 31. Dezember; am 28.11.2026 im Testhost geprüft)

## Hilfe und Assistent

21. Den allgemeinen Assistenten „Betrieb einrichten“ öffnen.
Expected: Er zählt fünf Schritte. Die Kassa hat ihre eigene Karte und ihren eigenen Assistenten.
Quelle: #154.6 (T-142) · Stand: gesehen 28.11.2026

22. Die Hilfe aus der Karte „Kassa einrichten“, dem Assistenten und der Kassenverwaltung öffnen. In den Länderansichten die Fragezeichen bei „Signatureinrichtung“, „Für FinanzOnline“, „Meldung über ELSTER“ und „Bestätigungen“ öffnen.
Expected: Jedes Fragezeichen öffnet das passende Hilfethema oder den passenden Abschnitt. Bilder zeigen Übungsdaten. Die Seite „Erste Schritte“ führt zur eigenen Karte.
Quelle: #157.1 (T-144) · Stand: gesehen 28.11.2026

## Beleg auf Papier

Start: wie oben, mit angeschlossenem Bondrucker.

23. An der deutschen Übungskassa einen isolierten Testverkauf abschließen. Den Beleg in der App öffnen, als PDF speichern und auf dem Bondrucker ausgeben. Die Zweitschrift prüfen.
Expected: App, PDF, Bon und Zweitschrift kennzeichnen die Übungskassa. Die vollständige Kassen-ID ist lesbar. Belegnummer, Betrag und Übungshinweis sind in allen Ausgaben nachvollziehbar.
Quelle: #157.2 (T-144) · Stand: Sonderumgebung: Drucker (Druckdaten und PDF am 28.11.2026 gesehen; Papierbild, QR-Scan und Schnitt offen)

## Gestrichen

Keine: Alle 26 Schlüssel stehen in einer `Quelle:`-Zeile.

Result: ☑ (30.11.2026; Schritte mit eigener Umgebung bleiben am Schritt sichtbar)
