---
art: ablauf
bereich: Berichte
oberflaeche: verwaltung
rollen: leitung, inhaber, manager
seite: verwaltung
stichwoerter: Pflichtberichte, DEP, Datenerfassungsprotokoll, DSFinV-K, TSE-Export, TAR, RKSV, Kassennachschau, Betriebsprüfung, Finanzamt, Prüfung, FinanzOnline, Belegcheck, Jahresbeleg, Gutscheinverbindlichkeiten, Arbeitszeitaufzeichnung, Arbeitszeitgesetz, compliance, tax audit, export
---
# Pflichtberichte abrufen, DEP und DSFinV-K herunterladen

Der Abschnitt „Pflichtberichte“ im Reiter „Berichte“ zeigt je Standort die Kassen mit ihren Pflichten. Er zeigt auch die Dateien für eine Prüfung und die offenen Gutscheine. Dazu kommt die Arbeitszeitaufzeichnung des Monats.

## Pflichtberichte öffnen {#oeffnen}

1. In der Windows-App unter „Verwaltung“ **Zahlen** öffnen und den Reiter **Berichte** wählen. Der Abschnitt **Pflichtberichte** steht unter dem Management.
2. **Standort** im Kopf der Seite und **Datum** im Kopf des Abschnitts wählen. Das Datum bestimmt den Monat der Arbeitszeitaufzeichnung und das Ende der Exporte.

![Pflichtberichte mit Kassen](images/app/verwaltung-berichte-pflichtberichte.png)

Oben stehen Fristen, zum Beispiel:

- Bis 15. Februar die Prüfung des Jahresbelegs mit der Belegcheck-App.
- Ein Ausfall der Signatureinrichtung seit mehr als 48 Stunden. Die Signatureinrichtung erzeugt die Signatur (der vorgeschriebene Prüfcode auf jedem Beleg) für jeden Beleg. Den Ausfall ohne unnötigen Aufschub über FinanzOnline melden, im Allgemeinen längstens binnen einer Woche.
- Ist ein gemeldeter Ausfall vorbei, auch das Ende über FinanzOnline melden.

Je Kassa folgen Land, Zertifikat, Inbetriebnahme, letzter Monats- und Jahresbeleg und die Pflichten des Landes.

## Österreich: DEP herunterladen {#dep}

1. Bei der Kassa **Datenerfassungsprotokoll (DEP) herunterladen** anklicken.
2. AISPA Studio speichert die Datei. Die Datei enthält alle signierten Belege dieser Kassa.

Das Datenerfassungsprotokoll (DEP) ist die vorgeschriebene Liste aller Belege der Kassa. Das DEP mindestens vierteljährlich extern sichern.

## Deutschland: DSFinV-K und TSE-Export {#dsfinvk}

Die DSFinV-K ist die „Digitale Schnittstelle der Finanzverwaltung für Kassensysteme“, das Dateiformat für eine Kassenprüfung. Die TSE ist die technische Sicherheitseinrichtung und das Pflichtgerät für Kassen in Deutschland. Die TSE signiert jeden Beleg. Der Export der TSE ist die Datei mit diesen Signaturdaten. Bei der Kassa zeigt „TSE-Export aufbewahren“ einen Hinweis: Den Export aufbewahren.

1. Bei der Kassa **DSFinV-K seit Jahresbeginn herunterladen** anklicken. Die Datei reicht vom 1. Jänner bis zum gewählten Datum.
2. Für die Daten der TSE **TSE-Export anfordern** anklicken. Die Meldung „TSE-Export angefordert. Er steht gleich in der Liste.“ erscheint.
3. Warten, bis in der Liste „fertig“ steht, dann den Link mit dem Dateinamen anklicken.

Der TSE-Export läuft im Hintergrund, weil eine Cloud-TSE dafür länger braucht. Solange ein TSE-Export läuft, kann niemand einen zweiten anfordern.

## Schweiz {#schweiz}

Für Schweizer Kassen gibt es keinen eigenen Download. Dort gilt die Aufbewahrung von Belegen und Journal für 10 Jahre.

## Gutscheine und Arbeitszeit {#weitere}

- **Gutscheine**: Zahl und Summe der offenen Gutscheine als Verbindlichkeit, aktueller Stand. Bei verschiedenen Währungen steht statt der Summe „Keine Summe: Standorte mit verschiedenen Währungen“.
- **Arbeitszeitaufzeichnung laut Dienstplan**: je Person Stunden, Arbeitstage, Urlaub und Krankenstand im Monat. Dazu kommen Hinweise nach dem Arbeitszeitrecht, zum Beispiel zu lange Dienste oder zu kurze Ruhezeit.
- Den Krankenstand je Person sehen nur Inhaber, Manager, Standortleitung und Backoffice. Der Rezeption fehlt er, auch mit „Berichte mit Beträgen“. Im Dienstplan und im Tagesstart steht er weiter.

Dieselben Zahlen stehen im Überblick des Managements als Karten **Gutscheine** und **Arbeitszeit laut Dienstplan**. Die Karten zeigen das Datum dieses Abschnitts. Mehr dazu unter [Was angezeigt wird](hilfe:berichte-kennzahlen-ansehen#inhalt).

## Gut zu wissen {#hinweise}

- Inhaber, Manager, Standortleitung und Backoffice. Diese Teile gibt es nur mit dem Recht „Berichte mit Beträgen“ ([Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen)): die Summe der offenen Gutscheine und die Downloads von DEP, DSFinV-K und TSE-Export. Ohne das Recht steht „Beträge nur mit Berechtigung“.
- Den Buchhaltungsexport für die Steuerberatung gibt es unter „Buchhaltung“: [Export für die Buchhaltung erstellen](hilfe:buchhaltung-export-erstellen).
