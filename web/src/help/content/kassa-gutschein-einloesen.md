---
art: ablauf
bereich: Kassa
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kassa
stichwoerter: Gutschein einlösen, mit Gutschein bezahlen, Gutscheincode eingeben, Restwert, Guthaben, Wertgutschein einlösen, Behandlungsgutschein einlösen, redeem voucher, gift card payment
---
# Gutschein einlösen

Ein Gutschein ist an der Kassa eine Zahlungsart. Code und Betrag im Feld „Gutschein“ eintragen und den Rest mit einer anderen Zahlungsart bezahlen.

## Wertgutschein {#wertgutschein}

1. Termin, Artikel oder Eintritt auf die Rechnung setzen, zum Beispiel über [Termin kassieren](hilfe:kassa-termin-kassieren).
2. Rechts unter „Bezahlen“ bei **Gutschein-Code** den Code vom Gutschein eintippen und das Feld verlassen. Ein Code hat drei Blöcke zu vier Zeichen, zum Beispiel `K7M3-Q9XA-B2CD`. Unter dem Feld stehen dann Restwert und Gültigkeit. Ist das Feld **Gutschein** leer, trägt die Kassa den Restwert ein, höchstens den offenen Betrag.
3. Beim Feld **Gutschein** den Betrag prüfen. Soll weniger vom Gutschein abgehen, den Betrag ändern.
4. Einen noch offenen Betrag mit einer anderen Zahlungsart bezahlen. Ein Beispiel: bei **Bar gegeben** auf **Rest** klicken.
5. Auf **Bezahlen und Beleg erstellen** klicken. Der Beleg zeigt die Zahlung als „Gutschein K7M3-…“.

![Kassa: 50 € mit Gutschein, der Rest bar](images/app/kassa.png)

## Gutschein suchen {#suchen}

Hat der Gast den Code nicht dabei, lässt sich der Gutschein suchen.

1. Neben **Gutschein-Code** auf **Gutschein suchen** klicken. Die Leiste „Gutscheinsuche“ öffnet sich.
2. Hat die Rechnung einen Gast, stehen seine Gutscheine sofort da.
3. Sonst mindestens drei Zeichen eingeben. Beim Restwert reichen zwei Ziffern. Möglich sind:
   - ein Teil des Codes
   - der Name von Käufer oder Empfänger
   - der genaue Restwert, zum Beispiel „80“ oder „37,40“
4. Den richtigen Treffer anklicken. Mit der Tastatur: **Pfeil nach unten** und dann **Enter**.
5. Die Kassa trägt den Code ein. Darunter stehen Restwert, Gültigkeit, Käufer und Empfänger.

Die Liste zeigt vom Code nur die letzten vier Zeichen. Jeder Treffer nennt das Kaufdatum. Sie zeigt höchstens 25 Gutscheine. Fehlt der richtige, die Suche eingrenzen.

Abgelaufene Gutscheine tragen „abgelaufen“. Gutscheine des Gastes tragen „Gast der Rechnung“. Aufgebrauchte Gutscheine erscheinen nicht.

## Behandlungsgutschein {#behandlung}

Ein Behandlungsgutschein gilt nur, wenn genau seine Behandlung als Termin auf der Rechnung steht. Das ist ein Einzweckgutschein (Gutschein für eine bestimmte Leistung).

1. Den Termin mit dieser Behandlung auf die Rechnung setzen.
2. Beim Feld **Gutschein** den Preis der Behandlung eintragen. Bei **Gutschein-Code** den Code eintippen.
3. Auf **Bezahlen und Beleg erstellen** klicken. Der Beleg zeigt eine eigene Zeile „Einzweckgutschein … eingelöst“. Diese Zeile mindert den Termin.

## Fehlermeldungen {#fehler}

- „Diesen Gutschein-Code gibt es nicht.“: Den Code prüfen.
- „… · nicht mehr gültig“ unter dem Feld oder „Gutschein … ist nicht mehr gültig (Restwert …)“ beim Bezahlen: Der Gutschein ist aufgebraucht oder storniert.
- „Gutschein … ist am … abgelaufen.“: Das Datum „Einzulösen bis“ auf Beleg und Gutschein ist vorbei. Woher das Datum kommt, steht unter [Ablaufdatum](hilfe:kassa-gutschein-verkaufen#ablaufdatum).
- „Gutschein …: höchstens … einlösbar.“: Der eingetragene Betrag ist höher als der Restwert. Den Restwert eintragen und den Rest anders bezahlen.
- „Auf dem Termin liegt eine Anzahlung von …; zuerst retournieren …“: Anzahlung und Behandlungsgutschein oder Paket ziehen zusammen zu viel ab. Inhaber oder Manager retournieren zuerst die [Anzahlung](hilfe:kassa-anzahlung-retournieren). Danach neu kassieren.
- „Gutschein … gilt nur für eine bestimmte Behandlung, die nicht auf diesem Beleg steht.“: Den Termin mit dieser Behandlung auf die Rechnung setzen, siehe [Behandlungsgutschein](hilfe:kassa-gutschein-einloesen#behandlung).

## Gut zu wissen {#hinweise}

- Ein Wertgutschein reicht auch für mehrere Besuche. Der Rest bleibt auf dem Code.
- Bezahlen geht erst, wenn zu jedem Gutschein-Betrag ein Code eingetragen ist.
- Storniert jemand den Beleg später, bekommt der Gutschein seinen Wert zurück.
- Bei Zahlung mit Gutschein gibt es keinen Barzahlungsrabatt.
- Pakete (zum Beispiel ein 10er-Block) zieht die Kassa mit einem Klick ab: [Paket verkaufen und abziehen](hilfe:kassa-paket#abziehen).
- Siehe auch [Bezahlen](hilfe:kassa-bezahlen) und [Gutschein verkaufen](hilfe:kassa-gutschein-verkaufen).
