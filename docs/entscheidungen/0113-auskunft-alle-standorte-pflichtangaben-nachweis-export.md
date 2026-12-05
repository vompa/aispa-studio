# 0113. Auskunft für den Gast: alle Standorte, Angaben zur Verarbeitung je Land, Nachweis und Export

- **Status:** angenommen
- **Datum:** 02.12.2026
- **Entschieden von:** Auftraggeber (Umfang: alle vier Lücken; Auskunft immer über alle Standorte; 02.12.2026), Einzelheiten Claude, autonom nach [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md)

## Kontext

[ADR 0093](0093-gast-anonymisieren.md) ließ „Auskunft und Export für den Gast (Art. 15 und 20 DSGVO)“ offen. Die Auskunft als PDF (`GET /api/customers/{id}/history/pdf`) gab es schon, sie hatte vier Lücken:

1. Sie nannte nur die Daten, nicht die Angaben zur Verarbeitung (Zwecke, Empfänger, Speicherdauer, Rechte, Beschwerde).
2. Es fehlten Inhalte: Notizen und Stornogründe am Termin, Nachsorge, Terminserien, Nachrichten des Spas an den Gast.
3. Niemand konnte später sehen, ob und wann eine Auskunft erstellt wurde.
4. Die Daten gab es nicht in einem maschinenlesbaren Format.

Dazu zeigte sie Termine nur an den Standorten, die die angemeldete Person sehen darf. Der Auftraggeber hat darauf hingewiesen, dass die Angaben vom Land abhängen. Maßstab für „vollständig“ war die Nachfrage eines Betroffenen an einen Anbieter: Nachrichten, interne Vermerke, Einwilligungen, Empfänger mit Zweck und eine Begründung für alles, was fehlt.

## Optionen

| Option | Bewertung |
| --- | --- |
| Standortfilter behalten | Die Auskunft wäre je nach angemeldeter Person unvollständig, ohne dass es jemand merkt |
| Auskunft immer über alle Standorte | gewählt (Auftraggeber): Der Gast fragt das Unternehmen, nicht den Standort |
| Angaben zur Verarbeitung zur Laufzeit von der KI schreiben lassen | Nicht prüfbar, verstößt gegen die Regel „Pflichttexte nie von der KI“ |
| Feste Texte je Land mit Fundstellen | gewählt |
| Eigene Tabelle für den Nachweis | Neue Migration für zwei Spalten, die `SentDocuments` schon hat |
| Nachweis über `SentDocuments` | gewählt |

## Entscheidung

