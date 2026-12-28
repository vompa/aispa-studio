---
art: einstellung
bereich: Geräte
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: geraete
---
# Geräte

Die Seite „Geräte“ in der Windows-App gilt nur für diesen PC. Sie betrifft Bondrucker, Kartenterminal, automatische Sperre und die Frage, ob dieser PC ein Empfangsgerät ist.

Außerdem koppelt die Leitung hier die Anzeigen im Pausenraum. Die Seite sehen alle, die Termine buchen dürfen (Inhaber, Manager, Standortleitung, Rezeption).

## Bondrucker {#bondrucker}

Das Einrichten macht die Leitung oder die IT-Betreuung. Die Rezeption sieht hier den Stand der Geräte.

Der Bondrucker ist ein Drucker im Netzwerk, der ESC/POS versteht. ESC/POS ist die übliche Befehlssprache für Bondrucker. Übliche Geräte sind von Epson, Star oder Bixolon. Die App schickt die Daten direkt an den Drucker. Der Weg dorthin steht unter „Anschluss“. Ein Port ist ein Anschluss im Netzwerk. Einen Windows-Druckertreiber braucht es nicht.

AISPA Studio erzeugt den Beleg samt QR-Code und Papierschnitt. Die App reicht ihn nur weiter.

Die Einstellungen gelten nur an diesem PC. Die App übernimmt sie erst mit „Speichern“. Jede Person, die die Seite sieht, darf die Einstellungen ändern.

### Adresse {#drucker-adresse}

Hier steht die IP-Adresse (die Adresse eines Geräts im Netz) oder der Name des Druckers im Netz, zum Beispiel `192.168.1.60`. Port 9100 gilt ohne Angabe. Einen anderen Port mit Doppelpunkt anhängen, zum Beispiel `192.168.1.60:9100`.

- Leer ist der Standard und bedeutet: Kein Bondrucker an diesem PC. Dann druckt die Kassa nichts. Beim Beleg steht „Kein Bondrucker eingerichtet (unter „Geräte“).“ Außerdem ist „Drucken“ ausgegraut.
- Die Adresse steht meist auf dem Selbsttest-Ausdruck des Druckers. Empfohlen: Dem Drucker im Router eine feste Adresse geben, damit die Adresse sich nicht ändert.
- Bei „Netzwerk (Standard)“ wartet die App 10 Sekunden. Dann meldet sie „Bondrucker unter … nicht erreichbar.“

### Anschluss {#drucker-anschluss}

Das Feld bestimmt, wie dieser PC den Drucker anspricht. Port und Protokoll stehen unter „Technische Angaben“.

- **Netzwerk (Standard):** Für Star, Bixolon und ältere Epson-Drucker. Die App schickt den Beleg direkt an Port 9100.
- **Epson ePOS (verschlüsselt):** Für Epson-Drucker mit „Secure Printing“. In der EU liefert Epson neue Drucker seit 2025 so aus. Über Port 9100 drucken sie nichts. Die App schickt denselben Beleg verschlüsselt an den Drucker. Der Drucker meldet zurück, ob er gedruckt hat.

Der Drucker hat ein eigenes Zertifikat, das kein Browser kennt. Beim ersten erfolgreichen Druck merkt sich der PC dieses Zertifikat zur eingetragenen Adresse. Danach druckt er dort nur noch auf diesem Gerät. Antwortet ein anderes Gerät, schickt die App ihm keinen Beleg.

### Diesem Drucker vertrauen {#drucker-vertrauen}

Der Knopf erscheint nach einem **Probedruck**, wenn unter der Adresse ein anderer Drucker antwortet. Das ist nach einem Tausch so oder wenn der Drucker zurückgesetzt wurde. Nur dann auf den Knopf klicken. Danach druckt der PC wieder. Den Knopf sehen nur Personen, die Zugänge verwalten dürfen. Wurde am Drucker nichts geändert, die IT-Betreuung fragen.

### Meldungen bei „Epson ePOS (verschlüsselt)“ {#bondrucker-meldungen}

