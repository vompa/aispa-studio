# 0117. Digitaler Euro: Schalter je Betrieb statt nur global

- **Status:** vorgeschlagen
- **Datum:** 10.12.2026
- **Entschieden von:** offen (Auftraggeber); Vorlage Claude, Prüfauftrag vom 10.12.2026

## Kontext

Der digitale Euro ist vorbereitet und ausgeschaltet ([ADR 0028](0028-digitaler-euro-vorbereitet.md)). Eingeschaltet wird er mit dem Schalter `Payments:DigitalEuro` in der Konfiguration des Servers. Der Schalter gilt für alle Spas auf dem Server und für alle ihre Kassen in Euro-Ländern (`PaymentMethods.Available(country, options)`).

Nach der vorläufigen EU-Einigung (Stand 12/2026) müssen Händler den digitalen Euro annehmen, der stationäre Handel spätestens 18 Monate nach der allgemeinen Einführung. Kleinstunternehmen sind unter bestimmten Umständen ausgenommen; die Kriterien sind noch nicht bekannt. Ein ausgenommenes Spa soll den digitalen Euro abschalten können, ohne die anderen Spas auf demselben Server zu treffen.

Prüfauftrag: „Braucht es statt des globalen Schalters `Payments:DigitalEuro` eine Einstellung pro Betrieb bzw. Mandant, damit ein Kleinstunternehmen ihn abschalten kann?“ Nur prüfen, keinen Code ändern.

Was es heute gibt:

- Einstellungen der Kassa je Spa stehen am Mandanten (`Tenant.DiscountLimitPercent`, `Tenant.CashDiscountPercent`, Maske „Stammdaten“ › „Kassa“, `PosSettingsDto`).
- Ein Standort kann eine eigene Gesellschaft haben (Firmenwortlaut, UID und Firmenbuch je Standort). Das Kriterium „Kleinstunternehmen“ hängt an der Gesellschaft, nicht am Spa als Mandant.
- `CashRegisterDto.PaymentMethods` liefert die wählbaren Zahlungsarten je Kassa. Der Checkout lehnt andere ab. Web und Windows-App zeigen nur diese an. Eine feinere Einstellung ändert also nur die Berechnung in `PaymentMethods.Available`, nicht den Vertrag.
- Der erste Betrieb läuft als Einzelplatz im Haus (Auftraggeber, 05.12.2026). Dort sind Server und Spa eins; der globale Schalter reicht für diesen Fall.

## Optionen

| Option | Bewertung |
| --- | --- |
| A. Nur globaler Schalter (wie heute) | Kein Aufwand. Im Einzelplatz ausreichend. Im gemeinsamen Betrieb (Cloud, Mehrinstanz) kann ein ausgenommenes Spa nicht abschalten, ohne alle anderen zu treffen. |
| B. Globaler Schalter als Freigabe, dazu Einstellung je Mandant | Der Betreiber gibt frei, wenn die EZB ausgibt und der Zahlungsdienstleister abwickelt; das Spa schaltet unter „Stammdaten“ › „Kassa“ ab, wenn es ausgenommen ist. Eine Spalte am Mandanten und eine Migration, kein neuer Vertrag. Passt zu den übrigen Kassa-Einstellungen. Trifft eine Ausnahme je Gesellschaft nur, wenn alle Standorte zur selben Gesellschaft gehören. |
| C. Globaler Schalter als Freigabe, dazu Einstellung je Standort | Bildet die Ausnahme je Gesellschaft genau ab. Mehr Pflege und eine weitere Stelle zum Erklären; für die meisten Spas (eine Gesellschaft) überflüssig. |
| D. Ausnahme automatisch aus Kennzahlen ableiten (Mitarbeitende, Umsatz) | Kriterien sind unbekannt. Die Daten (Bilanzsumme, Mitarbeitende der Gesellschaft) liegen nicht vollständig in AISPA Studio. Rechtliche Einstufung durch die Software ist riskant. |

## Entscheidung

