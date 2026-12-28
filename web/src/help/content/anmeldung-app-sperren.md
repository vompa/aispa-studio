---
art: ablauf
bereich: Anmeldung
oberflaeche: windows-app
rollen: rezeption, therapeut, leitung, inhaber, manager
seite: anmeldung
stichwoerter: App sperren, Sperrbild, gesperrt, entsperren, Strg+L, kurz weg, Pause, Bildschirm sperren, PIN, PIN vergessen, andere Person, lock, unlock, lock screen
---
# App sperren und entsperren

Die Sperre verdeckt die App, ohne sie abzumelden. Offene Eingaben bleiben stehen.

## Sperren {#sperren}

1. **Strg+L** drücken.

Anderer Weg: in der Navigation auf den Schloss-Knopf **Sperren** klicken.

Anderer Weg: auf das Profilbild (die Initialen) klicken, dann auf **Sperren**.

- In einem kleinen Fenster mit großer Schrift fehlt der Schloss-Knopf.
- Mit einer PIN sperrt sich die App auch selbst. Standard sind 5 Minuten ohne Eingabe. Die Zeit steht unter [Geräte](hilfe:geraete#sperre).
- Am Empfangsgerät sperrt sich die App mit einer PIN auch [nach dem Kassieren](hilfe:kassa#nach-dem-kassieren-sperren).
- Das Sperrbild zeigt Uhrzeit, Datum, Namen und „Gesperrt“.
- Die App schließt offene Menüs und ein offenes Druckfenster.

![Sperrbild mit Uhrzeit, Datum, Name und dem Wort Gesperrt](images/app/sperre-bild.png)

## Entsperren {#entsperren}

1. **Enter** drücken oder auf das Sperrbild klicken.
2. Die eigene PIN eintippen. Die letzte Ziffer entsperrt.

- Auch die Leertaste oder eine Ziffer zeigt die PIN-Abfrage.
- Hat sich die App selbst gesperrt, wirken Tasten erst nach 2 Sekunden ohne Taste. Ein Klick wirkt sofort.

![PIN-Abfrage der Sperre mit Name, PIN-Feld und Abmelden](images/app/sperre-pin.png)
- Eine getippte Ziffer ist schon die erste Ziffer der PIN.
- Eine PIN von früher mit **Enter** bestätigen.
- **Esc** leert zuerst das Feld und geht dann einen Schritt zurück.
- Dauert die Prüfung länger, steht „PIN wird geprüft …“ da. So lange nimmt das Feld nichts an.
- Seitenleisten, Dialoge und Eingaben sind danach unverändert da.
- **Abmelden** steht in der PIN-Abfrage.
- Fehlt die PIN, hilft **PIN vergessen?**. Den Weg beschreibt der Abschnitt „PIN vergessen“.
- Nach fünf falschen Eingaben ist die PIN 15 Minuten gesperrt. Am Feld stehen die restlichen Minuten.
- Eine neue PIN hebt die Sperrzeit auf. Danach am Feld auf **Noch einmal versuchen** klicken.

## PIN vergessen {#pin-vergessen}

Eine neue PIN braucht eine Anmeldung ohne PIN. Die alte PIN ist dafür nicht nötig.

1. In der PIN-Abfrage auf **PIN vergessen?** klicken. Der Weg klappt in der Karte auf.
2. Auf **Abmelden** klicken.
3. Mit Passkey oder Code neu anmelden.
4. Eine neue PIN festlegen: [PIN festlegen](hilfe:anmeldung-pin-festlegen).

- Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) geht die Anmeldung mit Benutzername und Passwort.
- **Esc** klappt den Hinweis wieder zu. Getippte Ziffern bleiben stehen.
- Gilt die PIN nicht mehr, steht am Feld „Diese PIN gilt nicht mehr.“ Der Hinweis klappt dann von selbst auf.
- Das betrifft Inhaber und Manager mit einer PIN unter 6 Ziffern, etwa nach einer Beförderung.
- Läuft das Abmelden schon, nehmen die PIN-Felder nichts an.
- Der Hinweis führt nicht an der PIN vorbei. Die App bleibt gesperrt, bis die PIN stimmt oder die Person abgemeldet ist.

## Ohne eigene PIN {#ohne-pin}

Ohne PIN bietet die App zuerst an, eine PIN festzulegen.

1. Im Dialog „Zum Sperren brauchen Sie eine PIN“ die PIN eintippen.
2. Die PIN im Feld „PIN wiederholen“ noch einmal eintippen.
3. Auf **PIN festlegen und sperren** klicken. Die App ist danach gesperrt.

**Abbrechen** schließt den Dialog. Die App bleibt dann offen. Die Regeln stehen unter [PIN festlegen](hilfe:anmeldung-pin-festlegen#regeln).

## Am Empfangsgerät: andere Person {#andere-person}

Am Empfangsgerät kann eine andere Person die gesperrte App übernehmen.

1. In der PIN-Abfrage auf **Andere Person** klicken.
2. Den eigenen Namen wählen. Ein Buchstabe springt zum nächsten Namen mit diesem Anfang, **Enter** wählt ihn.
3. Die eigene PIN eintippen.

- Die gesperrte Person steht zuerst da, mit dem Zusatz „Gesperrt“. Ein Klick darauf führt zu deren PIN-Abfrage zurück.
- Offene Eingaben der gesperrten Person gehen beim Wechsel verloren.
- Die App fragt vorher nicht nach.
- Vorgemerkte Änderungen der gesperrten Person sendet die App zuerst, wenn möglich.
- **Zurück zu …** mit dem Namen der gesperrten Person führt auch zu ihrer PIN-Abfrage.
- Fehlen die Personen wegen eines Fehlers, auf **Noch einmal versuchen** klicken.
- **PIN vergessen?** steht auch in der PIN-Abfrage der anderen Person. **Abmelden** meldet dort die gesperrte Person ab.

## Gut zu wissen {#hinweise}

- Die Sperre ersetzt nicht die Sperre von Windows.
- Die App bleibt auch nach einem Neustart gesperrt. Das gilt, solange die Person angemeldet ist.
- Startet die gesperrte App ohne Verbindung, bleibt sie gesperrt. Auf dem Sperrbild steht dann „Entsperren braucht die Verbindung zum Server.“
- Am Empfangsgerät meldet die App weiterhin nach der Leerlaufzeit ab. Das gilt auch gesperrt. Die Leerlaufzeit ist die Zeit ohne Eingabe bis zum Abmelden.
- Ohne Verbindung sperrt die App nicht. Der Server prüft die PIN. Nach **Strg+L** steht dann da „Nicht gesperrt: Sperren braucht die Verbindung zum Server“.
- Ist noch keine PIN da und ein Dialog offen, zuerst den Dialog beantworten.
- Außerhalb des Empfangsgeräts meldet die PIN niemanden an. Sie hebt nur die Sperre auf.
- Mehr dazu: [Abmelden oder Person wechseln](hilfe:anmeldung-abmelden).
