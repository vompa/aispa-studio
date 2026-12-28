---
art: ablauf
aufbau: schritte
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Termin kassieren, Behandlung abrechnen, abkassieren, Gast zahlt, Rechnung erstellen, Termin bezahlen, auschecken, Kassieren-Knopf, Taste K, checkout, bill appointment, pay treatment
---
# Termin an der Kassa abrechnen

Ein Termin kommt mit Behandlung und Preis auf die Rechnung. Er kommt direkt aus dem Kalender oder aus der Liste „Heute abzurechnen“ in der Kassa.

## Voraussetzungen {#voraussetzungen}

- Rezeption, Standortleitung, Manager oder Inhaber.
- Ohne Verbindung geht Kassieren nicht.
- Der Termin ist eingecheckt oder erledigt. Sonst fehlt **Kassieren** im Kalender, siehe [Status setzen](hilfe:kalender-status-setzen#einchecken).
- AISPA Studio nimmt einen nur gebuchten Termin nicht auf die Rechnung. Die Meldung lautet dann „Der Gast ist noch nicht eingecheckt. Zuerst im Kalender einchecken.“ Aus der Liste „Heute abzurechnen“ fragt die Kassa stattdessen **Einchecken und kassieren?**.
- Gehört der Termin zu einem anderen Standort, wählt AISPA Studio die Kassa dieses Standorts. Das gilt nur, wenn es dort eine Kassa gibt.

## Schritte {#schritte}

### 1. Termin anklicken

Im Kalender den Termin anklicken.

![Kalender mit markiertem Termin von Markus Steiner](images/app/termin-kassieren-1.png)

### 2. Kassieren wählen

Auf **Kassieren** klicken.

Anderer Weg: Den Termin mit der rechten Maustaste anklicken und **Kassieren** wählen.

Anderer Weg: Den Termin mit der Tastatur markieren und mit der Taste **K** kassieren.

![Terminfenster mit markiertem Knopf Kassieren](images/app/termin-kassieren-2.png)

### 3. Rechnung prüfen

Die App wechselt zur Kassa, immer auf den Reiter **Kassieren**. Das gilt auch, wenn zuletzt „Belege“ offen war.

Die App legt eine Rechnung für den Gast an, mit dem Termin als erster Position (eine Zeile der Rechnung). Falls nötig, weitere Positionen ergänzen. Ein Beispiel: ein Produkt oder [ein Rabatt](hilfe:kassa-rabatt-geben).

![Kassa mit markierter offener Rechnung des Gastes](images/app/termin-kassieren-3.png)

### 4. Bezahlen

Die Beträge der Zahlungsarten eintragen und auf **Bezahlen und Beleg erstellen** klicken. Mehr dazu unter [Bezahlen](hilfe:kassa-bezahlen).

![Kassa mit markiertem Knopf Bezahlen und Beleg erstellen](images/app/termin-kassieren-4.png)

## Was danach {#was-danach}

AISPA Studio gibt dem Beleg eine Signatur (der vorgeschriebene Prüfcode auf jedem Beleg). AISPA Studio speichert den Beleg im Kassenjournal.

Der Termin bleibt im Kalender. Kassieren ändert seinen Status nicht. Mehr zum Weg aus dem Kalender steht unter [Kassieren im Kalender](hilfe:kalender-kassieren).

Am Ende des Tages folgt der [Tagesabschluss](hilfe:kassa-tagesabschluss).

## Wenn etwas schiefgeht {#wenn-etwas-schiefgeht}

- Ein Termin kann nur auf einer Rechnung stehen. Sonst kommt „Dieser Termin steht schon auf einer Rechnung.“
- Eine falsche Position entfernt das × rechts daneben.
- **Verwerfen** löscht die ganze Rechnung, solange nichts darauf bezahlt ist. Die Termine stehen danach wieder unter „Heute abzurechnen“.
- Ein bezahlter Beleg mit Fehler: den Beleg [stornieren](hilfe:kassa-beleg-stornieren).
- **Ohne Verbindung** gibt die Kassa einen [Ersatzbeleg](hilfe:kassa-ersatzbeleg) aus. Der signierte Beleg entsteht, sobald die Verbindung wieder da ist.
- Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) und ohne lokalen Stand steht stattdessen „Kassieren braucht eine Verbindung. Verbindung prüfen und erneut versuchen.“



