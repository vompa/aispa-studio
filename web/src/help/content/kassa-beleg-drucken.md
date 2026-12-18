---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Beleg drucken, Bon drucken, Beleg nochmal, Kopie, Rechnung drucken, Belege ansehen, Belegliste, Belege heute, Quittung, Bondrucker, Beleg als PDF, Beleg per Mail, Beleg schicken, A4, PDF speichern, print receipt, reprint, receipts list, receipt as PDF, email receipt
---
# Belege ansehen und drucken

Unter „Belege“ stehen die Belege eines Tages an der gewählten Kassa, zuerst die von heute. Jeden Beleg dort ansehen, erneut drucken, als PDF speichern oder dem Gast per Mail schicken.

## Schritte {#schritte}

1. In der Kassa oben **Belege** wählen. Einen anderen Tag zeigen die Pfeile neben „Belege heute“: **Tag davor** und **Tag danach**.
2. Links unter „Belege heute“ den Beleg anklicken. Die Liste zeigt Uhrzeit, Nummer, Zahlungsarten und Betrag. Der neueste Beleg steht zuerst und ist schon gewählt.
3. Rechts erscheint der Beleg so, wie er im Druck aussieht.
4. Auf **Drucken** klicken, um den Beleg auf dem Bondrucker zu drucken. Daneben steht „Beleg gedruckt.“ oder „Nicht gedruckt: …“ mit dem Grund. Ist ein [Logo hinterlegt](hilfe:stammdaten-logo-hinterlegen), steht es ganz oben auf dem gedruckten Bon. Die Anzeige am Bildschirm zeigt es nicht.
5. Darunter steht der Knopfblock für das PDF, siehe [Als PDF speichern oder per Mail senden](hilfe:kassa-beleg-drucken#pdf).

![Belege des Tages mit Storno](images/app/kassa-belege.png)

## Direkt nach dem Bezahlen {#nach-dem-bezahlen}

Nach dem Bezahlen steht der Beleg in der Mitte der Kassa. Ist der automatische Druck eingeschaltet, kommt der Beleg gleich aus dem Drucker. Sonst auf **Drucken** direkt unter dem Beleg klicken.

Ohne Bondrucker ist der Knopf grau. Daneben steht dann der Hinweis auf „Geräte“. Darunter stehen **A4 drucken**, **PDF speichern** und **Per Mail senden**. Diese drei Knöpfe brauchen keinen Bondrucker.

## Als PDF speichern oder per Mail senden {#pdf}

Unter dem Beleg steht der Knopfblock für das PDF. Das gilt nach dem Bezahlen und im Reiter „Belege“. Der Knopfblock hat vier Knöpfe, der erste ist für den Bondrucker.

![Beleg nach dem Bezahlen mit den Knöpfen Drucken, A4 drucken, PDF speichern und Per Mail senden](images/app/kassa-beleg-als-pdf.png)

- **Drucken** druckt auf dem Bondrucker, wie bisher.
- **A4 drucken** öffnet das Druckfenster von Windows für den Beleg als A4-Seite.
- **PDF speichern** speichert den Beleg als A4-Datei `Beleg-<Kassa>-<Nummer>.pdf`.
- Der Pfeil neben **PDF speichern** bietet **PDF im Bon-Format speichern**. Das speichert denselben Inhalt 80 mm schmal wie einen Bon.
- **Per Mail senden** schickt das PDF dem Gast. Die Adresse steht schon aus der Kundenkarte im Feld. Der Betreff lautet „Ihr Beleg Nr. … von <Spa>“.
- Nach dem Senden steht unter dem Beleg „Per Mail gesendet an … am … von …“.

Das PDF zeigt den Belegkopf und jede Position (eine Zeile der Rechnung). Dazu zeigt es Summe, Steuerzeile, Zahlung mit Rückgeld und den QR-Code „Signierter Belegcode (RKSV)“. Die RKSV ist die Vorschrift für Registrierkassen in Österreich.

Ein Nachdruck aus dem Reiter „Belege“ trägt den Vermerk „Kopie“. Ein Stornobeleg trägt den Titel „Stornobeleg Nr. …“ mit dem Grund und negativen Beträgen. Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt. Hat der Beleg einen Empfänger, ist das PDF eine Rechnung: [Rechnung mit Empfänger](hilfe:kassa-rechnung-mit-empfaenger#pdf).

Die Knöpfe sehen nur Personen, die Belege ansehen dürfen. Therapeut:innen ohne dieses Recht sehen weder die Belege noch ihre PDFs. Wie Speichern, Drucken und Senden im Einzelnen arbeiten: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Gut zu wissen {#hinweise}

- Ohne Bondrucker ist **Drucken** grau. Dann steht dort „Kein Bondrucker eingerichtet (unter „Geräte“).“ Einrichten: [Bondrucker einrichten](hilfe:geraete-bondrucker-einrichten).
- **A4 drucken**, **PDF speichern** und **Per Mail senden** gehen auch ohne Bondrucker.
- Die Marke „Stornobeleg“ zeigt einen Stornobeleg. Die Marke „storniert“ zeigt einen Beleg, zu dem es einen Stornobeleg gibt.
- Die Liste zeigt einen Tag und nur die gewählte Kassa. Für andere Kassen die Kassa in der Auswahl wechseln.
- Beim nächsten Öffnen von „Belege“ steht wieder heute da.
- Das Datenerfassungsprotokoll (DEP) ist die vorgeschriebene Liste aller Belege der Kassa. Die Leitung lädt das DEP in der Windows-App unter **Verwaltung** › **Zahlen** › **Berichte** › **Pflichtberichte** herunter.
- Bekommt ein Beleg einen Empfänger, druckt er danach als Rechnung: [Rechnung mit Empfänger](hilfe:kassa-rechnung-mit-empfaenger).
