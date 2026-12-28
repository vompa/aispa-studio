---
art: ablauf
bereich: Geräte
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: geraete
stichwoerter: Kartenterminal einrichten, Terminal verbinden, Bankomat anschließen, ZVT, OPI, Worldline, Hobex, Zahlungsterminal, Kartengerät, card terminal setup, payment terminal, connect terminal
---
# Kartenterminal einrichten

Die Kassa steuert ein Kartenterminal im Netz (ZVT oder OPI) selbst an. Sie schickt den Betrag, und das Ergebnis kommt automatisch zurück.

Das Terminal einmal für das Spa anlegen und an genau einem PC wählen. Das ist der PC, neben dem das Terminal steht.

## Terminal anlegen (Leitung) {#anlegen}

Das dürfen nur Inhaber, Manager und Standortleitung.

1. In der Navigation **Geräte** öffnen.
2. Unter „Kartenterminal“ bei „Neues Terminal im Netz“ den Namen eintragen, zum Beispiel „Empfang“.
3. Den Standort und das Protokoll wählen: ZVT (Deutschland, Österreich, meist Port 20007) oder OPI (zum Beispiel Worldline, Schweiz, meist Port 20002). Welches Protokoll gilt, sagt der Zahlungsdienstleister. ZVT und OPI sind Sprachen, in denen die Kassa mit dem Terminal spricht.
4. Die Adresse eintragen, zum Beispiel `192.168.1.50:20007`.
5. Auf **Terminal anlegen** klicken. Das neue Terminal ist oben gleich gewählt.
6. Im Abschnitt „Kartenterminal“ auf **Speichern** klicken. Erst dann steuert dieser PC das Terminal an.

## Terminal an diesem PC wählen {#waehlen}

Ist das Terminal schon angelegt:

1. An dem PC, neben dem das Terminal steht, **Geräte** öffnen.
2. Unter „Kartenterminal“ das Terminal in der Auswahl wählen.
3. Im Abschnitt „Kartenterminal“ auf **Speichern** klicken. Unter der Auswahl steht dann, was das Terminal meldet, zum Beispiel „Wartet auf Zahlungen.“

![Geräte mit gewähltem Kartenterminal](images/app/geraete.png)

## Gut zu wissen {#hinweise}

- Das Terminal nur an **einem** PC wählen. Kassen an anderen PCs desselben Standorts zahlen trotzdem damit.
- Die Aufträge dieser Kassen laufen über AISPA Studio an diesen PC. Die App muss an diesem PC dafür offen sein.
- An allen anderen PCs bleibt „Keines (Karte am eigenständigen Gerät oder anderer PC)“ gewählt.
- Ein gelber Hinweis heißt: Die Verbindung brach mitten in einer Zahlung ab. Am Terminal oder auf dem Terminal-Beleg nachsehen, ob die Karte belastet ist.
- **Gewähltes Terminal entfernen** legt das Terminal still. Das darf nur die Leitung. Bisherige Zahlungen bleiben.
- Bezahlen am Terminal: [Bezahlen](hilfe:kassa-bezahlen#kartenterminal). Alle Felder: [Kartenterminal](hilfe:geraete#kartenterminal).
