---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
---
# Standorte & Räume

Die Einstellungen der Standorte und Räume stehen in der Windows-App unter „Verwaltung“ › „Betrieb“ › „Standorte & Räume“. Links steht die Liste der Standorte. Rechts steht alles zum gewählten Standort: Stammdaten, Online-Buchung, Räume, Tagesstart-Kontrolle und Geräte.

Wer darf was:

- Inhaber, Manager und Standortleitung dürfen den Bereich sehen und ändern. Eine Standortleitung sieht nur die Standorte, für die sie freigeschaltet ist.
- Nur Inhaber und Manager dürfen einen neuen Standort anlegen („Standort anlegen“).
- Rezeption und Therapeut:innen sehen diesen Bereich nicht.

Änderungen gelten ab dem Speichern für neue Buchungen. Bereits gebuchte Termine bleiben unverändert.

In der Windows-App:

- **Standort anlegen** steht fest über der Liste der Standorte, nicht darin.
- **Speichern** unter den Öffnungszeiten speichert das Formular des Standorts (Name bis Öffnungszeiten). Das gilt auch für einen neuen Standort. **Strg+S** speichert wie der Knopf. **Verwerfen** holt den gespeicherten Stand zurück.
- Bei ungespeicherten Änderungen kommt die Frage „Änderungen speichern?“ mit „Speichern“, „Verwerfen“ und „Abbrechen“. Die Frage kommt beim Verlassen des Standorts. Zum Beispiel geschieht das beim Wählen eines anderen Standorts oder beim Wechsel zum Kalender. „Abbrechen“ bleibt beim Standort.
- Online-Buchung, Räume, Tagesstart-Kontrolle und Geräte speichern für sich. Dafür dient der Knopf im Abschnitt oder in der Zeile. Diese Abschnitte zählen nicht zu den Änderungen, nach denen die Rückfrage fragt. Eine Raumzeile mit eigenen Änderungen zeigt „Nicht gespeichert“ und den Knopf „Speichern“.
- Uhrzeiten sind in Kurzform möglich: „9“ ergibt 09:00, „1430“ ergibt 14:30.
- Aus dem Kalender führt „Raum bearbeiten“ direkt in die Zeile des Raums. Der Assistent führt mit „Jetzt ergänzen“ in das fehlende Feld.

## Standort {#standort}

Hier stehen die Grunddaten des Standorts. „Speichern“ unter den Öffnungszeiten speichert auch Anschrift, eigene Gesellschaft und Öffnungszeiten.

### Name {#name}

Das ist der Name des Standorts, zum Beispiel „Wien Innere Stadt“. Das Feld ist ein Pflichtfeld. Der Name erscheint in der Standortliste und im Kalender. Der Name erscheint auch im Kundenbereich der Online-Buchung und in den Mails an Gäste.

### Zeitzone {#zeitzone}

Zur Auswahl stehen `Europe/Vienna`, `Europe/Berlin` und `Europe/Zurich`. Standard ist `Europe/Vienna`.

Alle Uhrzeiten des Standorts gelten in dieser Zeitzone. Das gilt für Öffnungszeiten, Arbeitszeiten des Teams, Termine und Preise nach Uhrzeit. Auch Sommer- und Winterzeit richten sich danach.

### Währung {#waehrung}

Wählbar sind `EUR` (Standard) oder `CHF`. In dieser Währung zeigt der Kundenbereich die Preise. In ihr laufen auch Online-Zahlungen, Gutscheinverkauf im Kundenbereich und die Ausfallgebühr über den Zahlungsanbieter.

### Bundesland / Kanton {#bundesland-kanton}

Das Feld bestimmt, welche gesetzlichen Feiertage am Standort gelten. Zur Auswahl stehen die Bundesländer Österreichs und Deutschlands und die Kantone der Schweiz. Die Auswahl enthält nur Bundesländer und Kantone, die die Software kennt.

