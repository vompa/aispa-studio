# Handtests: Lager

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Inhaberin anmelden, Standort Graz Zentrum, **Verwaltung** › **Lager** öffnen. Abweichung: Schritt 11 meldet sich als Rezeption an.

## Reiter „Zu tun“

1. Das Lager öffnen und die Schiene und die Kacheln ansehen.
Expected: Die Schiene zeigt „Zu tun“, „Bestand“, „Bestellen“ und „Inventur“ („Übersicht“ gibt es nicht mehr). Über allen Reitern stehen die Kacheln „Lagerwert“, „Nachbestellen“, „Unter Minimum“, „Chargen laufen ab“ und „Mehrverbrauch“; im Reiter „Zu tun“ folgen „Was ist zu tun“ und der Abschnitt „Verbrauch“.
Quelle: #082.1 (T-061) · Stand: gesehen 30.11.2026

2. Auf die Kachel **Mehrverbrauch** klicken.
Expected: Die Seite rollt zum Abschnitt „Verbrauch“.
Quelle: #082.6 (T-061) · Stand: gesehen 30.11.2026

## Reiter „Bestand“

3. Den Reiter **Bestand** wählen und ohne Lagerort die Spalte „Reicht für“ ansehen.
Expected: Für Material mit hinterlegter Packung steht eine Zahl an Behandlungen; Material ohne hinterlegte Packung hat keine Zahl.
Quelle: #006.1 (T-021) · Stand: gesehen 30.11.2026

4. Einen Lagerort wählen (z. B. „Hauptlager“ und ein Kabinenregal).
Expected: „Reicht für“ rechnet mit der Menge an diesem Ort und ist für Material mit hinterlegter Packung nicht leer. Bei Material ohne hinterlegte Packung bleibt die Spalte leer (am 30.11.2026 im Lagerort „Schrank Kosmetikraum Graz“ bei allen vier Materialien leer, Ursache nicht geklärt).
Quelle: #006.2 (T-021) · Stand: offen (im Lagerort „Hauptlager“ ist „Reicht für“ gefüllt (16 und 75 Behandlungen); im Lagerort „Schrank Kosmetikraum Graz“ bleibt die Spalte bei allen vier Materialien leer, ob diese Materialien eine hinterlegte Packung haben, wurde nicht geprüft)

5. Einen Ort mit sehr wenig Material wählen.
Expected: Der Chip „nachbestellen“ erscheint für Material, das dort nur für wenige Behandlungen reicht oder unter dem Mindestbestand liegt.
Quelle: #006.3 (T-021) · Stand: gesehen 30.11.2026

6. Zum Reiter **Zu tun** wechseln und auf die Kachel **Unter Minimum** klicken.
Expected: Der Reiter „Bestand“ ist gewählt, bei „Ansicht“ steht „Material“, „Nur unter Minimum“ ist angehakt.
Quelle: #082.2 (T-061) · Stand: gesehen 30.11.2026

7. Bei **Ansicht** erst **Chargen**, dann **Bewegungen** wählen.
Expected: Der Reiter „Bestand“ bleibt gewählt. Bei „Chargen“ stehen die Ablauflisten und das Feld „Lagerort“ fehlt; bei „Bewegungen“ steht die Liste mit „Charge zurückverfolgen“ darunter. Gibt es offene Chargen, steht ihre Zahl als „Chargen (n)“ in jeder Ansicht; ohne offene Chargen steht keine Zahl (Erwartung am 30.11.2026 an `StockViewModel.BatchesViewLabel` angepasst, mit offenen Chargen noch nicht gesehen).
Quelle: #082.3 (T-061) · Stand: offen (Ansicht „Chargen“ zeigt die Ablaufliste ohne Feld „Lagerort“ und „Keine Aufgaben. Es läuft gerade keine Charge ab.“, ohne Zahl; Ansicht „Bewegungen“ zeigt die Liste, „Charge zurückverfolgen“ darunter wurde nicht gesehen; Beispieldaten haben keine offenen Chargen, „Chargen (n)“ nicht herstellbar)

## Einrichtung

8. Oben rechts auf **Einrichtung** klicken.
Expected: Statt der Schiene stehen „Zurück“, „Einrichtung“ und die Wahl „Lagerorte“ und „Lieferanten“. Die Lagerorte sind offen; Suchfeld und „Bewegung buchen“ fehlen.
Quelle: #082.4 (T-061) · Stand: gesehen 30.11.2026

9. **Lieferanten** wählen, danach auf **Zurück** klicken.
Expected: Erst steht die Liste der Lieferanten da, nach „Zurück“ wieder der Bestand in der Ansicht „Bewegungen“.
Quelle: #082.5 (T-061) · Stand: gesehen 30.11.2026

## Fenstergröße und Rolle

10. Das Fenster so schmal wie möglich ziehen (1100 px) und danach maximieren.
Expected: Schmal steht die Schiene in einer Zeile, die Werkzeuge stehen rechtsbündig in der Zeile darunter, nichts ist abgeschnitten. Maximiert stehen die Werkzeuge rechts neben der Schiene.
Quelle: #082.7 (T-061) · Stand: gesehen 30.11.2026

11. Als Rezeption anmelden und das Lager öffnen.
Expected: Die Schiene zeigt „Zu tun“, „Bestand“ und „Bestellen“; im Bestand gibt es die Ansichten „Material“ und „Bewegungen“. „Einrichtung“, die Kachel „Nachbestellen“ und der Abschnitt „Verbrauch“ fehlen.
Quelle: #082.8 (T-061) · Stand: gesehen 30.11.2026

## Gestrichen

Nichts gestrichen. Der Wortlaut „Übersicht“ (#082.1, #082.6, #082.8) ist an die Schiene „Zu tun“ angepasst: `git grep -n "Content=\"Zu tun\"" -- src` findet `src/AispaStudio.Desktop/Views/StockView.axaml:43`.

Result: ☐
