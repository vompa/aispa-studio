---
art: einstellung
bereich: Kassa
oberflaeche: verwaltung
rollen: leitung, inhaber
seite: verwaltung
stichwoerter: Kassen, Kassen-ID, Kurzname, Übungskassa, Testkassa, Signatur, Anbieter, RKSV, TSE, FinanzOnline, FON, ELSTER, Startbeleg, Jahresbeleg
---
# Kassa einrichten

Unter **Verwaltung** › **Kassa & Geld** › **Kassen** stehen die Kassen mit Standort, Status und Signatureinrichtung. **Kassa anlegen** öffnet den Assistenten.

Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg. Die Signatureinrichtung erzeugt die Signatur für jeden Beleg.

Solange die Kassa noch offen oder im Übungsbetrieb ist, führt auch **Kassa einrichten** zu dieser Seite. **Kassa einrichten** steht auf der gleichnamigen Karte unter [Firmendaten](hilfe:firmendaten#kassa-einrichten).

## Kassen und Bereitschaft {#kassen}

Die ausgewählte Kassa zeigt bei Bedarf, warum sie noch keine Belege ausstellen kann. **Außer Betrieb nehmen** beendet das Kassieren an dieser Kassa.

Wer den Standort verwalten darf, darf dort Folgendes:

- Kassen anlegen und außer Betrieb nehmen
- Zugangsdaten verwalten
- Registrierungsdaten abrufen
- Bestätigungen pflegen

![Kassenverwaltung mit einer österreichischen Übungskassa und einer Schweizer Kassa für den Echtbetrieb](images/app/verwaltung-kassen-aktiv.png)

Die Karte „Kassa einrichten“ zeigt den Stand an dieser Stelle.

- „Offen“ bedeutet, dass hier eine verwendbare Kassa fehlt. Die Karte nennt den Grund, auch wenn schon eine Kassa angelegt ist.
- „Übungsbetrieb“ bedeutet, dass hier eine Übungskassa verwendbar ist.
- „Bereit“ bedeutet, dass hier eine aktive Kassa für den Echtbetrieb Belege ausstellen kann. In Österreich und Deutschland gehören dazu ein Startbeleg und eine erreichbare Signatureinrichtung. Der Startbeleg ist der erste Beleg einer neuen Kassa.

## Konto für die Sofortüberweisung {#sofortueberweisung}

An einer Kassa in Betrieb lassen sich Kontoinhaber, IBAN und BIC jederzeit ändern. Das darf, wer den Standort verwalten darf. Die Karte **Sofortüberweisung** zeigt den hinterlegten Kontoinhaber und die IBAN.

1. **Verwaltung** › **Kassa & Geld** › **Kassen** öffnen und die Kassa wählen.
2. In der Karte **Sofortüberweisung** auf **Bearbeiten** klicken.
3. Die Angaben eintragen und **Speichern** wählen.

- „Kontoinhaber“ ist der Name des Empfängers im QR-Code. Zu einer IBAN ist er Pflicht.
- „IBAN“ ist das Konto, auf das der Gast überweist. Die Kassa prüft die Prüfziffer.
- „BIC“ ist die Kennung der Bank und kann leer bleiben.

Der nächste QR-Code zeigt die neuen Angaben. Ohne IBAN an der Kassa gilt das Konto aus den Firmendaten. Das gilt nur für Standorte ohne eigene Firma. Belege und Belegkopf ändern sich dadurch nicht.

## Angaben im Assistenten {#angaben}

### Standort und Land {#angaben-standort}

- „Standort“ ordnet die Kassa einem Standort zu.
- „Land der Kassa“ bestimmt Kassenrecht, Steuersätze und Signatureinrichtung.

### Signatureinrichtung wählen {#angaben-signatureinrichtung}

- „Signatureinrichtung“ zeigt die verfügbaren Anbieter.
- Österreich verwendet „AT0-Testeinrichtung“.
- Deutschland verwendet „Test-TSE“. Die TSE ist das Pflichtgerät für Kassen in Deutschland.
- Die Schweiz verwendet „Ohne Signatureinrichtung“.
- Diese Auswahlmöglichkeiten brauchen keine Zugangsdaten.
- Für den Echtbetrieb in Österreich und Deutschland braucht es einen echten Signaturanbieter. In dieser Version gibt es dort Testanbieter für Übungskassen.

### Übungskassa anlegen {#angaben-uebungskassa}

- Die Testanbieter legen immer eine Übungskassa an.
- In der Schweiz ist „Übungsbetrieb wählen“ eine eigene Auswahl.
- Bei jeder Übungskassa ist „Anlage als Übungskassa bestätigen“ nötig.

### Kurzname und Belegkopf {#angaben-belegkopf}

- „Kurzname“ ist der Name der Kassa, zum Beispiel „WIEN-1“. Er steht an der Kassa, auf Belegen und in Listen.
- „Belegkopf“ enthält den Firmennamen und die Anschrift, wie sie auf den Belegen stehen.

Die App vergibt dazu die Kassen-ID, eine Nummer aus sechs Ziffern, zum Beispiel „482913“. In Deutschland besteht sie aus dem Kurznamen und einer langen Kennung. Auch zwei PCs ohne Verbindung vergeben praktisch nie dieselbe Nummer. Die Kassen-ID steht am Ende der Belege und in der Kassenverwaltung. Sie ändert sich nie. Ältere Kassen behalten ihre bisherige Kassen-ID. Bei ihnen ist sie gleich dem Kurznamen.

![Assistent mit Standort „Salzburg“ und Land der Kassa „Österreich“](images/app/kassa-einrichten-standort.png)

![AT0-Testeinrichtung mit bestätigter Anlage als Übungskassa](images/app/kassa-einrichten-uebungsbetrieb.png)

![Kurzname und Belegkopf einer neuen Kassa](images/app/kassa-einrichten-belegkopf.png)

![Österreichischer Abschluss des Assistenten mit Abschnitten für FinanzOnline und Bestätigungen](images/app/kassa-einrichten-at.png)

![Deutscher Abschluss des Assistenten mit ELSTER-Hinweis für die Übungskassa](images/app/kassa-einrichten-de.png)

![Schweizer Abschluss des Assistenten für eine Kassa im Echtbetrieb](images/app/kassa-einrichten-ch.png)

## Übungskassa {#uebungskassa}

Eine Übungskassa bleibt dauerhaft im Übungsbetrieb. Für den Wechsel zum Echtbetrieb die Übungskassa außer Betrieb nehmen. Danach eine eigene Kassa anlegen. Die neue Kassa beginnt mit einer eigenen Belegkette (die Reihe aller Belege der Kassa).

Übungsbelege tragen den Hinweis „ÜBUNGSKASSA – kein gültiger Beleg“. Übungsumsätze bleiben in Berichten, Abschlüssen und Exporten enthalten. Dort sind sie gekennzeichnet. Bei vorgeschriebenen Exportformaten kann der Hinweis in einer Begleitinformation stehen.

![Tagesabschluss einer Übungskassa mit dauerhaftem Übungsband und ausgewiesenen Umsätzen](images/app/kassa-uebungsabschluss.png)

## Signatureinrichtung und Zugangsdaten {#signatureinrichtung}

**Verbindung prüfen** prüft die gewählte Signatureinrichtung. Das Ergebnis steht in der Kassenverwaltung. Bei einem eingebauten Testanbieter prüft **Verbindung prüfen** den Testbetrieb.

Für Anbieter mit Zugangsfeldern zeigt der Abschnitt die gespeicherten Zugangsdaten nur verdeckt. Bei einer Neuanlage brauchen solche Anbieter die Pflichtangaben schon für den Startbeleg.

Für neue Zugangsdaten alle Felder ausfüllen und **Zugangsdaten speichern** wählen. **Zugangsdaten löschen** entfernt die eingetragenen Angaben.

Die App ruft den Stand nur mit Verbindung zum Haupt-PC (der PC im Spa mit den Daten) oder Server ab. Zugangsdaten sind nur online verfügbar.

## Für FinanzOnline {#finanzonline}

Diesen Abschnitt gibt es nur bei österreichischen Kassen. **Registrierungsdaten laden** ruft die Werte online ab. **Kopieren** kopiert den Wert des jeweiligen Felds in die Zwischenablage.

- „Kassen-ID“ ist die eindeutige Kennung der Kassa. Bei neuen Kassen steht sie am Ende der Belege.
- „Umsatzzählerschlüssel“ ist der AES-Schlüssel (ein Schlüssel zur Verschlüsselung). „Prüfwert“ ist der zugehörige Kontrollwert. Der Schlüssel ist nur online verfügbar.
- „Anbieterkennung“ nennt die Signatureinrichtung. „Zertifikatsseriennummer“ erscheint, wenn der Anbieter sie liefert.

> Achtung: Daten einer Übungskassa nicht in FinanzOnline registrieren.

![FinanzOnline-Abschnitt mit öffentlichen Musterwerten für Umsatzzählerschlüssel und Prüfwert](images/app/verwaltung-finanzonline-musterwerte.png)

Das BMF (Bundesministerium für Finanzen) erklärt die Anmeldung im Handbuch [„Registrierkassen in FinanzOnline“](https://finanzonline.bmf.gv.at/eLearning/BMF_Handbuch_Registrierkassen.pdf). Den Prüfwert erklärt das BMF in den [Detailfragen zur RKSV](https://www.bmf.gv.at/dam/jcr%3A66a8edac-3dbf-4e67-b768-634ce2e5bb1e/20160905-Detailfragen-RKSV-V1.2.pdf). Die RKSV ist die Vorschrift für Registrierkassen in Österreich.

## Bestätigungen {#bestaetigungen}

Bei österreichischen Kassen können berechtigte Personen hier Folgendes festhalten:

- die „Registrierung in FinanzOnline“
- die Prüfung des Startbelegs
- die Prüfung des jeweiligen Jahresbelegs

Der Jahresbeleg ist der letzte Beleg eines Jahres zur Prüfung.

Diesen Abschnitt bei einer Übungskassa nur zur Orientierung verwenden.

**Bestätigen** speichert Datum und Person. **Zurücknehmen** nimmt die Bestätigung zurück. Die Registrierung und die Prüfungen erledigt eine Person außerhalb der App. Der gespeicherte Stand hält die Bestätigung dieser Person fest.

### Meldung in Deutschland {#elster}

Bei einer deutschen Kassa für den Echtbetrieb hält „Meldung über ELSTER“ die Bestätigung der zuständigen Person fest. Die Meldung selbst geschieht außerhalb der App. Eine Übungskassa dort nicht melden.

## Österreichischer Jahresbeleg {#jahresbeleg}

Die App kann den Jahresbeleg auf drei Wegen erstellen.

- Von Hand: Ab 15. Dezember legt **Jahresbeleg erstellen** den Beleg für das laufende Abschlussjahr an. Das geht, sobald die Kassa dafür bereit ist.
- Automatisch: Am 31. Dezember prüft der laufende Haupt-PC oder Server, ob der Abschluss fehlt. Die Prüfung beginnt um 23:30 Uhr Ortszeit. Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) muss die App dafür laufen.
- Fehlt der Abschluss danach noch, löst der erste folgende Beleg die Erstellung aus.

Ein weiterer Umsatz im Dezember macht einen vorgezogenen Jahresbeleg als Abschluss unvollständig. Die App zeigt Abschluss und Prüfung dann wieder als offen. Die Bestätigung gilt für das Abschlussjahr und für genau diesen gültigen, signierten Beleg. Das Ausstellungsdatum kann im Folgejahr liegen.

Die Hinweise beginnen am 15. Dezember. Bis 15. Februar des Folgejahres weisen sie danach auf die Prüfung hin. **Beleg anzeigen** öffnet den Beleg zur Prüfung.

> Achtung: Warnt die App vor einem fehlenden gültigen Abschluss, zuerst den Sachverhalt (was genau passiert ist) klären. Dasselbe gilt bei einer Warnung vor einem unklaren oder falschen Zählerstand aus einem früheren Jahr. Einen solchen Beleg nicht als gültigen Vorjahresabschluss bestätigen.

Die amtlichen Hinweise zum Jahresbeleg und zum letzten Umsatztag stehen im [Erlass des BMF](https://findok.bmf.gv.at/findok/volltext?segmentId=b30705c6-b74c-4a24-a33b-db227df155a6).

## Verwandte Einstellungen {#einstellungen}

Die Regeln für Rabatte gelten für alle Kassen des Spas. Die Regeln stehen unter [Kassa](hilfe:kassa#rabatte). Das Kassieren und den Tagesabschluss beschreibt die [Seite „Kassa“](hilfe:seite-kassa).