Vorschlag: **Option B**, umgesetzt erst, wenn die Kriterien für Kleinstunternehmen bekannt sind und die Verordnung formell angenommen ist. Bis dahin bleibt Option A (Schalter aus, ADR 0028).

Für die spätere Umsetzung:

- `Payments:DigitalEuro` bleibt der Schalter des Betreibers (Freigabe). Ohne Freigabe ist der digitale Euro nirgends wählbar, wie heute.
- Neu am Mandanten: „Digitalen Euro annehmen“, Vorgabe **an**. Wegen der Annahmepflicht ist Abschalten die Ausnahme: Die Maske nennt den Grund (Ausnahme für Kleinstunternehmen) und verlangt eine Bestätigung. Ändern darf die Rolle, die auch den Barzahlungsrabatt ändert.
- Abschalten ist nur für die gesetzliche Ausnahme vorgesehen, nicht aus Kostengründen, etwa wegen Händlergebühren. Die Maske und die Hilfe sagen das so. Der Schalter ist kein Sparschalter.
- Wählbar ist der digitale Euro nur, wenn Freigabe, Einstellung des Spas und Land der Kassa (nicht CH) zusammen passen. Die Regel bleibt in `PaymentMethods.Available`.
- Die Änderung der Einstellung wird mit Person und Zeit protokolliert, weil sie eine gesetzliche Pflicht berührt.
- Option C (je Standort) nur, wenn ein Spa mit mehreren Gesellschaften sie braucht. Dann übersteuert der Standort den Mandanten.

## Begründung

Die Ausnahme ist eine Eigenschaft des Unternehmens, nicht des Servers. Option B trennt die technische Freigabe (Betreiber) von der rechtlichen Einordnung (Spa). Sie nutzt den vorhandenen Ort für Kassa-Einstellungen und ändert den Vertrag nicht. Option C deckt einen seltenen Fall ab und lässt sich später ergänzen. Option D würde eine Rechtsfrage in der Software entscheiden. Abwarten mit der Umsetzung ist richtig: Pilot 2027, Start voraussichtlich 2029, und die Kriterien können die Wahl noch ändern (etwa wenn die Ausnahme je Betriebsstätte gilt, spricht das für C).

## Folgen und Stand

- Kein Code geändert. Die Umsetzung braucht: Spalte am `Tenant`, Migration, Feld in `PosSettingsDto` und den Masken „Stammdaten“ › „Kassa“ (Web und Windows-App), Prüfung in `PaymentMethods.Available` (auch in `MemoryDemoOps` für das Beispiel-Spa), Hilfe `server.md` und Kassa-Einstellungen, Tests für die drei Bedingungen.
- Der Kommentar an `PaymentOptions.DigitalEuro` („Pflicht für alle Betriebe, die schon unbar kassieren“) wird dabei an den Stand 12/2026 angepasst.
- Offen: Kriterien der Ausnahme, Händlergebühren, Offline-Zahlung über das Terminal ([Stand und offene Punkte](../stand-und-offene-punkte.md), Kassa).
  - Der Entwurf der EU-Kommission (2023) sah eine Obergrenze für die Händlergebühr vor, nicht höher als bei vergleichbaren Kartenzahlungen. Ob die vorläufige Einigung das übernimmt, ist nicht bestätigt. Die Quelle vom 10.12.2026 nennt die Händler- und Bankgebühren nur „noch offen“. Für die Logik der Kassa ändert die Höhe nichts. Sie betrifft die Buchung (siehe Stand und offene Punkte).

## Quellen

- [ADR 0028](0028-digitaler-euro-vorbereitet.md), PR #21 im [PR-Protokoll](../umsetzung/pr-protokoll.md)
- [ADR 0024](0024-mandantentrennung-eine-datenbank.md) (Mandantentrennung)
- vol.at, 10.12.2026: [EU einigt sich auf Regeln für digitalen Euro: Das soll sich für unser Geld ändern](https://www.vol.at/eu-einigt-sich-auf-regeln-fuer-digitalen-euro-das-soll-sich-fuer-unser-geld-aendern/11655392)
