# 0119. Automatische Lagercodes, Import und Export der Lagerartikel

- **Status:** angenommen
- **Datum:** 11.12.2026
- **Entschieden von:** Auftraggeber (Auftrag zu Codevergabe, Export und Import), Einzelheiten Claude, autonom nach ADR 0019

## Kontext

Der Auftraggeber fragte: „Kann man einen Code automatisch vergeben … Export und Import für Erstbefüllung und Inventur … für Verkaufsartikel andere Codes“. Viele Lagerartikel haben keinen Herstellercode, und ein Spa will den Artikelstamm aus Excel einspielen und die Inventur auf Papier oder in Excel führen. Der Scanner findet einen Artikel nur über einen Code.

## Optionen

| Option | Bewertung |
| --- | --- |
| Fortlaufende Nummer als freier Text | Verworfen. Kein Scanner-Standard, kein Schutz vor Tippfehlern. |
| Eigene EAN-13 im Bereich `20` mit Klassenziffer | Gewählt. Jeder Scanner liest sie, die Prüfziffer fängt Tippfehler. |
| Zufallscodes (UUID als Barcode) | Verworfen. Zu lang für Etiketten und Handscanner. |
| Anfangsbestand als Inventur buchen | Verworfen. Siehe Entscheidung 4. |
| Anfangsbestand als Wareneingang buchen | Gewählt. |

## Entscheidung

1. **Format.** EAN-13: `20`, eine Klassenziffer (1 Verkauf, 5 Material), neun Stellen Laufnummer, Prüfziffer nach GS1 Modulo 10. Die Klassen 2 bis 4 und 6 bis 9 bleiben frei. Nie vergeben werden die Bereiche 21 bis 29 (Preis- und Gewichtscodes), 02 und 90 und 91.
2. **Zähler.** Ein Zähler je Mandant und Klasse in `StockCodeCounter`, atomar erhöht. Ein schon vergebener Code wird übersprungen.
3. **Fremdcodes.** Hersteller-GTIN bleiben frei und werden nie geändert. Eine falsche Prüfziffer ist nur eine Warnung („Bitte prüfen“), weil Bestandsdaten oft fehlerhafte Codes tragen. Der Code ist je Mandant eindeutig (Unique-Index).
4. **Anfangsbestand.** Der Import bucht ihn als Wareneingang, nicht als Inventur. Eine Inventur würde Verbrauchsbericht und Ablaufwarnung verfälschen (Differenz gilt als Schwund). Aktualisierte Zeilen buchen nie.
5. **Importregeln.** Schlüssel ist der Code; ein bekannter ändert, ein unbekannter oder leerer legt an (leer vergibt einen Code). Eine leere Zelle lässt den Wert unverändert. Der Import deaktiviert und löscht nichts. Gleiche Bezeichnung und Einheit ohne Code ist ein Fehler, den ein Kästchen aufhebt. Ein Fehler stoppt den ganzen Import. Eine SHA-256-Prüfsumme lehnt dieselbe Datei ein zweites Mal ab. Jeder Lauf schreibt ein Protokoll und eine Ergebnisdatei. Grenzen: 10 MB, 5 000 Zeilen.
6. **Formelschutz.** Formelzeichen am Zellanfang werden nur im Lager-Export entschärft; die anderen Exporte bleiben unverändert. Der Code steht als Text, damit Excel führende Nullen nicht verliert.
7. **Rechte.** Import und Vergabe nur für Leitung (Inhaber, Geschäftsführung); der Server setzt das durch.
8. **Zurückgestellt.** Der Import einer Zählung (Spalte „Gezählt“) und der Etikettendruck sind nicht Teil dieser Entscheidung.

## Begründung

Eine eigene EAN-13 läuft mit jedem Scanner und an der Kassa. Der Bereich 20 ist für interne Nutzung vorgesehen, die Klassenziffer hält Verkaufsware und Material auseinander, ohne die Länge zu ändern. Ein Zähler je Mandant verhindert Doppelungen ohne zentrale Stelle. Fremdcodes nicht anzufassen schützt die Zuordnung zum Hersteller. Der Wareneingang erhält die Aussage der Berichte: Verbrauch ist Verbrauch, Anfangsbestand ist Zugang.

## Folgen und Stand

- Umgesetzt in T-306 bis T-313 (PR-Protokoll): `StockCodeAssignment`, `StockEndpoints`, Import und Export in `AispaStudio.Api`, Dialoge in der Windows-App.
- Die Massenvergabe für Altbestand (`POST items/codes/assign-missing`, mit Vorschau) gibt es nur über die API, noch nicht in der Oberfläche.
- Offen:
  - **Eigenmarken und GTIN:** Wer eigene Waren unter eigenem Namen verkauft, braucht eine GTIN über GS1; der Präfix 20 ist dafür nicht gedacht.
  - **Händlerpflichten:** Nach der Kosmetikverordnung (VO 1223/2009) muss ein Händler Herkunft und Charge nachvollziehen; die Charge gehört deshalb beim Wareneingang erfasst.
  - **Inventurpflicht:** § 192 UGB verlangt ein Inventar; Zählliste und Inventurliste stützen das, ersetzen es aber nicht.
  - **Präfix 20 in DE und CH:** Die Aussage, dass er dort ebenfalls intern frei ist, stammt nur aus dem Gutachten und ist nicht bei GS1 geprüft; das gilt auch für 952 in den Beispieldaten.
  - **Abgleich Einzelplatz und Zentrale:** Zählen beide Seiten getrennt, kann derselbe Code zweimal vergeben sein; der Unique-Index fängt es erst beim Speichern.

## Quellen

- PR-Protokoll, Abschnitte zu T-306 bis T-313
- [ADR 0068](0068-lagerorte-je-standort.md): Lagerorte
- Hilfe: `lager-material-anlegen.md`, `lager-import-export.md`