- Bleibt das Feld leer („nur landesweite Feiertage“), gelten nur die Feiertage, die im ganzen Land gelten.
- Die Feiertage zählen in der Übergabe an die Lohnverrechnung. Die Übergabe weist Stunden an einem Feiertag am Standort als Feiertagsstunden aus.
- Der Kalender schließt an Feiertagen nicht von selbst. Wer den Standort schließen will, legt dafür eine [Schließzeit](hilfe:schliesszeiten) an. Die Schließzeit steht unter **Verwaltung** › **Betrieb** › **Schließzeiten**.
- Zusätzlich zu den Feiertagsregeln gelten die Tage aktiver [Kalender-Abos](hilfe:kalender-abos) für gesetzliche Feiertage. Ein Beispiel ist ein halber Tag. Die Tage ergänzen die Regeln im Kalender, in der Feiertagsliste und beim Assistenten. In der Lohnverrechnung ergänzen die Tage die Regeln nicht.
- Feiertage ändern keine Öffnungszeit und keine Buchung. Wer an einem Feiertag geschlossen hat, trägt eine [Schließzeit](hilfe:schliesszeiten) ein.
- Der [KI-Assistent](hilfe:ki-assistent-fragen) beantwortet die Fragen „Wann ist der nächste Feiertag?“ und „Ist der 1. November ein Feiertag?“ aus dieser Auswahl. Ohne Eintrag nennt der Assistent nur die landesweiten Feiertage und weist darauf hin. Schweizer Kantone außerhalb der Auswahl kennt die Software noch nicht.

## Logo {#logo}