## Aus „Heute abzurechnen“ {#heute-abzurechnen}

1. In der Navigation **Kassa** öffnen. Oben ist **Kassieren** gewählt. Der Cursor steht im Suchfeld „Gast, Code oder Artikel“.
2. Unter „Wartet auf Abrechnung“ den Termin anklicken.
   Anderer Weg: Den Namen des Gastes tippen, mit **Pfeil nach unten** die Zeile wählen und **Enter** drücken.
3. Der Termin steht nun auf der offenen Rechnung. Die Rechnung steht an der Stelle der Liste. Darüber steht die Zeile „Heute abzurechnen“ mit der Zahl der Wartenden.
4. Für einen weiteren Termin auf derselben Rechnung **Liste zeigen** wählen und den Termin anklicken.
   Anderer Weg: Den Namen tippen, **Pfeil nach unten** und **Enter** drücken.
5. [Bezahlen](hilfe:kassa-bezahlen).

![Kassa mit der Liste Heute abzurechnen](images/app/kassa-heute-abzurechnen.png)

- „Wartet auf Abrechnung“ zeigt die fertigen Termine, die noch auf keiner Rechnung stehen. Dazu steht „fertig seit …“.
- „Später heute“ zeigt die übrigen Termine und Eintritte des Tages an diesem Standort. Dazu gehören auch solche, die noch nicht eingecheckt sind. Stornierte Termine fehlen.
- Ein noch nicht eingecheckter Termin trägt in der Zeile „noch nicht eingecheckt“. Ein Klick darauf fragt **Einchecken und kassieren?**. Der Text dazu lautet „Der Termin wird eingecheckt und auf die Rechnung gelegt.“
- **Einchecken und kassieren** checkt den Gast ein und legt den Termin auf die Rechnung. **Abbrechen** lässt alles, wie es ist. Solange AISPA Studio antwortet, läuft oben ein Fortschrittsbalken.
- Ein Termin mit bezahlter Anzahlung steht weiter in der Liste, bis der Rest kassiert ist. Die Kassa zieht die Anzahlung auf der Rechnung ab.
- Deckt die Anzahlung den ganzen Preis, steht unter den Zahlungsarten „Nichts mehr offen“. Dann ohne Betrag auf **Bezahlen und Beleg erstellen** klicken. Der Beleg nennt Behandlung und Anzahlung, die Summe ist 0,00 €.
- Eine geparkte Rechnung nimmt ihre Termine aus der Liste. Diese Termine stehen unter „Geparkte Rechnungen“.
- Bezahlte Termine stehen zugeklappt unter „Erledigt“.
- Sind alle abgerechnet, steht dort „Alle Termine und Eintritte von heute sind abgerechnet.“

## Mehrere Termine auf eine Rechnung {#mehrere-termine}

Ist schon eine Rechnung offen, kommt jeder weitere angeklickte Termin auf dieselbe Rechnung. Ein Beispiel: Ein Gast bezahlt für die Begleitung mit. Für getrennte Rechnungen die erste Rechnung zuerst bezahlen oder [parken](hilfe:kassa-rechnung-parken).

## Gut zu wissen {#hinweise}

- Hat der Gast in der Kundenkartei einen [dauerhaften Rabatt](hilfe:kunden-rabatt), zieht die Kassa ihn selbst ab. Die Position zeigt dann „Kundenrabatt … %“.
- Läuft für die Behandlung eine Aktion, schlägt die Kassa unten bei der Summe „Aktion … anwenden“ vor. Den Rabatt setzt erst ein Klick auf **Anwenden**: [Aktion anwenden](hilfe:kassa-aktion-anwenden).
- Ein Termin kann nur auf einer Rechnung stehen. Sonst kommt „Dieser Termin steht schon auf einer Rechnung.“
- Eine falsche Position entfernt das × rechts daneben.
- **Verwerfen** löscht die ganze Rechnung, solange nichts darauf bezahlt ist. Die Termine stehen danach wieder unter „Heute abzurechnen“.
- Ohne Verbindung geht Kassieren nicht.
- Siehe auch [Rabatt geben](hilfe:kassa-rabatt-geben) und [Eintritt abrechnen](hilfe:kassa-eintritt-verkaufen).
