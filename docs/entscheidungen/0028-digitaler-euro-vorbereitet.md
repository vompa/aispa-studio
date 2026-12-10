# 0028. Digitaler Euro als Zahlungsart vorbereitet, ausgeschaltet

- **Status:** angenommen
- **Datum:** 18.10.2026
- **Entschieden von:** Auftraggeber (Frage), Umsetzung Claude

## Kontext

Auftraggeber: „Kann man den digitalen EUR schon irgendwie vorbereiten?“ Die Ausgabe durch die EZB ist frühestens 2029 zu erwarten, das Regelwerk ist noch nicht fertig.

**Stand 12/2026 (Nachtrag 10.12.2026):** Rat und Europaparlament haben sich vorläufig auf den Rechtsrahmen geeinigt. Für die Kassa heißt das:

- Händler müssen den digitalen Euro annehmen. Kleinstunternehmen sind unter bestimmten Umständen ausgenommen; die Kriterien sind noch nicht bekannt.
- Der stationäre Handel muss ihn spätestens 18 Monate nach der allgemeinen Einführung annehmen.
- Pilot 2027, Start durch die EZB voraussichtlich 2029.
- Für Verbraucher sind die Grunddienste gratis. Händler- und Bankgebühren sind noch offen.
- Offline-Zahlungen sind vorgesehen.
- Ausstehend: die formelle Annahme durch Rat und Parlament und der Beschluss der EZB zur Ausgabe.

Die Entscheidung bleibt: vorbereitet, Schalter aus. Ob der Schalter je Betrieb einstellbar sein muss, damit ein ausgenommenes Kleinstunternehmen ihn abschalten kann, prüft [ADR 0117](0117-digitaler-euro-schalter-je-betrieb.md) (vorgeschlagen).

## Optionen

| Option | Bewertung |
| --- | --- |
| Abwarten | später Umbau an Kasse und Export |
| Zahlungsart und Konto vorbereiten, Schalter aus | gewählt |

## Entscheidung

`PaymentMethod.DigitalEuro`, Schalter `Payments:DigitalEuro` (aus), Buchhaltungskonto `DigitalEuroAccount` (Standard 1362), nicht für Schweizer Kassen. Zahlungsart-Logik zentral in `Pos/PaymentMethods.cs`.

## Begründung

Kasse, Belege und Export kennen die Zahlungsart schon; die Abwicklung über Terminal oder Zahlungsdienstleister kommt mit dem EZB-Regelwerk.

## Folgen und Stand

PR #21.

Nachtrag 10.12.2026: Ältere Aussagen in PR #21 (Trilog, Einführung über mindestens 24 Monate, Pflicht für alle Betriebe, die schon unbar kassieren) sind im [PR-Protokoll](../umsetzung/pr-protokoll.md) mit „Stand 12/2026“ ergänzt. Der Kommentar an `PaymentOptions.DigitalEuro` in `Pos/PaymentMethods.cs` nennt noch die alte Pflicht; er ändert sich mit dem nächsten Code-Schritt. Offen sind die Ausnahme für Kleinstunternehmen, die Händlergebühren und die Offline-Zahlung über das Terminal ([Stand und offene Punkte](../stand-und-offene-punkte.md)).

## Quellen

- [Funktionen, Kassa](../features.md#kassa)
- vol.at, 10.12.2026: [EU einigt sich auf Regeln für digitalen Euro: Das soll sich für unser Geld ändern](https://www.vol.at/eu-einigt-sich-auf-regeln-fuer-digitalen-euro-das-soll-sich-fuer-unser-geld-aendern/11655392)