Jeder Standort kann ein eigenes Logo haben. Ohne eigenes Logo gilt das [Logo des Betriebs](hilfe:firmendaten#logo). Die Vorschau zeigt das Logo, das für den Standort gilt. Der Hinweis darunter nennt den Grund: „Es gilt das Logo des Betriebs.“ oder „Eigenes Logo dieses Standorts.“

- **Logo wählen …** hinterlegt ein eigenes Logo für diesen Standort (PNG oder JPG, höchstens 2 MB). Ein vorhandenes eigenes Logo ersetzt der Knopf.
- **Entfernen** steht nur bei einem eigenen Logo. Nach der Rückfrage gilt am Standort wieder das Logo des Betriebs.
- Mails zu einem Termin an diesem Standort zeigen dieses Logo. Der Gutschein, der hier verkauft wurde, zeigt es auch. Ebenso alle A4-Dokumente dieses Standorts als PDF, etwa Belege, Rechnungen, Tagesabschluss, Dienstplan und Management-Bericht. Auch der Bon dieses Standorts zeigt es.
- Das Logo wirkt sofort. „Speichern“ am Ende des Formulars ist dafür nicht nötig.
- Hinterlegen und entfernen dürfen es nur Personen, die auch die Firmendaten ändern dürfen. Wer den Standort nur anpasst, sieht die Vorschau ohne Knöpfe.

Schritt für Schritt: [Logo hinterlegen](hilfe:stammdaten-logo-hinterlegen).

## Anschrift und Kontakt {#anschrift}

Diese Angaben erscheinen im Kundenbereich der Online-Buchung und in den Mails an Gäste. Alle Felder sind freiwillig. Leere Felder erscheinen nicht.

- **Straße und Nummer**: höchstens 200 Zeichen.
- **PLZ**: höchstens 10 Zeichen.
- **Ort**: höchstens 100 Zeichen.
- **Telefon**: höchstens 40 Zeichen. Bittet der Kundenbereich um einen Anruf, zeigt er diese Nummer als Link.
- **E-Mail für Gäste**: muss eine gültige E-Mail-Adresse sein. An diese Adresse wenden sich Gäste mit Fragen.

Das Impressum der Online-Buchung verwendet die Angaben eines Standorts. Das gilt, wenn den Firmendaten des Spas Anschrift, Telefon oder E-Mail fehlen.

Der [KI-Assistent](hilfe:ki-assistent-fragen) antwortet auf „Unsere Kontaktdaten“, „Wie lautet unsere Telefonnummer?“ oder „Wie ist unsere Adresse?“ aus diesen Feldern und bietet **Kopieren** an. Fehlt ein Feld, sagt der Assistent „Dazu ist nichts hinterlegt“ und verweist auf diese Stelle.

### Wegbeschreibung {#anreise}

Das Feld nimmt freien Text mit höchstens 500 Zeichen auf, zum Beispiel „U1 bis Stephansplatz, Garage Am Graben 2 Minuten zu Fuß“. Das Feld darf leer bleiben.

- Der [KI-Assistent](hilfe:ki-assistent-fragen) antwortet auf „Wie kommt der Gast zu uns, Parkplätze?“ mit diesem Text. Ohne Eintrag sagt der Assistent „Dazu ist nichts hinterlegt“ und verweist hierher.
- Gäste sehen den Text im Kundenbereich bei ihrem Termin. Der Text steht dort unter der Anschrift und dem Knopf **Route planen**.
- Gäste sehen den Text auch in der Bestätigungsmail der Online-Buchung. In der Mail steht der Text in der Zeile „Anreise“. Dazu kommt der Link zur Routenplanung, wenn eine Anschrift eingetragen ist.
- Ohne Text fehlt die Zeile „Anreise“ in der Mail. Der Knopf **Route planen** braucht die Anschrift.
- Fehlt der Text, nennt der Assistent das im Abschnitt „Unvollständig“. Dann führt **Jetzt ergänzen** direkt in dieses Feld. Mehr dazu: [Unvollständig: Angaben ergänzen](hilfe:ki-assistent-fragen#unvollstaendig).

## Eigene Gesellschaft {#eigene-gesellschaft}

Die Felder nur ausfüllen, wenn dieser Standort zu einer anderen Gesellschaft gehört als das Spa. Ein Beispiel ist eine eigene GmbH für einen zweiten Standort.

- **Firmenwortlaut**: höchstens 200 Zeichen, zum Beispiel „Day Spa Salzburg GmbH“.
- **UID-Nummer**: höchstens 20 Zeichen. Die UID-Nummer ist die Umsatzsteuer-Identifikationsnummer.
- **Firmenbuch- bzw. Handelsregisternummer**: höchstens 30 Zeichen.
- **Firmenbuchgericht**: höchstens 100 Zeichen.

Bleiben alle vier Felder leer, gelten die Firmendaten des Spas („Verwaltung“ › „Betrieb“ › „Firmendaten“). Ist auch nur ein Feld ausgefüllt, gelten für diesen Standort ausschließlich die Angaben von hier. Dann alle vier Felder vollständig ausfüllen.

Die Angaben stehen auf Kassenbeleg und Rechnung der Kassen dieses Standorts. Das gilt, wenn der Belegkopf sie nicht schon nennt.

## Öffnungszeiten {#oeffnungszeiten}

Jeder Wochentag hat ein Häkchen und die Zeiten „öffnet“ und „schließt“. Ohne Häkchen ist der Tag geschlossen. Ein neuer Standort ist anfangs Montag bis Samstag von 09:00 bis 20:00 Uhr geöffnet. Ein neu angehakter Tag beginnt mit 09:00 bis 18:00 Uhr. Die Öffnung muss vor der Schließung liegen.

Wirkung:

- Termine sind nur buchbar, wenn die Behandlung selbst ganz in der Öffnungszeit liegt. Die Rezeption bucht mit **Trotzdem buchen** auch außerhalb. Vor- und Nachbereitung dürfen davor oder danach liegen. Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.
- Die Online-Buchung bietet Startzeiten ab der Öffnung im eingestellten Raster an. Dabei endet die Behandlung bis zur Schließung.
- Die Vollkosten je Behandlung rechnen mit den Öffnungsminuten des Monats als Kapazität der Räume. Die Vollkosten sind alle Kosten einer Behandlung.
- Wer wann arbeitet, steht nicht hier, sondern unter „Team“ und im Dienstplan.

## Online-Buchung {#online-buchung}

Hier stehen die Regeln für die Online-Buchung im Kundenbereich, je Standort. Solange niemand etwas geändert hat, gelten die Vorgaben für alle Standorte (Hinweis „Es gelten die Vorgaben für alle Standorte“). „Regeln speichern“ speichert die Regeln. Danach gelten die Regeln nur für diesen Standort.

Inhaber, Manager und Standortleitung dürfen die Regeln ändern. Alle anderen sehen die Regeln nur.

Das ist fest eingebaut, unabhängig von diesen Regeln:

- Ein Gast kann höchstens 3 offene Termine online gebucht haben. Weitere Termine bucht die Rezeption. Eine Paar- oder Spa-Tag-Buchung zählt einmal.
- Wer in den letzten zwölf Monaten zweimal nicht erschienen ist, braucht online Karte oder Anzahlung. Verlangt der Standort beides nicht, bittet der Kundenbereich den Gast anzurufen. Den Grund nennt der Kundenbereich nicht.

### Termine an diesem Standort online buchbar {#online-buchbar}

Die Einstellung schaltet die Online-Buchung für den Standort ein oder aus. Standard ist eingeschaltet. Bei ausgeschalteter Einstellung bietet der Kundenbereich an diesem Standort keine Behandlungen und keine Termine an. Bestehende Online-Termine bleiben bestehen.

- Ist die Online-Buchung eingeschaltet, aber kein Mailversand eingerichtet, zeigt der Abschnitt eine Warnung. Gäste bekommen dann keine Bestätigung. Anmeldung per Code, Warteliste und Gutscheinkauf sind online nicht möglich. Mehr dazu: [Ohne Mailversand](hilfe:stammdaten-online-buchung-einstellen#ohne-mailversand).
- Ist die Online-Buchung eingeschaltet, aber keine Datenschutzerklärung eingetragen, warnt der Abschnitt. Mehr dazu: [Adresse der Datenschutzerklärung](hilfe:firmendaten#datenschutzerklaerung).

### Vorlauf (Minuten) {#vorlauf}

Der früheste online buchbare Beginn liegt so viele Minuten nach jetzt. Erlaubt sind 0 bis 10080 Minuten (7 Tage). Vorgegeben sind 120 Minuten. Mit 120 Minuten ist um 10:00 Uhr frühestens ein Termin ab 12:00 Uhr online buchbar.

### Buchbar im Voraus (Tage) {#buchbar-im-voraus}

Der Kundenbereich zeigt freie Termine für so viele Tage ab heute. Erlaubt sind 1 bis 365 Tage. Vorgegeben sind 90 Tage.

### Online-Storno bis (Stunden vorher) {#online-storno}

Gäste können ihren Termin bis so viele Stunden vor Beginn selbst online stornieren. Erlaubt sind 0 bis 336 Stunden (14 Tage). Vorgegeben sind 24 Stunden.

- Innerhalb derselben Frist können Gäste ihren Termin auch selbst verschieben. Das geht höchstens zweimal und nur auf eine Zeit, die online frei ist. Danach geht es nur noch über die Rezeption.
- Gruppen- und Paarbuchungen können Gäste online nicht verschieben. Eine Zusage („Ich komme“) gilt nach dem Verschieben nicht mehr.
- Eine Absage nach dieser Frist gilt als späte Absage. Dann kann der Standort dem Gast eine Ausfallgebühr belasten.
- Für einen Termin gilt die Frist, die beim Buchen eingestellt war. Spätere Änderungen betreffen nur neue Buchungen.
- Die KI-Terminannahme nennt Gästen diese Frist.
- Beginnt ein neuer Termin schon innerhalb der Frist, sagt die Buchungsseite das vorher. Seite, Bestätigungsmail und Terminbestätigung nennen dann kein Datum in der Vergangenheit.

### Ausfallgebühr (% des Preises, 0 = keine) {#ausfallgebuehr}

Das sind Prozent des Terminpreises. Der Standort kann sie verlangen, wenn ein Gast nicht erschienen ist oder spät absagt. Erlaubt sind 0 bis 100 Prozent. Vorgegeben ist 0, also keine Gebühr.

- Ist ein Wert über 0 eingestellt, stimmt der Gast beim Online-Buchen der Gebühr zu. Danach trägt der Gast eine Karte beim Zahlungsanbieter ein.
- AISPA Studio belastet die Gebühr nie automatisch, sondern nur auf Knopfdruck im Termin. Der Knopf steht bereit, wenn der Termin auf „Nicht erschienen“ steht. Er steht auch bereit, wenn jemand den Termin nach der Stornofrist abgesagt hat.
- Auslösen dürfen Inhaber, Manager und Standortleitung. Die Gebühr verbucht die Kassa mit Beleg.
- AISPA Studio rundet die Gebühr auf den Cent. Eine Behandlung kann unter „Behandlungen“ eigene Prozent haben. Diese gelten dann statt dieses Werts.
- Die Gebühr wirkt nur, wenn unter „Verwaltung“ › „Kassa & Geld“ › „Zahlungen“ ein Zahlungsanbieter eingerichtet ist. Sonst verlangt AISPA Studio keine Karte.

### Anzahlung (% des Preises, 0 = keine, 100 = Vorauszahlung) {#anzahlung}

Das sind Prozent des Terminpreises, die der Gast beim Online-Buchen im Voraus bezahlt. Erlaubt sind 0 bis 100 Prozent. 100 heißt Vorauszahlung. Vorgegeben ist 0, also keine Anzahlung.

- Der Gast stimmt beim Buchen den Bedingungen zu und bezahlt danach beim Zahlungsanbieter. Die Kassa des Standorts stellt dafür einen Anzahlungsbeleg aus. Die Steuer des Anzahlungsbelegs ist dieselbe wie bei der Behandlung.
- Beim Kassieren der Behandlung zieht die Kassa die Anzahlung als eigene Zeile ab. Offen bleibt nur der Rest.
- Sagt der Gast online rechtzeitig ab, storniert AISPA Studio den Anzahlungsbeleg. Rechtzeitig heißt: Bis zum Termin bleibt mindestens die Stornofrist. Dabei erstattet AISPA Studio das Geld.
- Bei „Nicht erschienen“ oder zu später Absage bleibt die Anzahlung beim Spa. Zu spät heißt: Bis zum Termin bleibt weniger Zeit als die Stornofrist. Inhaber oder Manager zahlen sie erst mit „Anzahlung retournieren“ zurück. Die Standortleitung storniert keinen Anzahlungsbeleg.
- Wer erst innerhalb der Stornofrist bucht, liest vorher: Bei Absage bleibt die Anzahlung beim Spa. Sagt das Spa ab, bekommt der Gast sie zurück.
- Eine an der Kassa bezahlte Anzahlung zählt ebenso. AISPA Studio verlangt dann keine zweite, siehe [Verlauf eines Termins](hilfe:kalender-termin-verlauf#ausfallgebuehr).
- Verlangt ein Termin eine Anzahlung, braucht er keine Karte. Die Anzahlung ersetzt die Ausfallgebühr. Eine Behandlung kann unter „Behandlungen“ eigene Prozent haben.
- Die Anzahlung wirkt nur mit eingerichtetem Zahlungsanbieter und aktiver Kassa am Standort. Sonst gilt die Ausfallgebühr mit Karte, falls sie eingestellt ist.

### Automatischer Storno ohne Karte oder Anzahlung (Stunden) {#karte-freigeben}

Nach so vielen Stunden storniert AISPA Studio einen Termin automatisch. Das gilt, wenn der Gast nach dem Online-Buchen keine Karte einträgt. Es gilt auch, wenn der Gast die Anzahlung nicht bezahlt. Beim Storno rückt die Warteliste nach, und der Gast bekommt eine Mail. Erlaubt sind 0 bis 168 Stunden (eine Woche). 0 heißt: nie stornieren. Der Wert 0 ist die Vorgabe.

- Der Storno gilt nur für Termine mit Ausfallgebühr oder Anzahlung.
- Liegt der Zeitpunkt erst nach Terminbeginn, storniert AISPA Studio den Termin nicht.
- Vor dem Storno bekommt der Gast einmal eine Erinnerung per Mail. Die Mail nennt die Frist und enthält den Link zu seinem Termin.
- Die Erinnerung kommt, wenn drei Viertel der Frist um sind. Bei 24 Stunden ist das sechs Stunden vorher. Bei einer Frist unter zwei Stunden gibt es keine Erinnerung.
- Die Prüfung läuft regelmäßig im Hintergrund, standardmäßig alle 5 Minuten. Der Storno kann daher einige Minuten nach Fristablauf erfolgen.
- Ohne eingerichteten Mailversand storniert AISPA Studio nichts, weil der Gast keine Erinnerung bekommt. Der Termin bleibt gebucht und steht nach der Frist im Kalender unter [Meldungen](hilfe:kalender-meldungen#gruppen).

### Startzeiten im Raster {#startzeiten-raster}

Zur Auswahl steht der Abstand der Startzeiten, die der Kundenbereich anbietet. Wählbar sind 5, 10, 15, 20, 30 oder 60 Minuten. Vorgegeben sind 15 Minuten. Das Raster beginnt mit der Öffnungszeit. Zum Beispiel ergeben Öffnung 09:00 Uhr und 30 Minuten 09:00, 09:30, 10:00 und so weiter. Der Kundenbereich bietet die Zeiten an, soweit Team, Raum und Gerät frei sind.

### Ausfallgebühr und Anzahlung nur von neuen Gästen verlangen {#nur-neue-gaeste}

Ist das Häkchen gesetzt, verlangt der Standort nur von neuen Gästen Karte oder Anzahlung. Neue Gäste sind Gäste, die im Spa noch keine abgeschlossene Behandlung hatten. Stammgäste buchen ohne Karte, Gebühr und Anzahlung. Das gilt auch für Behandlungen mit eigenen Prozent. Standardmäßig ist das Häkchen aus.

- Wer in den letzten zwölf Monaten zweimal nicht erschienen ist, gilt hier wieder als neu. Der Gast muss dann Karte oder Anzahlung geben.
- Besuche eines [Gastes ohne Namen](hilfe:kalender-paar-und-spa-tag#ohne-namen) zählen nicht für die buchende Person. Erscheint der Gast nicht, zählt das bei der buchenden Person.

### Stornoregel {#stornoregel}

Hier steht die Regel in eigenen Worten, zum Beispiel „Absage bis 24 Stunden vorher ist kostenlos, danach 50 % des Preises.“ Das Feld nimmt höchstens 500 Zeichen auf und darf leer bleiben.

- Der Text ist für das Team und den [KI-Assistenten](hilfe:ki-assistent-fragen). Auf „Was ist unsere Stornoregel?“ nennt der Assistent den Text und dazu die festen Werte dieser Seite. Die Werte sind Frist der Online-Absage, Ausfallgebühr und Anzahlung.
- Der Text steuert nichts. Die Frist, die Gebühr und die Anzahlung gelten nur über die Felder oben. Der Text erscheint nicht im Kundenbereich.
- Ohne eigene Regeln des Standorts und ohne Text sagt der Assistent „Dazu ist nichts hinterlegt“. Eigene Regeln hat der Standort nicht, solange „Es gelten die Vorgaben“ dasteht.

### Hinweis für Gäste {#hinweis-fuer-gaeste}

Das ist ein freier Text, den Gäste im Kundenbereich vor dem Buchen sehen. Ein Beispiel ist „Bitte kommen Sie 10 Minuten vor Ihrem Termin.“ Das Feld nimmt höchstens 300 Zeichen auf. Bleibt das Feld leer, erscheint kein Hinweis.

### Vorgaben wiederherstellen {#vorgaben}

„Vorgaben wiederherstellen“ erscheint, sobald der Standort eigene Regeln hat. Das Wiederherstellen löscht die eigenen Regeln. Danach gelten wieder die Vorgaben für alle Standorte. Die Vorgaben legt der Betreiber des Servers fest. Ohne Änderung gelten diese Vorgaben:

- online buchbar
- 120 Minuten Vorlauf
- 90 Tage im Voraus
- Storno bis 24 Stunden vorher
- keine Ausfallgebühr
- keine Anzahlung
- keine Freigabefrist
- Raster 15 Minuten

## Räume {#raeume}

Hier stehen die Räume des Standorts, eine Zeile je Raum. Die Zeile für einen neuen Raum steht fest über der Liste. „Hinzufügen“ legt den Raum an. Änderungen an einer bestehenden Zeile speichert „Speichern“ in dieser Zeile. Welche Behandlung in welchem Raum stattfinden kann, ist bei der Behandlung eingestellt.

### Name {#raumname}

Das ist der Name des Raums, zum Beispiel „Raum Zeder“. Das Feld ist ein Pflichtfeld. Der Name erscheint im Kalender als Spalte oder Ressource.

### Raumpflege (min) {#raumpflege}

Der Raum bleibt nach jeder Behandlung (samt Nachbereitung) so viele Minuten zusätzlich gesperrt. Das ist zum Beispiel die Zeit zum Lüften und Neubeziehen. Erlaubt sind 0 bis 240 Minuten. Standard sind 10 Minuten. Die Person ist in dieser Zeit frei. Eine Änderung gilt für neue Buchungen. Die Vollkosten je Behandlung rechnen die Raumpflege mit dem Stundensatz für die Raumpflege ein.

### Plätze {#plaetze}

Hier steht, wie viele Gäste einer gemeinsamen Buchung gleichzeitig im Raum Platz haben. Zum Beispiel steht 2 für eine Paarsuite. Erlaubt sind 1 bis 8 Plätze. Standard ist 1 Platz. Gemeinsame Buchungen kommen bevorzugt in einen Raum mit genug Plätzen. Einzelne Termine nutzen Räume mit mehreren Plätzen zuletzt, damit diese Räume für Paare frei bleiben.

In einem Bereich dürfen so viele Gäste gleichzeitig sein, wie hier steht. Erlaubt sind 1 bis 200 Plätze.

### Bereich {#bereich}

Das Häkchen steht für einen Gemeinschaftsbereich wie Sauna, Ruheraum oder Pool. Gäste buchen dort einen Eintritt und teilen sich die Plätze. Für Behandlungen ist der Bereich nicht wählbar.

- Aus einem Raum mit zugeordneten Behandlungen entsteht kein Bereich. Zuerst den Raum bei den Behandlungen abwählen.
- Aus einem Bereich mit Eintritten entsteht kein Behandlungsraum mehr. Dafür einen neuen Raum anlegen.

### Eintritt {#eintritt}

Das Feld gilt nur bei einem Bereich. Hier steht der Kassa-Artikel, mit dem die Kassa einen Eintritt je Person abrechnet. Preis, Steuersatz und Erlöskonto kommen vom Artikel. Mit „Nicht an der Kassa“ ist kein Artikel gewählt. Dann kommt kein Eintritt in diesen Bereich auf eine Rechnung, bis ein Artikel gewählt ist.

### Standort schließen oder löschen {#standort-schliessen}

Das gilt nur für Inhaber und Manager. Im Kopf der Karte steht das Menü **⋯** mit **Schließen ab Datum …** und **Löschen …**.

**Schließen ab Datum …** öffnet unter der Überschrift eine Zeile: Datum eintragen und **Schließen** wählen. Wirkung:

- Ab diesem Tag nimmt der Standort keine Buchung mehr an, auch nicht von der Rezeption. Im Kundenbereich gibt es dort keine freien Zeiten mehr.
- Vergangene Termine, Belege und Berichte bleiben.
- In der Liste steht darunter „geschlossen ab …“. Über dem Formular steht ein Hinweis.
- Liegen ab dem Tag noch offene Termine am Standort, lehnt die Software ab. Die Software nennt, wie viele Termine es sind. Diese Termine zuerst verschieben oder stornieren.
- Den letzten offenen Standort kann niemand schließen.
- Bei einem geschlossenen Standort heißt der Eintrag **Wieder öffnen**. Dieser Eintrag hebt die Schließung auf.

**Löschen …** geht nur, wenn nichts mit dem Standort verknüpft ist. Dann hat der Standort keine Räume, Geräte, Termine, Schließzeiten, Kassen, Arbeitszeiten und Lagerbewegungen. Sonst öffnet sich der Dialog „lässt sich nicht löschen“. Der Dialog enthält eine Liste von allem, womit der Standort verknüpft ist. Er enthält auch den Knopf **Schließen ab Datum …**. Den letzten Standort kann niemand jemals löschen.

### Entfernen {#raum-entfernen}

Am Ende der Zeile steht das Menü **⋯** mit **Nicht mehr verwenden** und **Löschen …**. **Nicht mehr verwenden** nimmt den Raum aus der Planung. Das geht nur, wenn keine künftigen Termine mehr darin liegen. Sonst erscheint, wie viele Termine es sind. Diese Termine zuerst verschieben oder stornieren. Vergangene Termine behalten ihren Raum.

Einen Raum kann niemand löschen, denn Termine, Kosten und Auswertungen verweisen auf ihn. **Löschen …** öffnet deshalb den Dialog „lässt sich nicht löschen“. Der Dialog zählt, was mit dem Raum verknüpft ist. Das sind künftige und vergangene Termine, Behandlungen, Lagerorte und Sperrzeiten. Der Dialog bietet **Nicht mehr verwenden** an.

### Wieder verwenden {#raum-wieder-verwenden}

Unter der Liste der Räume steht das Häkchen **Nicht mehr verwendete zeigen**. Mit dem Häkchen stehen auch die Räume, die jemand aus der Planung genommen hat. Diese Räume stehen grau unter den aktiven und tragen das Kennzeichen „Nicht mehr verwendet“. Das Menü **⋯** eines solchen Raums hat nur **Wieder verwenden**. Danach steht der Raum wieder in der Liste, im Kalender und bei den Behandlungen. Eine Meldung bestätigt das. Zugeordnete Behandlungen, Raumpflege und Tagesstart-Kontrolle bleiben unverändert. Das Häkchen sehen nur Inhaber, Manager und Standortleitung.

![Räume mit dem Häkchen „Nicht mehr verwendete zeigen“: ein grauer Raum mit Kennzeichen und Menü](images/app/verwaltung-standorte-raeume-nicht-mehr-verwendet.png)

## Tagesstart-Kontrolle {#tagesstart-kontrolle}

Die Tagesstart-Kontrolle ist eine Checkliste für einen Raum oder Bereich. Das Team hakt sie vor dem ersten Termin ab. Ein Beispiel für einen Punkt ist „Sauna aufheizen“.

- Dieser Abschnitt steht unter den Räumen eines Standorts. In der Windows-App steht er nach den Räumen und vor den Geräten.
- Inhaber, Manager und Standortleitung dürfen die Checkliste an ihren Standorten ändern.
- Bei **Raum** ist der Raum wählbar.
- Bei **Punkte** steht je Zeile ein Punkt, höchstens 30 mit je höchstens 200 Zeichen.
- **Checkliste speichern** speichert die ganze Liste. Eine leere Liste schaltet die Kontrolle für den Raum aus.
- Entfernte Punkte bleiben im [Hygieneprotokoll](hilfe:hygiene-protokoll-laden) stehen. Die Punkte stehen dort an den Tagen, an denen das Team sie abgehakt hat.
- Abhaken und Abnehmen laufen unter [Hygiene](hilfe:hygiene).

## Geräte {#geraete}

Hier stehen die Geräte des Standorts, die eine Behandlung braucht. Es sind Geräte, die nur einmal gleichzeitig im Einsatz sein können. Beispiele sind ein Dampfbad-Kabinett und ein Hydrojet. Für ein neues Gerät den Namen im Feld über der Liste eingeben und „Hinzufügen“ wählen.

- Bei der Behandlung ist eingestellt, welche Geräte sie braucht. Ein Gerät ist nur während der Behandlung selbst belegt, nicht während Vor- und Nachbereitung.
- Das Menü **⋯** am Gerät hat **Nicht mehr verwenden** und **Löschen …**. **Nicht mehr verwenden** nimmt das Gerät aus der Planung. Das geht nur, wenn kein künftiger Termin das Gerät mehr braucht.
- Ein Gerät kann niemand löschen. Der Dialog zeigt, was damit verknüpft ist, und bietet **Nicht mehr verwenden** an.
- Unter der Liste steht das Häkchen **Nicht mehr verwendete zeigen**. Mit dem Häkchen stehen die entfernten Geräte grau mit dem Kennzeichen „Nicht mehr verwendet“ unter den aktiven. Im Menü **⋯** gibt es dann nur **Wieder verwenden**.
- Nach **Wieder verwenden** steht das Gerät wieder in der Liste und bei den Behandlungen.

![Geräte mit dem Häkchen „Nicht mehr verwendete zeigen“: ein graues Gerät mit Kennzeichen und Menü](images/app/verwaltung-standorte-geraete-nicht-mehr-verwendet.png)
