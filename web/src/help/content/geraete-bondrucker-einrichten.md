---
art: ablauf
bereich: Geräte
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: geraete
stichwoerter: Bondrucker einrichten, Drucker anschließen, Belegdrucker, Epson, Star, Bixolon, ESC/POS, Anschluss, ePOS, Secure Printing, HTTPS, Probedruck, druckt nicht, Drucker IP, automatisch drucken, receipt printer setup, test print
---
# Bondrucker einrichten

Einen Bondrucker im Netz (ESC/POS, zum Beispiel Epson, Star, Bixolon) an jedem PC einzeln eintragen. Einen Windows-Druckertreiber braucht es nicht.

## Schritte {#schritte}

1. In der Navigation **Geräte** öffnen.
2. Unter „Bondrucker“ bei „Adresse“ die IP-Adresse (die Adresse eines Geräts im Netz) des Druckers eintragen, zum Beispiel `192.168.1.60`. Port 9100 gilt ohne Angabe.
3. Bei „Anschluss“ den Weg wählen: „Netzwerk (Standard)“ für die meisten Drucker, „Epson ePOS (verschlüsselt)“ für Epson-Drucker mit „Secure Printing“. Das sind in der EU alle neuen Epson-Drucker ab 2025.
4. Bei „Zeichen pro Zeile“ die Breite wählen: 42 oder 48 Zeichen für 80-mm-Papier, 32 Zeichen für 58-mm-Papier.
5. Den Haken „Nach dem Kassieren und Stornieren automatisch drucken“ setzen oder entfernen.
6. Auf **Probedruck** klicken. Daneben steht „Probedruck geschickt.“ oder der Grund, warum es nicht ging.
7. Im Abschnitt „Bondrucker“ auf **Speichern** klicken. Daneben erscheint „Gespeichert für diesen PC.“

![Geräte mit eingetragenem Bondrucker](images/app/geraete.png)

## Wenn nichts gedruckt wird {#probleme}

- „Bondrucker unter … nicht erreichbar.“: Prüfen, ob der Drucker eingeschaltet und im selben Netz ist. Prüfen, ob die Adresse stimmt. Die Adresse steht meist auf dem Selbsttest-Ausdruck des Druckers.
- Ein Epson-Drucker druckt über „Netzwerk (Standard)“ gar nichts und reagiert danach nicht mehr: Den Drucker aus- und wieder einschalten. Dann „Epson ePOS (verschlüsselt)“ wählen.
- „Der Bondrucker unter … antwortet nicht.“: Papier und Deckel prüfen. Den Drucker aus- und wieder einschalten. Warten, bis der Startzettel gedruckt ist.
- „Der Deckel des Bondruckers ist offen.“ oder „Der Bondrucker hat kein Papier.“: Den Deckel schließen oder eine neue Rolle einlegen. Dann erneut drucken.
- „Unter … antwortet ein anderer Bondrucker als bisher.“: Der PC merkt sich einen Epson-Drucker beim ersten Druck. Nach einem Tausch oder Zurücksetzen startet die Leitung einen **Probedruck**. Danach klickt sie auf **Diesem Drucker vertrauen**. Wurde am Drucker nichts geändert, die IT-Betreuung fragen.
- „Der Bondrucker hat nicht gedruckt (Code …)“: Den Code an die IT-Betreuung geben.
- „Der Bondrucker unter … hat nicht rechtzeitig geantwortet.“: Vor dem erneuten Drucken am Drucker nachsehen, ob der Bon gedruckt ist.
- „Die Adresse „…“ des Bondruckers ist ungültig.“: Nur die IP-Adresse oder den Namen eintragen, ohne „https://“.
- Der Beleg bricht mitten in der Zeile um: 42 statt 48 Zeichen wählen.
- In der Kassa steht „Kein Bondrucker eingerichtet (unter „Geräte“).“: Die Adresse eintragen. Dann im Abschnitt „Bondrucker“ auf **Speichern** klicken.

## Gut zu wissen {#hinweise}

- Die Einstellung gilt für diesen PC und jede Person, die sich hier anmeldet.
- Ein hinterlegtes [Logo](hilfe:stammdaten-logo-hinterlegen) druckt der Bon ganz oben. Die Breite folgt der Papierbreite, die unter „Geräte“ für diesen PC gewählt ist. Auch der Probedruck zeigt es oben. Ohne Verbindung zum Server druckt der Probedruck ohne Logo.
- Den Drucker nur in einem eigenen Netz für die Kassa betreiben, nicht im Gäste-WLAN.
- Einzelheiten zu allen Feldern: [Bondrucker](hilfe:geraete#bondrucker).
- Belege nachträglich drucken: [Belege ansehen und drucken](hilfe:kassa-beleg-drucken).
