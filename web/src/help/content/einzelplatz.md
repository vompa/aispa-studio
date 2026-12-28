---
art: einstellung
bereich: Einzelplatz
oberflaeche: windows-app, verwaltung
rollen: inhaber, manager
---
# Einzelplatz

Im Einzelplatz-Betrieb läuft AISPA Studio ganz auf einem Windows-PC, ohne Server und ohne Internet.

Im Einzelplatz-Betrieb startet die Windows-App selbst eine eigene Datenbank (PostgreSQL) und AISPA Studio im Hintergrund. Kalender, Kunden, Kassa, Dienstplan, Berichte und Zugänge funktionieren wie mit Server. Die Terminannahme per Mail ist eingeschaltet, siehe [Im Einzelplatz](hilfe:postfach#einzelplatz). Die übrigen Webmodule sind in der Grundeinstellung ausgeschaltet. Das sind zum Beispiel Online-Buchung, KI-Assistent und Erinnerungen.

Weitere PCs im Spa verbinden sich bei Bedarf mit diesem PC. Mehr dazu steht unter „Im Netz“. Eine zentrale Datenbank für mehrere Standorte kann später dazukommen. Mehr dazu steht unter „Abgleich“.

## Einzelplatz einschalten {#einschalten}

Das Setup `AispaStudioApp-win-Setup.exe` installiert AISPA Studio. Das Setup braucht keine Administratorrechte. Es holt fehlende Voraussetzungen nach. Updates kommen von selbst: Die App lädt einen neuen Stand im Hintergrund. Beim nächsten Start spielt die App den neuen Stand ein. Läuft die App dabei schon an diesem PC, wartet das Update bis zum nächsten Start. Dasselbe gilt, wenn die App gerade sichert. Vor jedem Update legt der Einzelplatz selbst einen Stand ab. Die letzten zwei bleiben liegen.

Ist auf einem PC noch nichts eingerichtet, zeigt der erste Start die Startauswahl. **Neues Spa auf diesem PC einrichten** schaltet den Einzelplatz ein. Die App startet dann neu und zeigt „Spa einrichten“. Die App merkt sich die Wahl. Jeder weitere Start läuft als Einzelplatz. Darunter stehen:

- **Beispiel-Spa ansehen**
- **Aus einer Sicherung wiederherstellen**
- **Mit einem vorhandenen Spa verbinden**

**Mit einem vorhandenen Spa verbinden** zeigt die Karten für Netzwerk und Server. **Zurück zur Auswahl** führt wieder hierher.

![Startauswahl mit den vier Wegen Neues Spa, Beispiel-Spa, Sicherung und Verbinden](images/app/startauswahl.png)

Die Daten des Einzelplatzes bleiben auf dem PC liegen.

Für Skripte und Verknüpfungen gibt es zwei Schalter:

- `--standalone` schaltet den Einzelplatz ein.
- `--server` schaltet den Betrieb mit Server ein.

Die App merkt sich den gewählten Schalter. Die Startauswahl erscheint dann nicht. Die Startauswahl erscheint auch nicht bei einer gespeicherten Verbindung. Dasselbe gilt für einen Server, der auf diesem PC antwortet.

## Beispiel-Spa ausprobieren {#beispiel-spa}

Zum Ansehen in der Startauswahl **Beispiel-Spa ansehen** wählen. Für Skripte und Verknüpfungen die App mit dem Schalter `--demo` starten. Die App legt dann eine eigene Datenbank `aispademo` an und füllt sie mit einem Beispiel-Spa. Das echte Spa in der Datenbank `aispadb` bleibt unberührt.

- Der Schalter `--demo` gilt nur für diesen Start. Er schaltet immer den Einzelplatz ein. Die App merkt sich den Schalter nicht.
- Ohne `--demo` startet wieder das echte Spa.
- Der erste Start dauert rund eine halbe Minute. Die Anmeldung zeigt den Stand.
- Alle Beispielkonten haben das Passwort `demo`, zum Beispiel `inhaberin@demo.aispa.test`.
- Über allen Seiten steht die Leiste „Sie sehen Beispieldaten.“ Wer den Standort verwalten darf, löscht das Beispiel-Spa dort mit **Beispieldaten löschen …**. Nach der Rückfrage schließt sich die App.
- Im Beispiel-Spa sichert die App nicht und gleicht nicht ab.
- Die Termine im Beispiel-Spa reichen vier Wochen voraus.
- Reichen die Termine weniger als zwei Wochen voraus, legt die App das Beispiel-Spa neu an. Das passiert beim nächsten Start mit `--demo`. Eigene Einträge im Beispiel-Spa gehen dabei verloren.

## Wo die Daten liegen {#daten}

- Alle Daten liegen im Ordner `%LOCALAPPDATA%\AispaStudio\daten` des Windows-Kontos, mit dem die App läuft. Die Datenbank ist nur auf diesem PC selbst erreichbar.
- Das Passwort der Datenbank und der Schlüssel für die Gesundheitsdaten entstehen beim ersten Start zufällig. Beide liegen mit Windows geschützt in `zugang.bin`.
- Passwort und Schlüssel kann nur dasselbe Windows-Konto auf demselben PC lesen. Deshalb immer mit demselben Windows-Konto arbeiten.
- Gesundheitsdaten (Anamnesen) sind in der Datenbank zusätzlich verschlüsselt. Die Anamnese ist der Gesundheitsfragebogen des Gastes.
- Die Seite „Anmelden“ (`/anmelden/`) und „Mein Tag“ (`/mein-tag/`) gibt es auch im Browser auf diesem PC. Die Adresse zeigt die App beim Einrichten an (`http://127.0.0.1:…`).
- Die Verwaltung läuft nur in der Windows-App.
- Startet der Einzelplatz nicht, zeigt die App „Einzelplatz startet nicht“. Dort stehen der Grund und der Pfad zum Protokoll. Von dort geht auch „Aus einer Sicherung wiederherstellen“.
- Beendet sich AISPA Studio im Hintergrund, startet die App es wieder. Sie prüft das, sobald keine Verbindung besteht.
- Solange steht oben „AISPA Studio antwortet auf diesem PC nicht“. Buchen und Kassieren warten. Es wird nichts vorgemerkt, und es gibt keinen Ersatzbeleg.
- Ist die App zweimal offen, läuft der Einzelplatz weiter, bis das letzte Fenster schließt.
- Nach dem Schließen beendet die App die Datenbank noch im Hintergrund. Wer die App gleich wieder öffnet, sieht dann kurz „AISPA Studio ist auf diesem PC noch beschäftigt“. Der Start geht von selbst weiter.
- Die Datenbank läuft nur mit der PostgreSQL-Version, die sie angelegt hat. Bringt ein Update eine andere Version mit, startet die App die Datenbank nicht. Die App nennt beide Versionen. Die Daten gehen dabei nicht verloren. Ein Wechsel der Version braucht einen eigenen Umzug der Daten. Dafür den Support rufen.
- Die Setup-Installation und der ZIP-Ordner teilen sich diesen Datenordner. Hat die neuere App die Daten schon umgestellt, startet die ältere App nicht. Die App meldet, dass die Datenbank zu einem neueren Stand gehört. Die Daten bleiben unverändert. Dann die neuere App starten.
- Daten aus einer älteren Vorabversion öffnet die App nicht. Sie meldet dann „ältere Vorabversion“. Die Daten bleiben unverändert. Für die neue Version die App schließen und den Ordner `%LOCALAPPDATA%\AispaStudio\daten` umbenennen. Beim nächsten Start legt die App einen leeren Ordner an.

Ohne Abgleich ist der PC die einzige Kopie aller Daten. Deshalb gehört zum Einzelplatz immer die tägliche Sicherung. Mehr dazu steht unter „Sicherung“.

## Ausgeschaltete Webmodule {#module}

Ist ein Webmodul ausgeschaltet, fehlt sein Bereich in der Verwaltung:

- **Erinnerungen** gehört zum Modul Erinnerungen oder Wiederbuchung.
- **Postfach & Nummern** gehört zur Terminannahme. Im Einzelplatz fehlt es nur im Beispiel-Spa und mit zentraler Datenbank.
- **Zahlungen** gehört zur Online-Buchung.

Ohne die Online-Buchung fehlen außerdem:

- unter **Standorte & Räume** der Abschnitt **Online-Buchung**
- in der Kassa das Weltkugel-Symbol **Online-Zahlungen**
- im Kalender im Menü neben **Termin** der Eintrag **Warteliste ansehen**

**KI** bleibt immer da. Hat der Server die Stufe „Start“, zeigt die Seite **Erinnerungen** die Erinnerungen vor dem Termin. Die Wiederbuchungs-Hinweise fehlen dort, weil sie erst ab der Stufe „Spa“ dabei sind. Die Module in den Einstellungen des Servers einschalten, nicht in der App.

Im Einzelplatz fehlt außerdem, was nur mit Server geht:

- im Management das Kästchen **Mit anderen Spas vergleichen**,
- im Menü **Ausgabe** das Kästchen **Wochen- und Monatsbericht per Mail**, solange kein Mailversand eingerichtet ist,
- am PC mit der Datenbank in der Navigationsleiste die Pille **Online**. Die Pille zeigte dort nur die Verbindung zum eigenen PC.
- die Terminannahme über WhatsApp, SMS und Anrufe,
- in der Hilfe die Themen zu Online-Buchung, Pausenraum, Handy-Apps und Einladungen.

**Kalender-Abos** und die Kalenderdatei bleiben. Die Kalender-Abos holen Feiertage aus dem Internet. Die Kalenderdatei speichert eine Datei auf dem PC.

## Spa einrichten {#einrichten}

Beim allerersten Start ist die Datenbank leer. Die App zeigt dann „Spa einrichten“. Das Einrichten geht nur einmal und nur direkt an diesem PC, nicht über das Netz. Danach legt die Leitung alle weiteren Zugänge unter „Verwaltung“ › „Team“ mit **Person einladen** oder **Zugang anlegen** an.

Die Einrichtung hat drei kurze Schritte. Die Leiste über der Karte zeigt die Schritte **Spa**, **Standort** und **Ihr Konto**. Erledigte Schritte tragen ein Häkchen. **Weiter** ist erst aktiv, wenn die Pflichtfelder des Schritts ausgefüllt sind. **Zurück** geht einen Schritt zurück, ohne dass Eingaben verloren gehen.

- Schritt 1: Name des Spas und Land
- Schritt 2: der erste Standort
- Schritt 3: das Konto des Inhabers

**Aus einer Sicherung wiederherstellen …** und **Mit einem bestehenden Spa verbinden …** stehen schon in Schritt 1. Beide klappen einen Bereich auf. Es ist immer nur einer der beiden offen: Wer den anderen öffnet, klappt den ersten zu. Enter in einem Feld des Bereichs löst dessen Knopf aus. **Abbrechen** klappt ihn wieder zu und verwirft die Eingaben darin.

### Name des Spas {#spa-name}

Schritt 1. Der Name des Betriebs, wie er in der App erscheint. Pflichtfeld.

### Land {#land}

Österreich, Deutschland oder Schweiz. Standard ist Österreich. AISPA Studio speichert das Land beim Spa. Das Land legt für den ersten Standort Zeitzone und Währung fest:

- Österreich: Wien und EUR
- Deutschland: Berlin und EUR
- Schweiz: Zürich und CHF

### Erster Standort {#erster-standort}

Schritt 2. Name des ersten Standorts, zum Beispiel Ort oder Adresse. Pflichtfeld. Weitere Standorte legt der Inhaber später an.

### „Ihr Name“ {#inhaber-name}

Schritt 3. Der Name der Person, die einrichtet. Diese Person bekommt die Rolle Inhaber mit Zugang zu allen Standorten. Pflichtfeld.

### Benutzername und Passwort {#zugang}

Mit Benutzername und Passwort meldet sich der Inhaber künftig an. Der Benutzername ist frei wählbar, auch mit Umlauten. Das Passwort hat mindestens 8 Zeichen. Sonst gibt es keine Vorgaben. Das Passwort zweimal gleich eingeben.

**Spa einrichten** im dritten Schritt legt Spa, ersten Standort und Inhaber-Konto an. Danach meldet **Spa einrichten** gleich an. Einen Fehler beim Einrichten zeigt die App in diesem Schritt, zum Beispiel zum Passwort. Liegt der Fehler an einem Feld eines früheren Schritts, führt **Zurück** dorthin.

### Nach dem Einrichten {#nach-dem-einrichten}

Die App bestätigt das angelegte Spa und bietet den Wiederherstellungsschlüssel an.

![Bestätigung nach dem Einrichten mit den Knöpfen Schlüssel notieren und Später](images/app/einrichten-abschluss.png)

- **Schlüssel notieren** erzeugt den Schlüssel und zeigt ihn an. Den Schlüssel aufschreiben und getrennt vom PC aufbewahren. Die App zeigt ihn nur dieses eine Mal. **Ich habe den Schlüssel notiert** ankreuzen, dann **Weiter** wählen.
- **Später** überspringt den Schlüssel. Die App erzeugt ihn dann beim ersten „Speichern und sichern“ auf der Seite [Sicherung](hilfe:sicherung#wiederherstellungsschluessel).

Danach öffnet sich der Assistent [Betrieb einrichten](hilfe:firmendaten#betrieb-einrichten-assistent). Der Schlüssel allein ist noch keine Sicherung. Dafür auf der Seite „Sicherung“ einen Ordner wählen.

## Mit einem bestehenden Spa verbinden {#verbinden}

Dieser Weg ist für einen weiteren PC eines Spas, das schon abgleicht. Das Spa gleicht dabei mit einer zentralen Datenbank ab. Ein Beispiel ist ein zweiter Standort mit eigenem PC. Dieser PC richtet kein neues Spa ein. Beim ersten Abgleich holt der PC das ganze Spa samt Zugängen. Der Link „Mit einem bestehenden Spa verbinden …“ steht unter „Spa einrichten“.

### Verbindung zur zentralen Datenbank {#verbinden-verbindung}

Hier steht dieselbe Art Angabe wie unter „Abgleich“. Ein Beispiel: `Host=db.meinspa.at;Database=aispadb;Username=badischl;Password=…;SSL Mode=Require`. Die Leitung bekommt die Angabe vom Betreiber der zentralen Datenbank. Am besten hat jeder PC ein eigenes Konto. Die App zeigt die Eingabe verdeckt an. **Verbindung zeigen** macht sie zum Prüfen lesbar.

### Schlüsselcode des Spas {#verbinden-code}

Der Schlüsselcode ist ein Code aus 24 Zeichen. Die Leitung sieht ihn am ersten PC unter „Abgleich“ mit „Schlüsselcode anzeigen“. Am Schlüsselcode erkennt dieser PC, zu welchem Spa er gehört. Ohne den Schlüsselcode geht das Verbinden nicht.

„Verbinden“ geht, sobald beides eingetragen ist. Danach zeigt die App „Mit dem Spa verbinden“. Die App prüft alle fünf Sekunden, ob das Spa angekommen ist. Beim ersten Mal dauert das etwas. Schlägt der Abgleich fehl, steht der Grund dort. „Neu prüfen“ fragt sofort nach. Sobald das Spa da ist, erscheint die Anmeldung. Jede Person meldet sich mit ihrem gewohnten Benutzernamen und Passwort an.

## Aus einer Sicherung wiederherstellen {#wiederherstellen}

Das Wiederherstellen ist für drei Fälle gedacht:

- ein neuer PC, nachdem der alte PC ausgefallen ist,
- die Zugangsdaten auf diesem PC sind nicht mehr lesbar, zum Beispiel nach einem neuen Windows-Konto,
- die Datenbank auf diesem PC startet nicht mehr, die Zugangsdaten sind aber lesbar.

Der Link „Aus einer Sicherung wiederherstellen …“ steht unter „Spa einrichten“ und auf der Seite „Einzelplatz startet nicht“.

- Wiederherstellen geht nur, solange auf diesem PC noch kein Spa eingerichtet ist. So überschreibt das Wiederherstellen nie etwas.
- AISPA Studio legt vorhandene Daten auf diesem PC beiseite und löscht sie nicht. Die Daten liegen dann in einem Ordner mit „vor-wiederherstellung“ und Datum im Namen.
- Wer die App beim Einspielen schließt, verliert nichts: AISPA Studio spielt die Sicherung im Hintergrund zu Ende ein. Schaltet sich der PC mittendrin aus, bleibt nichts Halbes zurück. Dann das Wiederherstellen neu starten.
- Danach meldet sich jede Person an wie zum Zeitpunkt der Sicherung. Alle Eingaben nach der Sicherung fehlen.
- War der PC „Im Netz“ freigegeben, den PC neu freigeben. Dabei entsteht ein neuer Verbindungscode.
- Gespeicherte Zugänge stehen nicht in der Sicherung. Dazu zählen der TSE-Zugang, die Zahlungszugänge, das Mailkonto und der KI-Schlüssel. Auf einem neuen PC sind sie unlesbar. Diese Zugänge nach dem Wiederherstellen neu eintragen, bevor die Kassa bucht.

### Sicherungsdatei {#sicherungsdatei}

Den vollen Pfad der Sicherung eintragen, zum Beispiel `D:\Sicherung\aispa-20261019-080000.dump`. Oder die Sicherung über „Datei wählen“ wählen. Die Schlüsseldatei mit demselben Namen und der Endung `.schluessel.json` muss im selben Ordner liegen. Meist ist die neueste Sicherung die richtige.

### Wiederherstellungsschlüssel {#wiederherstellen-schluessel}

Der Code aus 24 Zeichen, notiert nach „Spa einrichten“ oder beim Einrichten der Sicherung. Bindestriche sind egal. Passt der Code nicht zur Sicherung, meldet die App „Der Wiederherstellungsschlüssel passt nicht zu dieser Sicherung.“ Gibt es inzwischen einen neuen Schlüssel, brauchen ältere Sicherungen den alten Schlüssel.

„Wiederherstellen“ geht, sobald beide Felder ausgefüllt sind. Die App zeigt die Schritte an und startet danach mit den wiederhergestellten Daten.

## Anmelden {#anmelden}

Im Einzelplatz meldet sich jede Person mit Benutzername und Passwort an. Nach fünf falschen Passwörtern ist das Konto fünf Minuten gesperrt. Neue Personen bekommen von der Leitung unter „Verwaltung“ › „Team“ einen Benutzernamen und ein Startpasswort.

### Eigenes Passwort wählen {#passwort-waehlen}

Wer mit einem Startpasswort angemeldet ist, muss zuerst ein eigenes Passwort wählen. Das Passwort hat mindestens 8 Zeichen. Das Passwort zweimal eingeben. Vorher geht nichts anderes.

### Passwort vergessen {#passwort-vergessen}

Ein vergessenes Passwort setzt normalerweise die Leitung unter „Verwaltung“ › „Team“ im Bereich **Profil** neu. Gibt es niemanden mit diesem Recht, geht es mit dem Wiederherstellungsschlüssel. Das ist zum Beispiel so, wenn der Inhaber sein eigenes Passwort vergessen hat. Die Felder dafür:

- **Benutzername**: das Konto mit dem vergessenen Passwort.
- **Wiederherstellungsschlüssel**: der notierte Code aus 24 Zeichen.
- **Neues Passwort** und **Neues Passwort wiederholen**: mindestens 8 Zeichen.

„Passwort setzen und anmelden“ macht Folgendes:

- setzt das Passwort,
- hebt eine Sperre nach Fehlversuchen auf,
- beendet alte Anmeldungen,
- meldet an.

Das Zurücksetzen geht nur direkt am Haupt-PC (der PC im Spa mit den Daten). Von einem anderen PC im Netz geht es nicht. Außerdem muss eine Sicherung mit Wiederherstellungsschlüssel eingerichtet sein.