1. **Alle Standorte.** Die Auskunft und der Export zeigen Termine, Eintritte und Warteliste aller Standorte des Unternehmens, unabhängig von den Standorten der angemeldeten Person. Das gilt nur für diese beiden Dokumente; das Stammblatt und die Kundenkarte filtern weiter.
2. **Fehlende Inhalte.** Die Auskunft nennt zusätzlich Notiz und Stornogrund am Termin, die Notiz am Eintritt, die Nachsorge, Terminserien und unter „Nachrichten an Sie“ gesendete Dokumente (Zeit, Weg, Adresse, Betreff) und Absagen wegen Schließung zu Terminen und Einträgen der Warteliste (mit Text). Nachrichten des Gastes bleiben ohne Wortlaut; der Satz dazu bleibt. Leere Abschnitte sagen, dass nichts gespeichert ist.
3. **Angaben zur Verarbeitung je Land.** Der Abschnitt „Angaben zur Verarbeitung“ kommt aus `DisclosureNotice` und folgt dem Land des Unternehmens (`Tenant.Country`): Österreich und Deutschland nach Art. 15 Abs. 1 DSGVO, die Schweiz nach Art. 25 Abs. 2 DSG. Je Land wechseln Rechtsgrundlage im Einleitungssatz, Aufbewahrungsfrist der Bücher, Wortlaut der Rechte und Beschwerdestelle. Ein unbekanntes Land bekommt die Fassung für Österreich. Die Texte sind fest und typisiert; sie würdigen keinen Einzelfall.
4. **Empfänger als Kategorien.** Die Auskunft nennt Kategorien von Empfängern mit dem Satz „Die einzelnen Empfänger nennen wir Ihnen auf Anfrage.“ Die Software kennt die Verträge des Spas nicht (Steuerberatung, Hoster im eigenen Betrieb).
5. **Nachweis.** Jedes Erzeugen der Auskunft schreibt einen Vermerk in `SentDocuments` (Art `customer-disclosure`, Weg `created`, Ziel ist der Gast, ohne Adresse und Betreff). Der Verlauf des Gastes zeigt „Datenschutz-Auskunft erstellt“ mit Zeit und Person; die Auskunft selbst listet „Frühere Auskünfte“. Der Export schreibt einen eigenen Vermerk (Art `customer-data-export`). Für einen anonymisierten Gast liefert auch die Auskunft 404 und schreibt keinen Vermerk (Auftraggeber, 02.12.2026).
6. **Export.** `GET /api/customers/{id}/export` liefert `Daten-<Name>.json` mit den Daten, die der Gast selbst bereitgestellt hat: Stammdaten, Kontakt, Wünsche, Termine, Eintritte, Warteliste, Einwilligung in Werbung und, nur mit `AccessRight.ViewHealthData`, die Antworten der Anamnese. Nicht enthalten sind interne Notizen, Kennzeichen, Stornogründe, Nachsorge, Zahlungen und der Verlauf; sie stehen in der Auskunft. Ein anonymisierter Gast liefert 404. In der Windows-App steht der Export im Menü **…** der Kundenkarte.

## Begründung

- Der Gast richtet die Anfrage an den Verantwortlichen. Ein Filter nach den Rechten der Person am Tresen macht die Antwort zufällig.
- Feste Texte lassen sich gegen eine Norm halten und im Test zusichern. Die Fundstellen stehen im Beleg-Block unten.
- Der Nachweis über `SentDocuments` braucht keine Migration und erscheint ohne weitere Arbeit im Verlauf. Der Vermerk trägt keine Angabe des Gastes und bleibt beim Anonymisieren (ADR 0093 Punkt 3).
- Der Export enthält nur bereitgestellte Daten, weil Art. 20 Abs. 1 DSGVO und Art. 28 DSG genau diese nennen. Vermerke des Teams sind keine bereitgestellten Daten; die Auskunft enthält sie.

## Folgen und Stand

- Code: `Scheduling/CustomerDisclosureEndpoints.cs`, `CustomerDisclosure.cs`, `DisclosureNotice.cs`, `Documents/SentDocument.cs`; Tests `CustomerDisclosureTests`.
- Wer die Auskunft erzeugt, sieht darin Termine von Standorten, die er sonst nicht sieht. Das Recht dafür bleibt `ViewCalendar`; Gesundheitsangaben bleiben an `ViewHealthData` gebunden.
- Der Vermerk entsteht beim Erzeugen des PDFs, nicht bei der Übergabe. Wer die Karte öffnet und danach druckt, erzeugt zwei Vermerke. Ob und wie der Gast die Auskunft bekommen hat, hält die Software nicht fest.
- Die Frist (ein Monat nach Art. 12 Abs. 3 DSGVO, 30 Tage nach Art. 25 Abs. 7 DSG) überwacht die Software nicht; die Hilfe nennt sie.
- Annahmen in den festen Texten, die das Spa prüfen muss: „Keine automatisierte Entscheidung“ (stimmt für die Software im Auslieferungszustand; die KI-Terminannahme schlägt vor und entscheidet nicht) und die Aufbewahrungsfristen (ein Spa kann längere Fristen haben).
- Offen:
  - Die Auskunft für ein Spa mit Sitz in der Schweiz und Gästen aus der EU (beide Rechte zugleich) ist nicht abgebildet.
  - Auskunft und Export im Kundenbereich (der Gast lädt selbst) gibt es nicht.
  - die Punkte unter „NICHT GEPRUEFT“ im Beleg-Block

## Rechts-Beleg

