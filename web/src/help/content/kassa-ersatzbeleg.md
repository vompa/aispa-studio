---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Ersatzbeleg, ohne Verbindung, offline, Netzausfall, Ausfall, Internet weg, Server nicht erreichbar, Nacherfassung, nacherfassen, Zweitschrift, Notbetrieb, outage, substitute receipt
---
# Ohne Verbindung kassieren: Ersatzbeleg

Auch ohne Verbindung der App geht das Kassieren weiter. Der Gast bekommt dann einen Ersatzbeleg.

Sobald die Verbindung wieder da ist, erstellt die Kassa daraus von selbst den signierten Beleg. Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg.

Das gilt für den Betrieb mit Server oder Haupt-PC (der PC im Spa mit den Daten). Im Einzelplatz liegt die Kassa auf demselben PC. Dort gibt es keinen Ersatzbeleg.

## Kassieren {#kassieren}

1. In der Kassa den Termin oder den Eintritt unter „Heute abzurechnen“ wählen.
   Anderer Weg: Im Kalender am Termin **Kassieren** wählen.
   Artikel kommen wie gewohnt dazu.
2. Unter „Bezahlen“ steht der Hinweis „Ersatzbeleg“.
3. Den Betrag bei **Bar gegeben** oder **Karte** eintragen. Mit Karte am eigenständigen Kartengerät kassieren.
4. Auf **Bezahlen und Beleg erstellen** klicken.

![Kassa ohne Verbindung mit dem Hinweis „Ersatzbeleg“](images/app/kassa-ersatzbeleg-bezahlen.png)

Die Kassa zeigt den Ersatzbeleg mit eigener Nummer, zum Beispiel „Ersatzbeleg E-WIEN-1-20261019-114000-26“. Der Ersatzbeleg trägt den Vermerk „Ersatzbeleg, der signierte Beleg folgt“. Mit **Drucken** kommt er aus dem Bondrucker. Ein hinterlegtes [Logo](hilfe:stammdaten-logo-hinterlegen) steht nur darauf, wenn die Kassa den Server erreicht. Ohne Verbindung druckt er ohne Logo.

![Ersatzbeleg nach dem Bezahlen ohne Verbindung](images/app/kassa-ersatzbeleg.png)

- Nach der Rückfrage „Einchecken und kassieren?“ checkt AISPA Studio einen noch nicht eingecheckten Termin ein. AISPA Studio merkt das Einchecken vor. Beim Hinweis „Ersatzbeleg“ steht dann „Einchecken vorgemerkt“.
- Nach dem Ersatzbeleg steht der bezahlte Termin oder Eintritt sofort unter „Erledigt“.
- Trinkgeld wie sonst bei **Trinkgeld** eintragen.
- Mit Bondrucker kommt nach jedem Ersatzbeleg eine **Zweitschrift** mit der ersten Zeile „ZWEITSCHRIFT – in der Kassa aufbewahren“. Das gilt auch ohne „automatisch drucken“. Die Zweitschrift in der Kassa aufbewahren. Wie lange, sagt die Steuerberatung. Sie bleibt, auch wenn der PC ausfällt oder getauscht wird.
- Steht nach dem Druck „Nicht gedruckt: …“, Nummer und Summe von Hand notieren.
- Ohne Bondrucker steht „Kein Bondrucker: Nummer und Summe des Ersatzbelegs von Hand notieren und aufbewahren.“ Dann Nummer und Summe auf Papier notieren.
- Ein Eintritt (Sauna, Ruheraum) kommt mit Personenzahl auf den Ersatzbeleg. Der Preis kommt aus der zuletzt geladenen Liste „Heute abzurechnen“.
- Kennt die Kassa den Preis nicht, steht „Der Preis dieses Eintritts ist ohne Verbindung nicht bekannt.“ Das passiert zum Beispiel bei einem erst ohne Verbindung gebuchten Eintritt. Dann den Betrag notieren und mit Verbindung kassieren.
- Eine bezahlte Anzahlung zieht der Ersatzbeleg in einer eigenen Zeile ab. Die App lädt dafür die Anzahlungen für heute und die nächsten sechs Tage voraus.
- Steht beim Hinweis „Ob für den Termin eine Anzahlung bezahlt ist, ist ohne Verbindung nicht bekannt“, kennt die App den Termin nicht. Den Gast fragen und den Beleg der Anzahlung zeigen lassen. Liegt eine Anzahlung vor, den Termin erst mit Verbindung kassieren.
- Der Ersatzbeleg nennt Beträge inklusive Umsatzsteuer. Steuersatz, Belegnummer und Signatur stehen erst auf dem signierten Beleg.

## Die Verbindung kommt vor dem Bezahlen zurück {#wieder-verbunden}

Ist die Rechnung noch offen, übernimmt die Kassa sie von selbst. Das dauert höchstens eine halbe Minute. Unter „Bezahlen“ steht dann „Verbindung wieder da“. Beim Bezahlen entsteht gleich der signierte Beleg.

- Eingetragene Beträge bei Bar und Karte und das Trinkgeld bleiben stehen.
- Der Rabatt des Gasts gilt jetzt. Auch eine inzwischen bezahlte Anzahlung zählt. Ändert sich dadurch der offene Betrag, nennt der Hinweis beide Beträge. Dann den Betrag vor dem Bezahlen prüfen.
- Wer sofort auf **Bezahlen und Beleg erstellen** klickt, löst zuerst die Übernahme aus. Danach noch einmal klicken.
- Lehnt die Kassa die Rechnung ab, steht der Grund oben. Die betroffene Position entfernen oder die Rechnung verwerfen.

