# Einzelplatz und mehrere PCs im Spa

Im Einzelplatz läuft AISPA Studio ganz auf einem Windows-PC, ohne Server und ohne Internet. Die Windows-App startet
dafür selbst eine eigene Datenbank (PostgreSQL) und den Server von AISPA Studio. Weitere PCs im selben Netz können
sich mit diesem PC als Haupt-PC verbinden.

Voraussetzungen: [Windows-PC am Empfang und Zusatz für Einzelplatz](README.md#systemvoraussetzungen).

> [!WARNING]
> Vorabstand zum Ausprobieren: keine Signatur, Kassa nur mit Test-Signatur. Nicht für den Alltag eines Spas verwenden.

## 1. Installieren

**Empfohlen: mit dem Setup.**

1. Im Release [„Windows-Setup“](https://github.com/vompa/aispa-studio/releases/tag/windows-setup) die Datei
   `AispaStudioApp-win-Setup.exe` laden (rund 200 MB) und starten. Administratorrechte sind nicht nötig.
2. Windows SmartScreen warnt („Der Computer wurde durch Windows geschützt“), weil das Setup nicht signiert ist.
   Über „Weitere Informationen“ und „Trotzdem ausführen“ geht es weiter.
3. Das Setup installiert das Programm nach `%LOCALAPPDATA%\AispaStudioApp`, legt einen Eintrag im Startmenü an und
   holt die WebView2-Runtime nach, falls sie fehlt. Datenbank und Server sind im Paket.

Die Daten liegen getrennt unter `%LOCALAPPDATA%\AispaStudio`. Updates kommen von selbst: Die App prüft nach dem Start im
Hintergrund, lädt einen neuen Stand und spielt ihn beim nächsten Start ein (Näheres unter [Neuer Stand](#neuer-stand)).

**Zweiter Weg: ZIP-Datei ohne Setup.**

1. Im Release [„Windows-App“](https://github.com/vompa/aispa-studio/releases/tag/windows-app) die Datei
   `AispaStudio-Windows.zip` laden (rund 185 MB). Der Release ist ein Vorabstand und wird bei jedem geprüften Stand
   auf `main` ersetzt.
2. Die ZIP-Datei in einen eigenen Ordner entpacken, z. B. `%LOCALAPPDATA%\Programs\AispaStudio`. Ein Ordner unter
   `C:\Program Files` geht auch, braucht aber Administratorrechte zum Entpacken.
3. Im Zielordner liegt dann der Ordner `AispaStudio-Windows`. Darin stehen `AispaStudio.Desktop.exe` und die
   Unterordner `api`, `web` und `postgres`. Nichts davon verschieben; die App findet Datenbank und Server neben sich.

Auch hier warnt SmartScreen beim ersten Start; der Weg ist derselbe („Weitere Informationen“ › „Trotzdem ausführen“).
Eine ZIP-Installation aktualisiert sich nicht selbst. Auf einem frischen PC mit Virenscanner ist das noch nicht
ausprobiert.

## 2. Als Einzelplatz starten

Auf einem PC ohne Einrichtung zeigt der erste Start die Startauswahl: **Neues Spa auf diesem PC einrichten** schaltet den
Einzelplatz ein und startet die App neu. Darunter stehen **Beispiel-Spa ansehen**, **Aus einer Sicherung wiederherstellen**
und **Mit einem vorhandenen Spa verbinden**. Die Startauswahl erscheint nur, wenn kein Schalter gesetzt ist, keine Adresse
über `AISPA_API_URL` vorgegeben ist, noch keine Betriebsart gewählt wurde und auf diesem PC kein Server antwortet.

Für Skripte und Verknüpfungen gibt es den Schalter `--standalone`; er schaltet den Einzelplatz ohne Startauswahl ein:

1. Rechtsklick auf `AispaStudio.Desktop.exe` › „Verknüpfung erstellen“. Nach dem Setup liegt die Datei unter
   `%LOCALAPPDATA%\AispaStudioApp\current`; den Eintrag im Startmenü nicht ändern, Updates erneuern ihn.
2. Rechtsklick auf die Verknüpfung › „Eigenschaften“ › im Feld „Ziel“ hinter den Pfad ` --standalone` anhängen.
3. Über die Verknüpfung starten.

Die App merkt sich die Betriebsart; jeder weitere Start läuft ohne Schalter als Einzelplatz. `--server` schaltet zurück
auf den Betrieb mit Server.

Beim ersten Start legt die App die Datenbank an und zeigt dann **„Spa einrichten“** in drei Schritten: Name des Spas und Land (Österreich,
Deutschland oder Schweiz), erster Standort, dann das Konto der Inhaberin bzw. des Inhabers mit Benutzername und Passwort.
Das geht nur an diesem PC und nur einmal. Danach bietet die App den **Wiederherstellungsschlüssel** an (**Schlüssel notieren** oder **Später**). Weitere Zugänge legt die Leitung danach unter „Zugänge“ an.

Ausführlich: Hilfethema [Einzelplatz](../../web/src/help/content/einzelplatz.md).

## 3. Tägliche Sicherung einrichten

Im Einzelplatz ist der PC die einzige Kopie aller Daten. Deshalb gleich nach dem Einrichten:

1. In der App „Sicherung“ öffnen und einen Ordner auf einem zweiten Laufwerk, einem USB-Stick oder im Netz wählen.
2. Den **Wiederherstellungsschlüssel** (sechs Vierergruppen) aufschreiben und getrennt vom PC aufbewahren, falls das nicht schon
   nach „Spa einrichten“ geschehen ist. Die App zeigt ihn nur einmal. Ohne ihn lassen sich Gesundheitsdaten aus einer Sicherung nicht zurückholen.

Die App sichert danach einmal am Tag und legt dafür in Windows die Aufgabe „AISPA Studio Sicherung“ an (jeden Abend
um 23 Uhr, wird nachgeholt, wenn der PC aus war). Es bleiben die letzten 14 Tage und die erste Sicherung jedes Monats (zwölf Monate). Ist die letzte Sicherung älter als
sieben Tage, steht ein Hinweis über allen Seiten.

Wiederherstellen auf einem neuen PC: in der Startauswahl **Aus einer Sicherung wiederherstellen** wählen (oder die App mit `--standalone` starten) und vor „Spa einrichten“ „Aus einer Sicherung
wiederherstellen …“ wählen. Gespeicherte Zugänge (TSE, Zahlung, Mailkonto, KI-Schlüssel) liegen nicht in der Sicherung und sind danach neu einzutragen.
Ausführlich: Hilfethema [Sicherung](../../web/src/help/content/sicherung.md).

## Beispiel-Spa zum Ausprobieren

Wer AISPA Studio erst ansehen will, startet die App mit dem Schalter `--demo`, am einfachsten über eine zweite
Verknüpfung (Ziel: Pfad plus ` --demo`):

- Die App legt dafür eine eigene Datenbank `aispademo` an und füllt sie mit einem Beispiel-Spa. Der erste Start dauert
  rund eine halbe Minute, die Anmeldung zeigt den Stand. Die echte Datenbank `aispadb` bleibt unberührt.
- Der Schalter gilt nur für diesen Start und schaltet immer den Einzelplatz ein. Die App merkt ihn sich nicht;
  ohne `--demo` startet sie wieder das echte Spa bzw. **„Spa einrichten“**.
- Alle Beispielkonten haben das Passwort `demo`, zum Beispiel `inhaberin@demo.aispa.test`. Die Anmeldung nennt das.
  Weitere Konten: [Testdaten](../testdaten.md).
- Über allen Seiten steht die Leiste **„Sie sehen Beispieldaten.“**. Wer den Standort verwalten darf, löscht das
  Beispiel-Spa dort mit **„Beispieldaten löschen …“**; nach der Rückfrage schließt sich die App.
- Im Beispiel-Spa sichert die App nicht und gleicht nicht mit einer zentralen Datenbank ab.

## Weitere PCs im Spa verbinden

Ein PC im Einzelplatz kann für die anderen PCs im selben Netz der **Haupt-PC** sein. Die Datenbank bleibt dabei auf
dem Haupt-PC; die anderen verbinden sich verschlüsselt (HTTPS mit eigenem Zertifikat).

1. **Am Haupt-PC:** In der App „Im Netz“ öffnen und den Einzelplatz freigeben. Die Seite zeigt die Adressen des PCs
   und einen **Verbindungscode** (20 Zeichen). Windows fragt nach der Firewall: für **private Netzwerke** erlauben.
2. **An jedem weiteren PC:** die App wie in Schritt 1 entpacken und **ohne** `--standalone` starten. Auf dem
   Startbildschirm „Mit Haupt-PC im Netz verbinden“ wählen und Adresse und Verbindungscode eintragen.
3. Angemeldet wird mit denselben Zugängen wie am Haupt-PC.

Der Haupt-PC muss laufen und die App offen haben, solange an den anderen PCs gearbeitet wird; im Router braucht er eine
feste IP-Adresse. Die App öffnet keine Ports am Router. Verwalten von zu Hause geht über ein VPN des Spas oder einen
eigenen [Server](server.md), nicht über eine Portweiterleitung.

Ausführlich: Hilfethemen [Im Netz](../../web/src/help/content/im-netz.md) und
[Verwalten von zu Hause](../../web/src/help/content/verwalten-von-zu-hause.md).

## Wo was liegt

| Was | Wo |
| --- | --- |
| Programm | mit Setup `%LOCALAPPDATA%\AispaStudioApp` (darin `current` mit der App); mit ZIP-Datei der Ordner, in den sie entpackt wurde |
| Daten, Datenbank, Protokolle | `%LOCALAPPDATA%\AispaStudio\daten` (Datenbank in `pg`, Protokolle in `protokolle`); das echte Spa liegt in der Datenbank `aispadb`, das Beispiel-Spa (`--demo`) in `aispademo` im selben Ordner |
| Zugang zur Datenbank und Schlüssel für Gesundheitsdaten | `%LOCALAPPDATA%\AispaStudio\daten\zugang.bin`, mit Windows geschützt; lesbar nur für dasselbe Windows-Konto |
| Zwischenspeicher für Netzausfall | `%LOCALAPPDATA%\AispaStudio\offline.bin` |
| Ports | Datenbank und Server nur an 127.0.0.1 (meist 55432 und 55086), im Netz HTTPS auf 55443 |

Immer mit demselben Windows-Konto arbeiten: Ein anderes Konto kann `zugang.bin` nicht lesen.

## Neuer Stand

Für gekoppelte Stellen mit zentralem Abgleich gilt vor der neuen Kassa-Einrichtung zusätzlich die [gemeinsame Upgrade-Checkliste](cash-register-upgrade.md). Alle Stellen, auch zeitweise ausgeschaltete, müssen bestätigt aktualisiert sein, bevor die neuen Funktionen und der Abgleich wieder genutzt werden.

**Mit Setup** kommt ein neuer Stand von selbst. Die App prüft nach dem Start im Hintergrund, ob es einen neuen Stand
gibt, und lädt ihn. Eingespielt wird er beim nächsten Start der App; ein neuer Stand ist also meist beim übernächsten
Start da. Fehlt das Netz, passiert nichts. Läuft die App an diesem PC schon oder startet gerade die abendliche Sicherung,
wartet das Einspielen bis zum nächsten Start. Die Daten unter `%LOCALAPPDATA%\AispaStudio` bleiben, die Datenbank wird beim
Start auf den neuen Stand gebracht.

**Mit ZIP-Datei** geht es von Hand:

1. Prüfen, dass die letzte Sicherung von heute ist.
2. Die App schließen.
3. Die neue ZIP-Datei in denselben Ordner entpacken und dabei die alten Dateien ersetzen.
4. Die App wie gewohnt starten.

## Entfernen

**Mit Setup:** Windows-Einstellungen › Apps › AISPA Studio › Deinstallieren. Das löscht nur das Programm unter
`%LOCALAPPDATA%\AispaStudioApp` und die Windows-Aufgabe „AISPA Studio Sicherung“; die Daten und die Sicherungen bleiben
stehen. Die Meldung „Deinstallation abgeschlossen“ mit „OK“ schließen und den PC nicht vorher neu starten: Erst danach
verschwindet der Programmordner ganz.

**Mit ZIP-Datei:** die App schließen, den Programmordner löschen und in der Windows-Aufgabenplanung die Aufgabe
„AISPA Studio Sicherung“ löschen. Sonst startet Windows jeden Abend eine App, die es nicht mehr gibt.

**In beiden Fällen:** Die Daten nur löschen, wenn sie wirklich weg sollen (`%LOCALAPPDATA%\AispaStudio`); vorher prüfen,
ob eine aktuelle Sicherung existiert.

## Wenn etwas nicht geht

| Was passiert | Was tun |
| --- | --- |
| „Einzelplatz startet nicht“ | Die Meldung nennt den Grund und den Pfad zum Protokoll in `protokolle`. Von dort geht auch „Aus einer Sicherung wiederherstellen“. |
| SmartScreen blockiert Setup oder Start | „Weitere Informationen“ › „Trotzdem ausführen“ (Setup und App sind nicht signiert). |
| Weiterer PC findet den Haupt-PC nicht | Haupt-PC an und App offen? Firewall für private Netzwerke erlaubt? Adresse und Verbindungscode auf der Seite „Im Netz“ vergleichen. |
| Gesundheitsdaten nicht lesbar | Die App läuft unter einem anderen Windows-Konto als beim Einrichten, oder `zugang.bin` fehlt. Mit dem ursprünglichen Konto starten oder aus der Sicherung wiederherstellen. |
| Hilfe bleibt leer | Die WebView2-Runtime fehlt (nur Windows 10 ohne Edge); bei Microsoft kostenlos laden. |
| „AISPA Studio kann auf diesem PC nicht starten“ | Die Startprüfung hat einen Fund, der den Start verhindert: Windows älter als 10 22H2, kein 64-Bit-Windows oder weniger als 1 GB frei auf dem Laufwerk der Daten. Die Karte nennt den Grund; Windows aktualisieren bzw. Platz schaffen und die App neu starten. |

Technische Einzelheiten zu allen Schaltern und Dateien: [Betriebsarten und Module: Referenz](operating-modes.md).