Der Beleg steht hier statt in einer eigenen Datei, damit Entscheidung und Rechtsstand zusammenbleiben (Detailentscheidung).

```
━━ RECHTS-BELEG ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
  Klasse          Datenschutz-Auskunft (typisierter Abschnitt „Angaben zur Verarbeitung“)
  Rechtsraum      AT, DE (DSGVO), CH (DSG)
  Adressat        Verbraucher (Gast eines Spas)
  Medium          PDF
  Geprueft        10 Pflichtenfamilien
    Inhalt der Auskunft EU    Art. 15 Abs. 1 lit. a–h, Abs. 3 DSGVO · konsolidierte Fassung 04.05.2016 · https://eur-lex.europa.eu/legal-content/DE/TXT/?uri=CELEX:02016R0679-20160504 · abgerufen 02.12.2026
    Frist EU                  Art. 12 Abs. 3 DSGVO · wie oben · abgerufen 02.12.2026
    Datenübertragbarkeit EU   Art. 20 Abs. 1 DSGVO · wie oben · abgerufen 02.12.2026
    Beschwerde EU             Art. 77 Abs. 1 DSGVO · wie oben · abgerufen 02.12.2026
    Beschwerde AT             § 24 DSG · Fassung vom 02.12.2026 · https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10001597 · abgerufen 02.12.2026
    Verjährung AT             § 1489 ABGB · Fassung vom 02.12.2026 · https://www.ris.bka.gv.at/GeltendeFassung.wxe?Abfrage=Bundesnormen&Gesetzesnummer=10001622 · abgerufen 02.12.2026
    Inhalt der Auskunft CH    Art. 25 Abs. 2 lit. a–g, Abs. 6, Abs. 7 DSG · Stand 7. Juli 2025 · https://www.fedlex.admin.ch/eli/cc/2022/491/de · abgerufen 02.12.2026
    Datenherausgabe CH        Art. 28 DSG · wie oben · abgerufen 02.12.2026
    Anzeige beim EDÖB CH      Art. 49 DSG · wie oben · abgerufen 02.12.2026
    Aufbewahrung CH           Art. 958f OR · Stand 1. Oktober 2026 · https://www.fedlex.admin.ch/eli/cc/27/317_321_377/de · abgerufen 02.12.2026
  STREITIG        keine festgestellt (eine Gegenprobe gegen amtliche Auslegung fand nicht statt, siehe unten)
  NICHT GEPRUEFT  § 132 BAO (7 Jahre): nur die Kurzfassung im RIS gelesen, nicht der volle Wortlaut
                  § 147 Abs. 3 AO (10, 8, 6 Jahre): Wortlaut gelesen, Stand der Fassung nicht ermittelt
                  § 34 BDSG: Stand nicht ermittelt; im Text nicht verwendet
                  Art. 32 DSG (Berichtigung, Löschung in der Schweiz): nicht abgerufen, der Text nennt beide Rechte
                  Art. 16–19 DSV (Schweiz, Modalitäten der Auskunft): nicht abgerufen
                  EDSA-Leitlinien 01/2022 zum Auskunftsrecht (Fassung 17.04.2023): Text nicht gelesen; damit offen,
                    ob Kategorien von Empfängern mit „einzelne Empfänger auf Anfrage“ genügen
                  Gegenprobe je tragender Pflicht gegen eine amtliche Auslegung (Behörde, Gericht): für keine Pflicht gemacht
  Freigabe        der Auftraggeber
  STAND:          02.12.2026 (epoch 1796218554)
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

RECHTS-BELEG: 10 belegt · 7 offen — keine Rechtsberatung.
```

## Quellen

- [ADR 0093](0093-gast-anonymisieren.md) (Punkt „Offen: Auskunft und Export“), [ADR 0013](0013-standorte-kundenstamm-gesundheitsdaten.md)
- Hilfe `kunden-kundenkarte`, Abschnitt „Auskunft und Stammblatt als PDF“
- [PR-Protokoll](../umsetzung/pr-protokoll.md), Abschnitt zu T-189
