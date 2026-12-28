---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Import, Lagerartikel importieren, Artikelstamm, Excel, CSV, Vorlage, Anfangsbestand, Erstbefüllung, Code, Ergebnisdatei, Export, import items, spreadsheet, opening stock
---
# Lagerartikel aus Excel importieren

Der Import legt viele Lagerartikel auf einmal an oder ändert sie. Das geht nur für Inhaber und Geschäftsführung.

## Schritte {#schritte}

1. In der Verwaltung **Lager** öffnen und den Standort wählen.
2. Das Menü **⋯** neben dem Fragezeichen öffnen und **Importieren** wählen.
3. Auf **Vorlage speichern** klicken und die Datei ablegen. Sie enthält die Spalten und eine Beispielzeile.
4. Die Vorlage in Excel ausfüllen. Die Beispielzeile durch eigene Zeilen ersetzen.
5. Auf **Datei wählen …** klicken und die ausgefüllte Datei wählen. Möglich sind **xlsx** und **csv**.
6. Auf **Prüfen** klicken. Der Import ändert dabei nichts.
7. Die Zähler lesen: neu, geändert, unverändert und fehlerhaft.
8. Gibt es Fehler, in der Datei beheben und wieder auf **Prüfen** klicken.
9. Auf **Importieren** klicken. Der Knopf ist erst ohne Fehler aktiv.
10. Auf **Ergebnisdatei speichern** klicken. Die Datei nennt je Zeile den Status und den Code, auch den neu vergebenen.

## So liest der Import die Datei {#regeln}

- Der **Code** ist der Schlüssel. Ein bekannter Code ändert den Artikel, ein neuer Code legt ihn an.
- Fehlt der Code, legt der Import den Artikel neu an und vergibt einen Code.
- Eine neue Zeile braucht eine **Bezeichnung** und eine **Einheit**.
- Eine leere Zelle lässt den Wert unverändert. Nur gefüllte Zellen überschreiben.
- Der Import deaktiviert keinen Artikel und löscht nichts.
- Gibt es das Material mit gleicher Bezeichnung schon, meldet die Prüfung einen Fehler. Das Kontrollkästchen **Gleiche Bezeichnungen ohne Code trotzdem anlegen** erlaubt es.
- Ein Fehler in einer Zeile stoppt den ganzen Import. Es wird dann nichts geschrieben.

## Anfangsbestand {#anfangsbestand}

- Die Spalte **Anfangsbestand** gilt nur für neue Zeilen. Sie wird als Wareneingang gebucht.
- Gebucht wird im gewählten Standort. Der Dialog nennt ihn.
- Mit den Spalten **Lagerort**, **Charge** und **Ablaufdatum** ordnet der Import die Menge zu.
- Der Grund der Buchung ist „Erstbefüllung per Import“.

## Gut zu wissen {#hinweise}

- Dieselbe Datei lässt sich nicht zweimal importieren. Die Prüfung warnt davor, der Import lehnt sie ab.
- Eine geänderte Datei gilt als neue Datei.
- Jeder Import steht im Import-Protokoll.
- Die Datei darf höchstens 10 MB und 5 000 Zeilen haben.
- Die Spalten der Vorlage entsprechen dem Export **Lagerartikel**. Ein Export ist darum auch eine gute Vorlage zum Ändern.
- Der Import legt nur Material an, nie Artikel der Kassa.

Haben die Standorte verschiedene Währungen, gilt die Spalte „Einkaufspreis“ für eine davon. Das ist Euro, wenn ein Standort mit Euro rechnet. Die anderen Preise werden beim Material gepflegt.