- „Der Bondrucker unter … antwortet nicht.“: Der Drucker ist erreichbar, das Druckwerk antwortet aber nicht. Papier und Deckel prüfen. Den Drucker aus- und wieder einschalten.
- „Der Deckel des Bondruckers ist offen.“: Den Deckel schließen und erneut drucken.
- „Der Bondrucker hat kein Papier.“: Eine neue Rolle einlegen und erneut drucken.
- „Unter … antwortet ein anderer Bondrucker als bisher.“: Siehe [Diesem Drucker vertrauen](hilfe:geraete#drucker-vertrauen).
- „Der Bondrucker hat nicht gedruckt (Code …)“: Der Drucker meldet einen anderen Fehler. Den Code an die IT-Betreuung geben.
- „Der Bondrucker unter … hat nicht rechtzeitig geantwortet.“: Der Bon ist vielleicht schon gedruckt. Vor dem erneuten Drucken am Drucker nachsehen. Auch ein ausgeschalteter Drucker kann diese Meldung auslösen.
- „Die Adresse „…“ des Bondruckers ist ungültig.“: Nur die IP-Adresse oder den Namen eintragen, ohne „https://“.

### Zeichen pro Zeile {#zeichen-pro-zeile}

Das Feld bestimmt die Breite des Belegs. Zur Wahl stehen 42, 48 und 32 Zeichen. Standard sind 42 Zeichen.

- 80 mm Papier: 42 oder 48 Zeichen, je nach Drucker und Schrift. Bricht der Beleg mitten in der Zeile um, 42 wählen. Bleibt rechts viel Platz, 48 wählen.
- 58 mm Papier: 32 Zeichen.

Die Einstellung wirkt auf jeden Beleg, den dieser PC druckt. Für den Probedruck gilt sie nicht.

### Nach dem Kassieren und Stornieren automatisch drucken {#automatisch-drucken}

Eingeschaltet (Standard) druckt dieser PC den Beleg gleich nach dem Kassieren und nach einem Storno. Ein weiterer Klick ist dafür nicht nötig. Ausgeschaltet druckt der PC den Beleg nur, wenn jemand ihn in der Kassa ausdrücklich druckt.

Ohne Adresse eines Bondruckers hat der Haken keine Wirkung.

### Probedruck {#probedruck}

Der Probedruck schickt sofort einen kurzen Zettel an die eingetragene Adresse. Auf dem Zettel stehen „AISPA Studio“, „Probedruck“, Datum und Uhrzeit. Ist ein [Logo hinterlegt](hilfe:stammdaten-logo-hinterlegen), steht es ganz oben darüber. Der Probedruck schneidet das Papier ab.

Der Probedruck geht direkt an den Drucker, ohne Beleg. Das Logo holt die App vom Server. Ist der PC kein Empfangsgerät, kommt das Logo des Betriebs. Ohne Verbindung druckt der Zettel ohne Logo. Er braucht kein vorheriges „Speichern“.

Daneben steht das Ergebnis: „Probedruck geschickt.“ oder die Fehlermeldung. Ist keine Adresse eingetragen, erscheint „Erst die Adresse des Druckers eintragen.“

## Kartenterminal {#kartenterminal}

AISPA Studio steuert ein Kartenterminal im Netz selbst an. Die Kassa schickt den Betrag, und das Terminal fragt die Karte ab. Das Ergebnis kommt automatisch zurück. AISPA Studio unterstützt die Protokolle ZVT (Deutschland, Österreich) und OPI (zum Beispiel Worldline, Schweiz). ZVT und OPI sind Sprachen, in denen die Kassa mit dem Terminal spricht.

Wichtig: Ein Terminal darf nur an **einem** PC gewählt sein. Das ist der PC, neben dem es steht. Nur dieser PC schickt Zahlungen, Stornos und Gutschriften an das Gerät. Kassen auf anderen PCs geben ihre Kartenzahlungen über AISPA Studio an diesen PC weiter. Die App muss an diesem PC dafür offen sein.

### Terminal an diesem PC {#terminal-auswahl}

Die Auswahlliste zeigt alle Terminals im Netz der Standorte, die die angemeldete Person sehen darf. Jedes Terminal steht mit Name, Standort, Protokoll und Adresse da, zum Beispiel „Empfang · Gmunden · ZVT 192.168.1.50:20007“.

- „Keines (Karte am eigenständigen Gerät oder anderer PC)“ ist der Standard. Dann steuert dieser PC kein Terminal an. Kartenzahlungen am eigenständigen Gerät eintippen. Oder die Kartenzahlungen laufen über das Terminal eines anderen PCs.
- Die Wahl gilt erst nach „Speichern“. Danach verbindet sich dieser PC mit dem Terminal. Alle zwei Sekunden fragt er bei AISPA Studio nach. Er prüft dabei, ob eine Zahlung, ein Storno oder eine Gutschrift wartet.
- Wählen und speichern darf jede Person, die die Seite sieht.

Unter der Auswahl steht, was das Terminal zuletzt gemeldet hat, zum Beispiel „Wartet auf Zahlungen.“ Ein gelber Hinweis erscheint, wenn die Verbindung zum Terminal mitten in einer Zahlung abgebrochen ist. Dann ist unklar, ob die Karte belastet ist. Zuerst am Terminal oder auf dem Terminal-Beleg nachsehen. Erst danach in der Kassa weiterarbeiten. Bei einer Zahlung die Zahlung an der Kassa abbrechen oder stornieren. Bei einer Gutschrift die Gutschrift falls nötig direkt am Terminal ausführen. Die App meldet so einen Fall nicht von selbst als bezahlt.

### Neues Terminal im Netz {#neues-terminal}

Dieser Abschnitt ist nur für Personen, die den Standort verwalten dürfen (Inhaber, Manager, Standortleitung). Mit den Feldern entsteht ein Terminal für das ganze Spa:

- **Name**: Der Name ist frei wählbar und hat 1 bis 100 Zeichen. Der Vorschlag ist „Empfang“. Der Name erscheint in der Auswahl und in der Kassa.
- **Standort**: Das ist der Standort, zu dem das Terminal gehört. Die Kassen dieses Standorts können damit kassieren. Der Standort bestimmt auch die Währung für das Terminal: CHF in der Schweiz, sonst EUR.
- **Protokoll**: Das ist die Sprache, in der die Kassa mit dem Terminal spricht. Zur Wahl stehen „ZVT (Deutschland, Österreich; meist Port 20007)“ (Standard) oder „OPI (z. B. Worldline, Schweiz; meist Port 20002)“. Welches Protokoll das Terminal spricht, sagt der Zahlungsdienstleister bei der Einrichtung.
- **Adresse**: Hier stehen IP-Adresse und Port des Terminals, zum Beispiel `192.168.1.50:20007`. Ohne Port nimmt die App 20007 bei ZVT und 20002 bei OPI.

„Terminal anlegen“ ist erst möglich, wenn Name, Standort und Adresse ausgefüllt sind. Das neue Terminal ist gleich in der Auswahl oben gewählt. Dieser PC steuert es aber erst nach „Speichern“ an.

### Gewähltes Terminal entfernen {#terminal-entfernen}

Das ist nur für Inhaber, Manager und Standortleitung. Das Entfernen legt das oben gewählte Terminal still. Das Terminal steht danach an keinem PC und in keiner Kassa mehr zur Wahl. Dieser PC stellt auf „Keines“ um und speichert gleich. Bisherige Zahlungen und Belege bleiben unverändert.

## Anzeigen im Pausenraum {#anzeigen}

Ein Bildschirm im Pausenraum zeigt den Tag des Standorts: wer wann Termine hat, welche Räume frei sind und die nächsten Termine. Statt der Gastnamen stehen dort nur Initialen. Gesundheitsdaten stehen dort nie. Die Anzeige liest nur. Die Anzeige kann keinen Termin buchen, verschieben oder absagen.

Den Abschnitt sehen nur Personen mit dem Recht „Standort verwalten“: Inhaber, Manager und Standortleitung. Jede gekoppelte Anzeige steht mit ihrem Namen in der Liste.

### Code vom Bildschirm {#anzeige-code}

Die Anzeige zeigt nach dem Öffnen einen Code aus acht Zeichen, zum Beispiel „K7QM-2XRT“. Groß- und Kleinschreibung und der Bindestrich sind nicht wichtig. Der Code gilt 10 Minuten.

### Name der Anzeige {#anzeige-name}

Der Name macht die Anzeige in der Liste erkennbar. Zum Beispiel „Pausenraum“ ist der Vorschlag. Der Name hat 1 bis 100 Zeichen.

### Standort {#anzeige-standort}

Das ist der Standort, dessen Tag die Anzeige zeigt. Vorausgewählt ist der Standort dieses PCs, wenn dieser PC ein Empfangsgerät ist. Sonst ist der erste Standort der Liste vorausgewählt.

### Anzeige koppeln {#anzeige-koppeln}

Der Knopf koppelt die Anzeige mit dem Code an den Standort. Wenige Sekunden später zeigt die Anzeige den Tag. Steht „Diesen Code kennt keine Anzeige, oder er ist abgelaufen.“, den Code noch einmal vom Bildschirm abtippen.

### Kopplung aufheben {#anzeige-widerrufen}

Der Knopf nimmt einer Anzeige den Zugang, nach einer Rückfrage. Die Anzeige meldet sich bei ihrer nächsten Anfrage ab und zeigt wieder einen Code. Das ist der Weg bei einem Austausch oder Verlust des Bildschirms.

## Sperre {#sperre}

Die App sperrt sich selbst, wenn an diesem PC länger niemand etwas eingibt. Offene Eingaben bleiben stehen. Die eigene PIN hebt die [Sperre](hilfe:anmeldung-app-sperren) wieder auf.

### Automatisch sperren nach {#automatisch-sperren}

Das Feld bestimmt die Zeit ohne Maus- oder Tastatureingabe bis zur Sperre. Zur Wahl stehen „Aus“ sowie 2, 5, 10, 15 und 30 Minuten. Standard sind 5 Minuten.

- Die Zeit gilt für alle Personen, die sich an diesem PC anmelden.
- Eine neue Zeit gilt sofort nach „Speichern“.
- Bei „Aus“ sperrt sich die App nicht selbst. **Strg+L** sperrt weiterhin.
- Ohne eigene PIN sperrt sich die App nicht. Sie meldet dazu nichts. Eine PIN gibt es unter [PIN festlegen](hilfe:anmeldung-pin-festlegen).
- Auch ohne Verbindung zum Server sperrt sich die App nicht und meldet nichts.
- Bei offenem Fenster zum Öffnen oder Speichern einer Datei sperrt sich die App nicht. Am Empfangsgerät meldet sie so lange auch nicht ab.
- Am [Empfangsgerät](hilfe:geraete#leerlauf) muss diese Zeit kürzer als die Leerlaufzeit sein. Sonst meldet die App dort nur ab.

## Speichern {#speichern}

Die Abschnitte „Bondrucker“, „Kartenterminal“ und „Sperre“ haben je einen eigenen Knopf **Speichern**. Er übernimmt nur die Werte seines Abschnitts. „Speichern“ beim Bondrucker übernimmt Adresse, Anschluss, „Zeichen pro Zeile“ und den Haken für automatisches Drucken. „Speichern“ beim Kartenterminal übernimmt die Wahl des Terminals. „Speichern“ bei der Sperre übernimmt die Zeit. Die Werte stehen in den Einstellungen dieses Windows-Kontos auf diesem PC, nicht bei der Person. Die Datei heißt `einstellungen.json` und liegt im Ordner `%LOCALAPPDATA%\AispaStudio`. Wer sich an diesem PC anmeldet, druckt also auf denselben Drucker. Danach steht „Gespeichert für diesen PC.“ **Speichern** ist erst nach einer Änderung bedienbar.

Anzeigen und Empfangsgerät brauchen kein „Speichern“. Sie haben eigene Knöpfe.

## Empfangsgerät {#empfangsgeraet}

Am Empfangsgerät wechselt das Team mit Name und PIN statt mit einem neuen Anmeldecode. So bleibt jede Buchung und jeder Beleg der richtigen Person zugeordnet. Alle müssen sich dafür nicht jedes Mal neu anmelden.

- Mit der PIN anmelden geht nur auf angemeldeten Empfangsgeräten. Das gilt nur für Personen, deren Zugang den Standort des Geräts umfasst.
- An jedem PC hebt die PIN außerdem die [Sperre der App](hilfe:anmeldung-app-sperren) auf.
- Jede Person legt ihre eigene PIN nach der Anmeldung fest. Das geht über das Profilbild in der Navigation.
- Die PIN hat 4 bis 6 Ziffern. Inhaber und Manager brauchen genau 6 Ziffern. Längere PINs von früher gelten weiter. Neue Inhaber und Manager mit kürzerer PIN legen eine PIN mit 6 Ziffern fest. Bis dahin gilt die alte PIN nicht mehr.
- Nach fünf falschen PINs ist die PIN 15 Minuten gesperrt.
- Am Gerät wählt jede Person bei „Wer meldet sich an?“ ihren Namen und tippt die PIN ein. Die letzte Ziffer meldet an. Wer noch keine PIN hat, meldet sich über „Anderes Konto“ wie gewohnt an.
- Die App merkt sich die Anmeldung per PIN nicht. Nach einem Neustart oder nach der Leerlaufzeit (Zeit ohne Eingabe bis zum Abmelden) wählt jede Person wieder ihren Namen.

Das Gerät als Empfangsgerät an- und abmelden dürfen nur Personen, die Zugänge verwalten: Inhaber, Manager und Standortleitung. Ist dieser PC schon Empfangsgerät, sehen alle anderen nur den Satz „Dieser PC ist Empfangsgerät … in … Nach … Minuten ohne Eingabe meldet die App ab.“

### Name des Geräts {#geraetename}

Der Name macht das Gerät erkennbar. Zum Beispiel „Empfang“ ist der Vorschlag, oder „Kassa 2“. Der Name hat 1 bis 100 Zeichen. Der Name erscheint auf der Anmeldeseite bei „Wer meldet sich an?“.

### Standort {#geraet-standort}

Das ist der Standort, an dem dieser PC steht. Am Gerät erscheinen nur Personen, deren Zugang diesen Standort umfasst und die eine PIN haben. Vorausgewählt ist der erste Standort der Liste.

### Abmelden ohne Eingabe nach {#leerlauf}

Das Feld bestimmt, wie lange die App ohne Maus- oder Tastatureingabe angemeldet bleibt. Zur Wahl stehen 2, 5, 10, 15, 30 und 60 Minuten. Standard sind 5 Minuten. 30 Sekunden vorher warnt die App. Dabei bietet die App „Weiter arbeiten“ an. Danach meldet die App ab und zeigt wieder die Auswahl der Namen. Kürzer ist sicherer, wenn der Empfang oft unbesetzt ist.

### Diesen PC als Empfangsgerät anmelden {#geraet-anmelden}

Der Knopf meldet diesen PC mit Name, Standort und Leerlaufzeit als Empfangsgerät an. Das Kennzeichen des Geräts liegt verschlüsselt auf diesem PC und gilt ein Jahr. Um Name, Standort oder Zeit zu ändern, das Gerät abmelden und neu anmelden.

„Kein Empfangsgerät mehr“ meldet den PC wieder ab. Danach meldet die PIN hier niemanden mehr an. Jede Person meldet sich wieder an: im Server-Betrieb mit Code, im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) mit Passwort.
