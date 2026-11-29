---
art: ablauf
bereich: Berichte
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Pflichtberichte, DEP, Datenerfassungsprotokoll, DSFinV-K, TSE-Export, TAR, RKSV, Kassennachschau, Betriebsprüfung, Finanzamt, Prüfung, FinanzOnline, Belegcheck, Jahresbeleg, Gutscheinverbindlichkeiten, Arbeitszeitaufzeichnung, Arbeitszeitgesetz, compliance, tax audit, export
---
# Pflichtberichte abrufen, DEP und DSFinV-K herunterladen

Der Abschnitt „Pflichtberichte“ im Reiter „Berichte“ zeigt je Standort die Kassen mit ihren Pflichten, die Dateien für eine Prüfung, die offenen Gutscheine und die Arbeitszeitaufzeichnung des Monats.

## Pflichtberichte öffnen {#oeffnen}

1. In der Windows-App unter „Verwaltung“ **Zahlen** öffnen und den Reiter **Berichte** wählen. Der Abschnitt **Pflichtberichte** steht unter dem Management.
2. **Standort** im Kopf der Maske und **Datum** im Kopf des Abschnitts wählen. Das Datum bestimmt den Monat der Arbeitszeitaufzeichnung und das Ende der Exporte.

![Pflichtberichte mit Kassen](images/app/verwaltung-berichte-pflichtberichte.png)

Oben stehen Fristen, zum Beispiel bis 15. Februar die Prüfung des Jahresbelegs mit der Belegcheck-App oder ein Ausfall der Signatureinrichtung seit mehr als 48 Stunden, der in FinanzOnline zu melden ist. Je Kassa folgen Land, Zertifikat, Inbetriebnahme, letzter Monats- und Jahresbeleg und die Pflichten des Landes.

## Österreich: DEP herunterladen {#dep}

1. Bei der Kassa **Datenerfassungsprotokoll (DEP) herunterladen** anklicken.
2. Die Datei wird gespeichert. Sie enthält alle signierten Belege dieser Kassa.

Das DEP (Datenerfassungsprotokoll) ist die Aufzeichnung aller signierten Belege einer Kassa; es mindestens vierteljährlich extern sichern.

## Deutschland: DSFinV-K und TSE-Export {#dsfinvk}

Die DSFinV-K ist die „Digitale Schnittstelle der Finanzverwaltung für Kassensysteme“, das Dateiformat für eine Kassenprüfung. Die TSE ist die technische Sicherheitseinrichtung, die jeden Beleg signiert; ihr Export ist die Datei mit diesen Signaturdaten. „TSE-Export aufbewahren“ bei der Kassa erinnert daran, ihn aufzubewahren.

1. Bei der Kassa **DSFinV-K seit Jahresbeginn herunterladen** anklicken. Die Datei reicht vom 1. Jänner bis zum gewählten Datum.
2. Für die Daten der TSE **TSE-Export anfordern** anklicken. Die Meldung „TSE-Export angefordert. Er steht gleich in der Liste.“ erscheint.
3. Warten, bis in der Liste „fertig“ steht, dann den Link mit dem Dateinamen anklicken.

Der TSE-Export läuft im Hintergrund, weil eine Cloud-TSE dafür länger braucht. Solange einer läuft, lässt sich kein zweiter anfordern.

## Schweiz {#schweiz}

Für Schweizer Kassen gibt es keinen eigenen Download; dort gilt die Aufbewahrung von Belegen und Journal für 10 Jahre.

## Gutscheine und Arbeitszeit {#weitere}

- **Gutscheine**: Zahl und Summe der offenen Gutscheine als Verbindlichkeit, aktueller Stand.
- **Arbeitszeitaufzeichnung laut Dienstplan**: je Person Stunden, Arbeitstage, Urlaub und Krankenstand im Monat, dazu Hinweise nach dem Arbeitszeitrecht (z. B. zu lange Dienste oder zu kurze Ruhezeit).

Dieselben Zahlen stehen im Überblick des Managements als Karten **Gutscheine** und **Arbeitszeit laut Dienstplan**, mit dem Datum dieses Abschnitts; siehe [Was angezeigt wird](hilfe:berichte-kennzahlen-ansehen#inhalt).

## Gut zu wissen {#hinweise}

- Inhaber, Manager, Standortleitung und Backoffice. Die Summe der offenen Gutscheine und die Downloads von DEP, DSFinV-K und TSE-Export gibt es nur mit dem Recht „Berichte mit Beträgen“ ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)); ohne das Recht steht „Beträge nur mit Berechtigung“.
- Den Buchhaltungsexport für die Steuerberatung gibt es unter „Buchhaltung“: [Export für die Buchhaltung erstellen](hilfe:buchhaltung-export-erstellen).
