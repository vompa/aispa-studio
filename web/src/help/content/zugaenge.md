---
art: einstellung
bereich: Zugänge
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
---
# Zugänge

Der Zugang legt fest, wer sich anmelden darf, mit welcher Rolle und für welche Standorte.

In der Windows-App ist der Zugang der Abschnitt **Zugang und Rolle** im Bereich **Profil**. Der Bereich gehört zur Personenkarte unter „Verwaltung“ › „Team“. Einen eigenen Eintrag „Zugänge“ gibt es dort nicht mehr. Den Abschnitt **Zugang und Rolle** sehen dürfen Inhaber, Manager und Standortleitung.

![Einladen in der Windows-App](images/app/verwaltung-team-einladen.png)

- Inhaber verwalten alle Zugänge. Nur Inhaber legen Inhaber- und Manager-Zugänge an, ändern und entfernen sie.
- Ein Manager verwaltet alle übrigen Zugänge. Inhaber- und Manager-Zugänge sieht er nicht. Die Rollen „Inhaber“ und „Manager“ kann er nicht vergeben.
- Eine Standortleitung sieht und verwaltet nur Zugänge für ihre eigenen Standorte. Die Zugänge von Inhabern und Managern gehören ebenfalls nicht dazu.
- Den eigenen Zugang kann niemand selbst ändern, damit sich niemand versehentlich aussperrt. Das macht eine andere Person mit Verwaltungsrecht.

Die Liste zeigt alle Personen mit Zugang und deren Rolle. Dazu kommen Zusätze wie „gesperrt“, „abgelaufen“ oder „endet bald“. Ein Klick öffnet den Zugang zum Bearbeiten. Zum Einladen gibt es in der Windows-App den Knopf **Person einladen**. Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) steht stattdessen **Zugang anlegen** in der Teamliste. Mit **Speichern** schließt die Karte ab.

## Rollen und was sie dürfen {#rollen}

Jeder Zugang hat genau eine Rolle. Was eine Rolle darf, ist fest vorgegeben. Nur das Recht „Berichte mit Beträgen“ gibt es auch einzeln, siehe unten. Unter dem Feld „Rolle“ steht jeweils eine Kurzbeschreibung.

### Inhaber {#rolle-inhaber}

Der Inhaber darf alles an allen Standorten. Er bleibt Eigentümer des Kontos. Nur Inhaber dürfen:

- Inhaber- und Manager-Zugänge anlegen, ändern und entfernen, also andere Personen zu Inhabern oder Managern machen
- Lizenz und Abrechnung kündigen

Neben dem Inhaber legen auch Manager Standorte an. Manager bearbeiten zusätzlich diese Bereiche:

- Firmendaten
- Kassa-Einstellungen
- Zahlungen
- Erinnerungen
- Postfach & Nummern
- die Kontenzuordnung für die Buchhaltung
- den Bereich „Lohn“

Für Inhaber-Zugänge gibt es keine Befristung.

### Manager {#rolle-manager}

Der Manager ist die Geschäftsleitung neben dem Inhaber. Er darf alles, was ein Inhaber darf, an allen Standorten. Dabei gelten die beiden Ausnahmen oben. Ein Manager kann also keinen Inhaber und keinen weiteren Manager ernennen, ändern oder entfernen. Er kann auch weder Lizenz noch Abrechnung kündigen. Inhaber- und Manager-Zugänge sieht er nicht. Manager-Zugänge dürfen befristet sein. Die PIN hat wie beim Inhaber genau 6 Ziffern.

### Standortleitung {#rolle-standortleitung}

Für die eigenen Standorte:

- Kalender, Team, Behandlungen und Kunden ansehen. Termine buchen, verschieben und stornieren. Sperrzeiten setzen, Kunden anlegen, Status von Terminen setzen.
- Öffnungszeiten, Räume und Geräte pflegen. Team, Behandlungen und Qualifikationen pflegen.
- Personen einladen und Standorte zuweisen.
- Rollen zuweisen, außer Inhaber und Manager. Zugänge sperren und Empfangsgeräte anmelden.
- Im Management-Cockpit und in den Pflichtberichten die Kennzahlen ohne Beträge sehen (Auslastung, Anzahlen, Quoten, Arbeitszeitaufzeichnung). Umsätze, Kosten, Margen und den Export für die Buchhaltung nur mit dem Recht „Berichte mit Beträgen“ sehen.
- Kassenaufsicht: jeden Beleg stornieren und Bargeld aus der Lade entnehmen. Die Ausnahme: Anzahlungsbelege stornieren nur Inhaber und Manager.
- Über der Rabattgrenze Rabatt geben oder mit der PIN freigeben.
- Hat das Spa je eine Vollmacht „Kassa-Storno“ erteilt, gilt eine Zusatzregel. Eine Vollmacht erlaubt einer Person eine bestimmte Aufgabe für eine bestimmte Zeit. Die Standortleitung braucht dann zum Stornieren eine heute gültige Vollmacht. Mehr dazu unter [Beleg stornieren](hilfe:kassa-beleg-stornieren#hinweise).
- Kassen des Standorts anlegen und außer Betrieb nehmen. Dazu Zugangsdaten verwalten, Registrierungsdaten abrufen und Bestätigungen pflegen. Mehr dazu unter [Kassa einrichten](hilfe:kassa-einrichten).
- Anamnese lesen: die Antworten und fotografierte Bögen ansehen, prüfen und übernehmen. Die Anamnese ist der Gesundheitsfragebogen des Gastes.

### Rezeption {#rolle-rezeption}

Für die eigenen Standorte:

- Kalender, Team, Behandlungen und Kunden ansehen. Vom Team sieht die Rezeption nur den Wochenplan.
- Termine buchen, verschieben und stornieren, Sperrzeiten setzen, Kunden anlegen.
- Gäste einchecken und den Status von Terminen setzen.

Die Rezeption darf außerdem:

- mit dem Posteingang der Terminannahme arbeiten
- kassieren und den Tagesabschluss machen
- die Anamnese lesen
- Fotos von Papierbögen laden und prüfen

Stammdaten (die festen Angaben des Betriebs) und Zugänge sieht die Rezeption nicht. Berichte mit Beträgen sieht sie nur mit dem einzeln vergebenen Recht „Berichte mit Beträgen“.

### Backoffice {#rolle-backoffice}

Für Buchhaltung und Lohnverrechnung, für alle Standorte. Das Backoffice darf lesen und exportieren, aber nichts buchen und nichts ändern:

- alle Berichte mit Beträgen. Dazu gehören Kosten und der Umsatz je Behandlung, Person und Standort. Auf der Seite „Kosten“ fehlen Materialkosten, Vollkosten, Marge und Deckungsbeitrag. Im Management fehlen Marge und Deckungsbeitrag.
- den Export für die Buchhaltung
- Gutschein- und Paketbestände sowie DEP, DSFinV-K und TSE-Export. Das Datenerfassungsprotokoll (DEP) ist die vorgeschriebene Liste aller Belege der Kassa. Die TSE ist das Pflichtgerät für Kassen in Deutschland. Die DSFinV-K ist das Dateiformat für eine Kassenprüfung in Deutschland.
- Belege und Tagesabschlüsse der Kassen
- Dienstplan und Zeiten (Arbeitszeiten, Abwesenheiten, Urlaub)
- die Stammdaten des Teams ohne Gesundheits- und Zugangsdaten
- den Export für die Lohnverrechnung

Nicht möglich sind:

- Kassieren
- Tagesabschluss
- Buchen
- Kalender und Kundendaten, außer dem Namen auf dem Beleg
- Einstellungen
- das Ändern von Dienstplan oder Zeiten

### Therapeut:in {#rolle-therapeutin}

Die Rolle Therapeut:in darf:

- den Kalender der eigenen Standorte sehen, dazu die Seiten „Kunden“ und „Verlauf“
- den Status der eigenen Termine setzen (zum Beispiel erledigt, nicht erschienen)
- die Anamnese lesen und fotografierte Bögen prüfen
- die Wünsche des Gastes in der Kundenkarte ändern

Die Rolle Therapeut:in bucht nicht und kassiert nicht. Ein Zugang mit dieser Rolle braucht immer eine „Person im Team“. So erkennt das Programm die eigenen Termine.

Der Assistent beantwortet dieser Rolle Auswertungen ohne Beträge. Das sind Top-Behandlungen, Auslastung, Termine je Person, Nicht-erschienen und Top-Gäste nach Besuchen. Je Zugang ist das abschaltbar, siehe [Auswertungen ohne Beträge](hilfe:zugaenge#auswertungen-ohne-betraege).

## Berichte mit Beträgen {#berichte-mit-betraegen}

Auswertungen mit Geldbeträgen über den Betrieb sieht nicht jede Person, die Berichte öffnen darf. „Berichte mit Beträgen“ ist ein eigenes Recht:

- **Immer** haben es Inhaber, Manager und Backoffice.
- **Nur wenn es einzeln vergeben ist** haben es Standortleitung und Rezeption.
- Das Recht vergeben und entziehen nur Inhaber und Manager, mit dem Schalter „Berichte mit Beträgen“. Der Schalter steht beim Einladen, Anlegen oder Bearbeiten eines Zugangs. Das Recht gilt sofort.
- Alle anderen Rollen haben es nie.

Was dazugehört:

- Umsätze und Umsatz je Behandlung, Person, Konto und Zahlart
- Durchschnittsbon
- Kosten auf der Seite „Kosten“ (Einschränkung siehe unten)
- Gutscheinsummen
- Zahlen der Tagesabschlüsse
- Top-Kunden nach Ausgaben auf der Kundenkarte
- die Buchhaltung samt Export
- DEP, DSFinV-K und TSE-Export

Ohne das Recht bleiben die Berichte ohne Beträge: Auslastung in Prozent, Anzahl der Behandlungen, No-Show- und Storno-Quote, Gäste und Stammgäste, Arbeitszeitaufzeichnung. In „Berichte“ fehlen dann die Beträge. Dort steht „Beträge nur mit Berechtigung“. AISPA Studio prüft das bei jeder Abfrage. Die Oberfläche blendet die Beträge nur aus.

Kosten ändern darf zusätzlich nur, wer Behandlungen und Team pflegen darf. Das sind Inhaber, Manager und Standortleitung. Die Rezeption mit diesem Recht kann die Kosten nur lesen.

Für Beträge, aus denen sich der Einkaufspreis ergibt, reicht das Recht allein nicht. Das gilt auf „Kosten“ für Materialkosten, Vollkosten, Marge und Deckungsbeitrag. Es gilt im Management für [Marge und Deckungsbeitrag](hilfe:berichte-kennzahlen-ansehen#marge-recht). Es gilt auch für den Wert des Mehrverbrauchs im [Lager](hilfe:lager#verbrauch). Zusätzlich nötig ist das Recht, den Standort zu verwalten. Das Backoffice und die Rezeption haben es nie. Texte der KI zum Management gibt es deshalb je Recht getrennt.

Für Stundensätze je Person reicht das Recht allein nicht. Das gilt für die Liste „Personal“ auf „Kosten“. Es gilt auch für die [Lohnkosten](hilfe:berichte-kennzahlen-ansehen#lohnkosten) im Bericht. Zusätzlich nötig ist das Recht, den Standort zu verwalten oder Personalunterlagen zu lesen. Die Rezeption sieht beides nie.

## Auswertungen ohne Beträge {#auswertungen-ohne-betraege}

Die Rolle Therapeut:in sieht den Kalender. Deshalb bekommt sie im Assistenten auch die **Auswertungen ohne Beträge**: Top-Behandlungen nach Anzahl, Auslastung in Prozent, Termine je Person, Nicht-erschienen und Top-Gäste nach Besuchen. Beträge sieht sie nie. Wer das für einen einzelnen Zugang nicht möchte, schaltet **Auswertungen ohne Beträge im Assistenten** aus:

- Der Schalter steht **nur bei der Rolle Therapeut:in**, beim Einladen, Anlegen und Bearbeiten eines Zugangs. Der Schalter ist standardmäßig **an**.
- Bei allen anderen Rollen ändert sich durch den Schalter nichts. Rezeption, Standortleitung, Manager, Inhaber und Backoffice haben ihre Rechte wie bisher.
- Setzen dürfen den Schalter **Inhaber, Manager und Standortleitung**. Die Standortleitung setzt ihn nur für Zugänge an ihren Standorten.
- Anders als bei den Berichten mit Beträgen gibt der Schalter nichts frei. Deshalb muss nicht der Inhaber den Schalter setzen.
- Ist der Schalter aus, antwortet der Assistent auf solche Fragen mit „Dafür fehlt die Berechtigung.“ AISPA Studio prüft das bei jeder Frage. Die Änderung gilt sofort.

## Person einladen {#person-einladen}

Im normalen Betrieb meldet sich jede Person mit einem Passkey an (Fingerabdruck, Gesichtserkennung oder Geräte-PIN), nicht mit Passwort. Neue Personen kommen über einen Einladungslink dazu.

1. Name, E-Mail, Rolle, Person im Team, Befristung und Standorte ausfüllen.
2. Auf **Einladung senden** klicken.
3. Den angezeigten Link bei Bedarf der Person selbst schicken, zum Beispiel per Messenger. Die Mail mit dem Link geht beim Senden schon hinaus.
  „Einladungslink kopieren“ legt den Link in die Zwischenablage und meldet „Link kopiert.“
  Ohne Zwischenablage markiert die Seite den Link im Feld. Dann den Link mit Strg+C kopieren.
4. Die Person öffnet den Link, bestätigt und legt dabei ihren Passkey an. Ab dann gilt der Zugang.

In der Windows-App gilt:

- **Einladung senden** schickt die Einladung als Mail an die Adresse der Person. Die Mail enthält den Link. Danach erscheint „Einladung an … geschickt.“
- Ohne Mailversand geht keine Mail hinaus. Die Meldung sagt das und bittet, den Link selbst weiterzugeben.
- **Einladungslink kopieren** kopiert den Link für die Weitergabe auf anderem Weg. Dann erscheint „Link kopiert.“
- Fehlen Name oder E-Mail, steht dort „Name und E-Mail fehlen.“
- Die Mail trägt den Betreff „Einladung zu“ und den Namen des Spas.
- Nach dem Senden leeren sich die Felder, damit dieselbe Einladung nicht doppelt hinausgeht.
- Die Person nimmt die Einladung auf der Seite „Anmelden“ im Browser an: [Seite „Anmelden“ im Browser](hilfe:anmelden-web).

Der Link ist 7 Tage gültig und nur einmal verwendbar. AISPA Studio zeigt ihn nur dieses eine Mal an. Eine neue Einladung an dieselbe Adresse ersetzt eine noch offene.

### Name {#einladen-name}

Unter diesem Namen erscheint die Person im Programm. Beispiele sind die Liste der Zugänge und der Wechsel am Empfangsgerät. Pflichtfeld.

### E-Mail {#einladen-email}

Die Mailadresse der Person. Pflichtfeld. Es ist gleich, ob die Adresse groß oder klein geschrieben ist. Gibt es für diese Adresse schon ein Konto, ist keine Einladung möglich. Dann hilft ein [neuer Anmeldelink](hilfe:zugaenge#neuer-anmeldelink).

## Zugang anlegen (Einzelplatz) {#zugang-anlegen}

Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) gibt es keine Einladungen. Stattdessen bekommt jeder Zugang direkt einen Benutzernamen und ein Startpasswort. Die Person meldet sich damit an und muss dabei ein eigenes Passwort wählen. Nach fünf falschen Passwörtern ist die Anmeldung fünf Minuten gesperrt.

### Name {#anlegen-name}

Unter diesem Namen erscheint die Person im Programm. Pflichtfeld.

### Benutzername {#anlegen-benutzername}

Der Name für die Anmeldung, zum Beispiel „anna“. Pflichtfeld. Der Benutzername muss eindeutig sein.

Erlaubt sind Buchstaben, auch Umlaute und ß. Erlaubt sind außerdem Ziffern und die Zeichen - . _ @ +. Leerzeichen sind nicht erlaubt.

### Startpasswort (mindestens 8 Zeichen) {#startpasswort}

Ein vorläufiges Passwort mit mindestens 8 Zeichen. Sonst gibt es keine Vorgaben. Das Startpasswort ist im Feld lesbar, zum Weitergeben an die Person. Bei der ersten Anmeldung muss die Person es durch ein eigenes ersetzen. Hier nie ein Passwort verwenden, das woanders gilt.

## Rolle, Person im Team und Befristung {#zugang-felder}

Diese Felder gibt es beim Einladen, beim Anlegen und beim Bearbeiten eines Zugangs.

### Rolle {#rolle}

Die Rolle bestimmt, was die Person darf. Mehr dazu steht unter „Rollen und was sie dürfen“. Standard beim Einladen ist „Rezeption“. „Inhaber“ und „Manager“ kann nur der Inhaber auswählen.

Bei Standortleitung und Rezeption erscheint der Schalter „Berichte mit Beträgen“. Mehr dazu: [Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen). Eine Änderung gilt sofort.

Niemand vergibt Rechte ohne eigenes Recht darauf. Die Windows-App bietet deshalb nur Rollen an, die die angemeldete Person vergeben darf. Ein Beispiel: Eine Standortleitung lädt kein Backoffice ein, wenn sie dessen Rechte nicht hat. Dasselbe gilt für neue Zugänge und für den Anmeldelink.

Ein Zugang mit höheren Rechten bleibt sichtbar. Sperren und Einschränken gehen, Erweitern geht nicht.

### Person im Team {#person-im-team}

Das Feld verknüpft den Zugang mit einer Person aus „Verwaltung“ › „Team“. Zur Auswahl stehen Personen, die noch keinen eigenen Zugang haben. Eine Person, die im Team nicht mehr aktiv ist, steht nicht zur Auswahl.

- Für Therapeut:innen Pflicht: Nur so erkennt das Programm ihre eigenen Termine.
- Für andere Rollen freiwillig („Keine (z. B. nur Rezeption)“). Die Verknüpfung ist sinnvoll, wenn die Person auch behandelt.

### Befristet bis einschließlich {#befristung}

Der letzte Tag, an dem der Zugang gilt, zum Beispiel für Aushilfen oder Praktika. Leer heißt unbefristet, das ist der Standard. Das Feld fehlt bei der Rolle „Inhaber“, weil Inhaber-Zugänge nie befristet sind. Manager-Zugänge dürfen befristet sein.

- Der Tag muss in der Zukunft liegen und höchstens zwei Jahre entfernt sein.
- Ab Mitternacht nach dem letzten Tag wirkt der Zugang wie gesperrt. Mitternacht gilt in der Zeitzone des Standorts. In der Liste steht dann „abgelaufen“.
- Sieben Tage vor dem Ende steht in der Liste „endet bald“. Dann bekommen die Person und alle, die ihren Zugang verwalten dürfen, einmal eine Mail. Das gilt nur, wenn eine Mailadresse eingetragen ist.
- Beim Bearbeiten verlängert „Um 30 Tage verlängern“ das Ende um 30 Tage. Bei einem schon abgelaufenen Zugang zählen die 30 Tage ab heute. Danach auf „Speichern“ klicken.

## Standorte {#standorte}

Hier steht, für welche Standorte der Zugang gilt. Mindestens ein Standort ist Pflicht. Die Person sieht und bearbeitet nur Termine, Kassen und Daten dieser Standorte. Gibt es nur einen Standort, ist er beim Einladen schon angehakt.

- **Alle Standorte, auch künftige**: gilt für alle bestehenden und alle später angelegten Standorte. Diese Möglichkeit erscheint nur, wenn die angemeldete Person selbst Zugang zu allen Standorten hat.
- Sonst die einzelnen Standorte anhaken. Manager und Standortleitung können nur ihre eigenen Standorte vergeben.
- Das Backoffice gilt immer für alle Standorte. Die Auswahl entfällt dort, weil Buchhaltung und Lohn für das ganze Unternehmen gelten.

## Zugang bearbeiten {#zugang-bearbeiten}

Ein Klick auf eine Person in der Liste öffnet ihren Zugang. Unter dem Namen stehen die Mailadresse und die Zahl der Passkeys. Im Einzelplatz-Betrieb steht dort der Benutzername. Hat die Person das Startpasswort noch nicht geändert, steht dort auch „Startpasswort noch nicht geändert“.

Rolle, Person im Team, Befristung und Standorte ändern wie beim Einladen. „Speichern“ übernimmt die Änderungen. Die Änderungen gelten sofort.

### Zugang aktiv {#zugang-aktiv}

Wer gesperrt, herabgestuft oder aus dem Team genommen wird, verliert auch seine offenen Einladungen. Das gilt ebenso für seine Anmeldelinks. Die Meldung nennt die Anzahl.

Das Ausschalten sperrt den Zugang sofort. Das gilt auch auf Geräten, auf denen die Person gerade angemeldet ist. Nach dem Freischalten muss sie sich neu anmelden. Die Person bleibt mit dem Kennzeichen „Gesperrt“ in der Liste. Ein Freischalten ist jederzeit wieder möglich. In der Windows-App ist es der Schalter **Zugang aktiv**. Dasselbe tut **Zugang sperren** im Menü **⋯** im Kopf der Karte. Danach auf „Speichern“ klicken.

### Neues Startpasswort {#neues-startpasswort}

Nur im Einzelplatz-Betrieb, zum Beispiel wenn jemand sein Passwort vergessen hat. Ein neues Startpasswort mit mindestens 8 Zeichen eingeben und auf „Passwort zurücksetzen“ klicken. In der Windows-App heißt der Knopf **Passwort zurücksetzen**. Er fehlt bei Personen mit Rechten, die die angemeldete Person nicht hat.

- Das alte Passwort gilt sofort nicht mehr. Laufende Anmeldungen der Person enden. Offene Einmal-Codes für die Windows-App gelten nicht mehr. AISPA Studio hebt eine Sperre nach Fehlversuchen auf.
- Bei der nächsten Anmeldung muss die Person wieder ein eigenes Passwort wählen.
- Das eigene Passwort über „Passwort ändern“ ändern, nicht hier.

### Neuer Anmeldelink {#neuer-anmeldelink}

Nur im Betrieb mit Server. Er hilft, wenn das Handy mit dem Passkey verloren ist. In der Windows-App die Person wählen und bei **Neuer Anmeldelink** auf **Anmeldelink erstellen** klicken.

- Der Link geht per Mail an die Person. Er steht auch zum Kopieren da.
- Ohne Mailversand geht keine Mail hinaus. Dann den Link selbst weitergeben.
- Der Link ist 24 Stunden gültig und nur einmal verwendbar.
- Ein neuer Link macht den älteren ungültig. Auch das Speichern des Zugangs macht einen offenen Link ungültig.
- Die Person öffnet den Link und legt einen neuen Passkey an.
- Rolle, Standorte und Person im Team bleiben.
- Beim Einlösen gelten alte Passkeys und die PIN nicht mehr.
- Laufende Anmeldungen enden sofort. Ein offenes Fenster empfängt höchstens noch 30 Minuten lang Änderungen. Soll der Zugang gesperrt sein, hilft [Zugang aktiv](hilfe:zugaenge#zugang-aktiv).

Den Link erstellt nur, wer den Zugang verwalten darf, und nie für sich selbst. Sieht die Person [Berichte mit Beträgen](hilfe:zugaenge#berichte-mit-betraegen) als einzelnes Recht, braucht es Inhaber oder Manager. Gesperrte, abgelaufene und ausgeschiedene Personen bekommen keinen Link.

## Verlauf {#verlauf}

Inhaber und Manager sehen am Ende des Zugangs den Abschnitt **Verlauf**. In der Windows-App ist das die Seitenleiste **Verlauf**. Die Seitenleiste öffnet sich über einen Knopf im Kopf der Karte. Der Verlauf zeigt, wer Rolle, Standorte, Sperre oder Befristung wann geändert hat. Siehe [Verlauf eines Zugangs](hilfe:zugaenge-verlauf).

## Offene Einladungen {#offene-einladungen}

Hier stehen Einladungen, die noch nicht angenommen, nicht zurückgezogen und nicht abgelaufen sind. Jede Einladung steht mit Name, Mailadresse, Rolle und Ablaufdatum da. Die Liste erscheint nur, wenn es solche Einladungen gibt. Eine Standortleitung sieht nur Einladungen für ihre Standorte.

„Zurückziehen“ macht den Link sofort ungültig. In der Windows-App heißt der Knopf auf der Karte der eingeladenen Person **Einladung zurückziehen**. Die Rückfrage „Einladung zurückziehen?“ mit **Zurückziehen** bestätigen. Wer den Link danach öffnet, kann sich damit nicht mehr anmelden.

## Empfangsgerät {#empfangsgeraet}

Am gemeinsamen Gerät der Rezeption wechselt das Team mit Name und PIN statt mit Passkey. Dazu meldet eine Person mit Verwaltungsrecht die Windows-App einmal als Empfangsgerät an. Die Anmeldung geschieht auf diesem PC unter **Geräte** und gilt für einen Standort. Verwaltungsrecht haben Inhaber, Manager und Standortleitung. Name des Geräts, Standort und Leerlaufzeit (Zeit ohne Eingabe bis zum Abmelden) stehen bei [Empfangsgerät](hilfe:geraete#empfangsgeraet).

- Am Empfangsgerät erscheinen alle Personen mit einem aktiven Zugang für diesen Standort. Dazu muss die Person eine PIN festgelegt haben. Am Gerät den eigenen Namen wählen und die PIN tippen. Die letzte Ziffer meldet an.
- Für die angemeldete Person gelten Rolle, Standorte, Sperre und Befristung wie sonst auch.
- Die Anmeldung per PIN endet nach der eingestellten Zeit ohne Eingabe. Die App warnt vorher.
- Einen Browser als Empfangsgerät gibt es nicht.

### PIN {#pin}

Die PIN legt jede Person selbst fest. In der Windows-App öffnet das Profilbild mit den eigenen Initialen ein Menü. Dort steht die Zeile „Eigene PIN“. Das Profilbild steht ganz unten in der Leiste. Die Schritte stehen unter [PIN festlegen](hilfe:anmeldung-pin-festlegen). Niemand sonst kennt oder vergibt die PIN.

Das ist die eigene PIN der App. Es ist nicht die Geräte-PIN von Windows, die beim Passkey nach dem Entsperren fragt.

- 4 bis 6 Ziffern, für Inhaber und Manager genau 6 Ziffern. Nicht nur dieselbe Ziffer, also zum Beispiel nicht „1111“. Neue Inhaber und Manager mit kürzerer PIN legen eine PIN mit 6 Ziffern fest. Bis dahin gilt die alte PIN nicht mehr.
- Nach fünf falschen Eingaben ist die PIN 15 Minuten gesperrt. In dieser Zeit meldet sich die Person mit ihrem Passkey an.
- Mit derselben PIN geben Inhaber, Manager und Standortleitung an der Kassa Rabatte frei. Das gilt über der Rabattgrenze.
- Mit derselben PIN entsperrt jede Person an jedem PC die [gesperrte App](hilfe:anmeldung-app-sperren).
