# 0123. Dienstplan: Export-Dialog mit echter Vorschau und Versand an die Mitarbeitenden

- **Status:** angenommen
- **Datum:** 15.12.2026
- **Entschieden von:** Auftraggeber (Mockup, Arten des Exports, Wegfall des Menüs „Ausgabe“), Ausgestaltung Claude, autonom nach ADR 0019
- **Ergänzt:** [ADR 0092](0092-dokumente-als-pdf-ueber-pdfsharp.md), [ADR 0101](0101-drucken-mit-druckdialog-statt-verb-print.md)

## Kontext

Der Wochenplan gab bisher nur den Aushang und Tabellen aus, versteckt in einem Menü. Der Auftraggeber wünscht sinnvolle Exporte („Aushang, Persönlich usw“) und hat am 15.12.2026 einen Dialog mit vier Arten und einer Vorschau freigegeben: Aushang, persönlicher Dienstplan, Dienste am Tag und Tabelle. ADR 0101 hatte die Vorschau vor dem Druck bewusst offen gelassen.

## Optionen für die Vorschau

| Option | Bewertung |
| --- | --- |
| A: PDF vom Server mit `PDFtoImage` 5.2 (PDFium) als Bild zeigen | gewählt: zeigt genau, was gedruckt wird; MIT, im Test ohne Fenster prüfbar, läuft auch auf dem Mac |
| B: `PDFtoImage` ab 5.3 | verworfen: verlangt SkiaSharp 4, Avalonia 12 nutzt 3.119 |
| C: eigener Aufruf von PDFium | verworfen: mehr eigener Code, an Windows gebunden (ADR 0111), kein Vorteil gegenüber A |
| D: PDF im WebView2 | verworfen: eigenes Fenster über dem Dialog, nur Windows, nicht im Test prüfbar |
| E: Vorschau in der App nachzeichnen | verworfen: zweite Umsetzung jedes Dokuments, die vom Ausdruck abweichen kann |

## Entscheidung

- Der Knopf „Exportieren“ ersetzt das Menü „Ausgabe“ und öffnet den Dialog nach Design-Brief 5.27a.
- Die Vorschau zeigt das PDF vom Server als Bild. Das Paket steht fest auf 5.2.x (`Directory.Packages.props`, Ausnahme in `.github/dependabot.yml`), bis Avalonia auf SkiaSharp 4 umsteigt.
- Gedruckt und gesendet wird nur der **veröffentlichte** Stand. Fehlen Entwürfe, sagt es der Dialog. Nur die Tabelle enthält Entwürfe, wie bisher.
- **Persönlicher Dienstplan:** je Person eine Seite, für eine oder vier Wochen. Die Leitung bekommt alle, jede Person ihren eigenen. Per Mail geht er an die Adresse des Anmeldekontos der Person, mit PDF und Kalenderdatei, über die Warteschlange und mit Vermerk. Wer kein Konto hat, wird vorher genannt und übersprungen. Fällt die Warteschlange mitten im Einreihen aus, stehen Vermerke ohne Mail da, und ein zweiter Versand schickt die schon eingereihten noch einmal; das ist in Kauf genommen, weil ein doppelter Plan weniger schadet als ein fehlender.
- **Dienste am Tag:** wer an einem Tag von wann bis wann da ist. Der Name unterscheidet ihn vom „Tagesplan“ des Kalenders, der die Termine zeigt. Sichtbar für alle, die den Kalender sehen; Abwesende stehen ohne Grund da.
- Den Aushang gibt es zusätzlich in A3.

## Begründung

Eine Vorschau erspart Fehldrucke nur, wenn sie das Dokument selbst zeigt. Die Adresse des Anmeldekontos ist die einzige, die das Programm von Mitarbeitenden sicher kennt; ein zweites Adressfeld wäre eine weitere Stelle zum Pflegen und eine Quelle für falsch zugestellte Pläne.

## Folgen und Stand

- Das Paket bringt die Bibliothek PDFium mit und macht die App größer; der gemessene Wert steht im PR-Protokoll zu T-346.
- PDFium 5.2.x ist nicht die neueste Fassung. Die App zeigt damit nur PDFs des eigenen Servers, nie fremde Dateien.
- Die Tabelle gibt es wie bisher nur für Inhaberin und Geschäftsführung; das prüft der Server.
- Bewusst offen: eigene Mailadresse je Person ohne Konto, automatischer Versand beim Veröffentlichen, Vorschau in den übrigen Masken.

## Quellen

- [Design-Brief](../design.md) 5.27a, 5.32, Abschnitt 6 Punkt 8
- [ADR 0111](0111-windows-code-kennzeichnen-und-kapseln.md)
