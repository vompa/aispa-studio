---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
---
# Kassa

Hier stehen die Rabattgrenze, der Barzahlungsrabatt und die Sperre nach dem Kassieren. Der Ort in der Windows-App ist **Verwaltung** › **Kassa & Geld** › **Kassa**.

Die Einstellungen gelten für alle Kassen und Standorte des Spas. Ändern darf diese Einstellungen, wer die Firmendaten pflegen darf. Der Abschnitt „Fremde Gutscheine“ ist unter [Fremde Gutscheine](hilfe:kassa-fremdgutscheine) beschrieben. Kassen und Signatureinrichtungen stehen unter [Kassen](hilfe:kassa-einrichten). Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg. Die Signatureinrichtung erzeugt die Signatur für jeden Beleg.

![Kassa-Einstellungen in der Windows-App](images/app/verwaltung-kassa.png)

## Rabatte {#rabatte}

Hier gibt es zwei Einstellungen: bis wohin jede Person Rabatt geben darf, und ob Barzahlung günstiger ist.

### Rabatt ohne Freigabe bis (%) {#rabattgrenze}

Legt fest, bis zu welchem Prozentsatz jede Person Rabatt geben darf. Die Grenze gilt an der Kassa und in der Kundenkartei. Standard sind 20 %.

- Rabatt an einer Position (eine Zeile der Rechnung) in Prozent oder als Betrag eingeben. AISPA Studio rechnet einen Betrag in Prozent der Position um. Der Beleg nennt immer den Prozentsatz, zum Beispiel „Rabatt 12,7 %“.
- Inhaber, Manager und Standortleitung geben auch über der Grenze Rabatt, ohne Freigabe. Gibt eine andere angemeldete Person Rabatt über der Grenze, braucht sie eine Freigabe. Dafür blendet die Windows-App „Freigabe durch“ ein.
- In „Freigabe durch“ wählt die Leitung ihren Namen und tippt ihre PIN ein. Niemand meldet sich dafür ab oder an. AISPA Studio speichert, wer freigegeben hat.
- Freigeben kann nur, wer eine PIN hat. Die PIN legt jede Person über ihr Profilbild fest („PIN festlegen“). Nach fünf falschen PINs ist die PIN 15 Minuten gesperrt.
- Die Grenze gilt auch für den dauerhaften Rabatt in der Kundenkartei.

### Barzahlungsrabatt (%) {#barzahlungsrabatt}

Der Barzahlungsrabatt ist ein Rabatt für Gäste, die den ganzen Beleg bar bezahlen. Erlaubt sind 0 bis 10 %. Standard ist 0: Damit ist der Rabatt ausgeschaltet.

- Ist der Barzahlungsrabatt eingeschaltet, zeigt die offene Rechnung zum Beispiel „bar 4,16 € günstiger (3 % Barzahlungsrabatt)“. AISPA Studio rechnet das Rückgeld mit dem verminderten Betrag.
- Auf dem Beleg steht der Rabatt als eigene Zeile „Barzahlungsrabatt 3 %“. Bei mehreren Steuersätzen steht je Steuersatz eine eigene Rabattzeile.
- AISPA Studio rechnet die Umsatzsteuer vom verminderten Betrag. Signatur, Tagesabschluss und Buchhaltungsexport berücksichtigen den Rabatt von selbst.
- Verkaufte Gutscheine bleiben beim vollen Wert.
- Zahlt der Gast auch nur teilweise mit Karte, Überweisung oder Gutschein, gibt es keinen Barzahlungsrabatt.
- Der Stornobeleg enthält auch die Rabattzeile, mit umgekehrtem Vorzeichen. Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt.

## Sperre {#sperre}

Die [Sperre](hilfe:anmeldung-app-sperren) verdeckt die App, ohne sie abzumelden.

### Nach dem Kassieren sperren {#nach-dem-kassieren-sperren}

Der Haken sperrt die App am [Empfangsgerät](hilfe:geraete#empfangsgeraet) nach jedem Kassieren. Standard ist an.

- Rückgeld und Beleg bleiben nach dem Bezahlen stehen. Drucken, PDF und Mail gehen wie immer.
- Die App sperrt sich beim nächsten Schritt: Jemand schließt den Beleg, beginnt die nächste Rechnung oder öffnet einen anderen Bereich.
- Ohne nächsten Schritt sperrt sie sich 30 Sekunden nach der letzten Eingabe.
- Die nächste Rechnung ist nach dem Entsperren da.
- Beim Scannen kommt nur der erste Artikel auf die nächste Rechnung. Die weiteren nach dem Entsperren scannen.
- Ein Storno des bezahlten Belegs sperrt nicht sofort. Der Stornobeleg bleibt bis zum nächsten Schritt sichtbar.
- Ohne eigene PIN sperrt sich die App nicht. Sie meldet dazu nichts. Eine PIN gibt es unter [PIN festlegen](hilfe:anmeldung-pin-festlegen).
- Nach einem Ersatzbeleg sperrt sich die App nicht. Ein Ersatzbeleg entsteht beim Kassieren ohne Verbindung.
- An PCs, die kein Empfangsgerät sind, ändert der Haken nichts.
- Ein Empfangsgerät übernimmt eine Änderung von einem anderen PC bei der nächsten Anmeldung.