## Was ohne Verbindung nicht geht {#geht-nicht}

- Gutscheine verkaufen oder einlösen, Pakete und Rabatte.
- Eine neue Anzahlung kassieren.
- Das angebundene Kartenterminal und die Sofortüberweisung.
- Rechnung parken, Beleg stornieren, Rechnung mit Empfänger, Tagesabschluss.
- Der Barzahlungsrabatt und der Rabatt aus der Kundenkartei gelten ohne Verbindung nicht. Auch die Nacherfassung zieht sie nicht ab.

## Offene Ersatzbelege ansehen und noch einmal drucken {#liste}

Unter **Belege** steht über den Belegen des Tages die Liste „Ersatzbelege, noch nicht nacherfasst“. Die Liste zeigt Nummer, Zeit, Betrag und Stand.

1. In der Kassa **Belege** wählen.
2. Einen Ersatzbeleg in der Liste anklicken. Er erscheint dann rechts.
3. Auf **Drucken** klicken, um ihn noch einmal zu drucken.

![Liste der offenen Ersatzbelege unter „Belege“](images/app/kassa-ersatzbelege.png)

- Der Stand ist „wartet auf Nacherfassung“ oder „nicht übernommen: …“ mit dem Grund der Kassa.
- Die Liste zeigt die Ersatzbelege dieses Geräts. Ist sie leer, ist alles nacherfasst.
- Ein nacherfasster Ersatzbeleg verschwindet aus der Liste. Der signierte Beleg steht dann bei den Belegen seines Tages.

## Nacherfassung {#nacherfassung}

Die App prüft die Verbindung von selbst. Ist die Verbindung wieder da, sendet die App jeden Ersatzbeleg einzeln an die Kassa. Dort entsteht ein gewöhnlicher signierter Beleg mit dem Vermerk „Nacherfassung zu Ersatzbeleg … vom …“. Er steht unter **Belege**.

- Der Ersatzbeleg bleibt verschlüsselt auf diesem Gerät, bis er nacherfasst ist. Er bleibt auch nach Abmelden und Neustart erhalten.
- Geht der PC vorher verloren oder wird neu aufgesetzt, kennt die Kassa ihn nicht. Dann den Umsatz anhand der Zweitschrift an der Kassa von Hand nacherfassen.
- Die Kassa bucht denselben Ersatzbeleg nie zweimal.
- Ein Ersatzbeleg geht erst hinaus, wenn die Person angemeldet ist, die ihn ausgegeben hat. In der Liste steht sonst „wartet auf Anmeldung von …“.
- Mit **Unter meinem Namen senden** im Hinweis oben geht er sofort hinaus. Er gilt dann als vom eigenen Namen kassiert.
- Der Gast kann den signierten Beleg später bekommen: unter **Belege** öffnen und drucken oder per Mail senden.

## Wenn die Kassa einen Ersatzbeleg nicht übernimmt {#abgelehnt}

Stimmt etwas nicht überein, bucht die Kassa nichts. Die App zeigt dann oben „Beim Abgleich nicht übernommen“ mit dem Ersatzbeleg und dem Grund. Das Geld ist schon kassiert. Deshalb gibt es für den Eintrag kein Abhaken.

1. Den Grund lesen, zum Beispiel „Dieser Termin steht schon auf einer Rechnung.“ oder „Der Ersatzbeleg … nennt 89,00 €, an der Kassa ergeben die Positionen 79,00 €“.
2. Die Ursache an der Kassa klären, zum Beispiel eine doppelt angelegte Rechnung verwerfen.
3. Auf **Erneut senden** klicken, oben im Hinweis oder in der Liste unter **Belege**.

- Häufiger Grund: Jemand hat den Termin an einem anderen Gerät schon kassiert.
- Häufiger Grund: Jemand hat den Preis inzwischen geändert.
- Häufiger Grund: Die App kannte eine Anzahlung nicht. Sie kam zum Beispiel erst kurz vor dem Ausfall dazu.
- Ist der Grund nicht zu beheben, den Umsatz an der Kassa von Hand nacherfassen. Den Ersatzbeleg dann aufbewahren. Dazu die Steuerberatung fragen.

## Länger ohne Verbindung {#laenger}

- Fällt die Registrierkasse mehr als 48 Stunden aus, ist in Österreich eine Meldung Pflicht. Die Meldung geht ohne unnötigen Aufschub über FinanzOnline, im Allgemeinen längstens binnen einer Woche. Auch das Ende des Ausfalls melden.
- Die App weist auf die Meldung hin. Ist der älteste Ersatzbeleg über 48 Stunden nicht nacherfasst, zeigt der Hinweis „Keine Verbindung“ zusätzlich „Der älteste Ersatzbeleg ist vom … und seit mehr als 48 Stunden nicht nacherfasst“.
- Mit Verbindung steht derselbe Satz unter „Beim Abgleich nicht übernommen“. Das gilt, solange ein abgelehnter Ersatzbeleg so lange wartet.
- Nach der Nacherfassung zeigt die Kassa eine Woche lang „Die Kassa war länger als 48 Stunden nicht erreichbar“. Dabei stehen Beginn und Ende des Ausfalls. Diese beiden Zeitpunkte sind für die Meldung nötig.
- Die gedruckten Ersatzbelege aufbewahren, bis die Nacherfassung abgeschlossen ist.
- Siehe auch [Arbeiten ohne Verbindung](hilfe:kalender-offline) und [Bezahlen](hilfe:kassa-bezahlen).
