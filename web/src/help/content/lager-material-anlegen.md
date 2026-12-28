---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Material anlegen, Artikel anlegen, Produkt anlegen, neues Material, Öl, Creme, Verbrauchsmaterial, Lieferant, Mindestbestand, Einkaufspreis, Einstandspreis, add item, new product, stock item
---
# Material anlegen

Neues Material gilt für alle Standorte. Den Bestand führt das Lager je Standort.

## Schritte {#schritte}

![Lager mit der Seitenleiste Material anlegen: Bezeichnung, Einheit, Einkaufspreis](images/app/verwaltung-lager-material.png)

1. In der Windows-App unter „Verwaltung“ **Lager** öffnen. Im Reiter **Bestand** bei der Ansicht **Material** über der Liste auf **Material anlegen** klicken.
  Die Seitenleiste „Material anlegen“ öffnet sich mit leerem Formular. Der Cursor steht in **Bezeichnung**.
2. **Bezeichnung** und **Einheit** eintragen, zum Beispiel „Massageöl Lavendel“ und „ml“. Vorbelegt ist „Stück“.
3. **Einkaufspreis netto** und **Mindestbestand je Standort** eintragen. Haben die Standorte verschiedene Währungen, gibt es je Währung ein Preisfeld. Ein leeres Feld heißt „unbekannt“.
4. Ist das Material ein Verkaufsprodukt der Kassa, bei **Verkaufsprodukt der Kassa** den Artikel wählen.
  Dann erscheint das Feld **Warengruppe an der Kassa**. Es hat höchstens 60 Zeichen und macht Vorschläge aus den vorhandenen Gruppen. Die Kassa ordnet den Artikel danach ein: [Artikel verkaufen](hilfe:kassa-artikel-verkaufen#finden).
5. Nach Wunsch **Lieferant** wählen und **Artikelnummer Lieferant** eintragen. Ohne Lieferant steht das Material nicht im Bestellvorschlag.
6. Nach Wunsch den **Barcode** von der Verpackung eintragen.
  Anderer Weg: Den Barcode mit dem Handscanner in das Feld lesen. Dann findet der Scanner das Material im Lager und an der Kassa.
7. Nach Wunsch **Packung**, **Menge je Packung**, **Gebinde** und **Packungen je Gebinde** eintragen. Flasche, 500, Karton und 4 sind ein Beispiel dafür.
  Dazu nach Wunsch **Menge je Behandlung** und **Ablaufwarnung in Tagen** eintragen.
8. In der Seitenleiste auf **Material anlegen** klicken oder Strg+S drücken.
  **Abbrechen** schließt die Seitenleiste. Bei eigenen Eingaben fragt AISPA Studio vorher.

## Gut zu wissen {#hinweise}

- Den Anfangsbestand danach über Wareneingang oder Inventur buchen: [Wareneingang buchen](hilfe:lager-wareneingang-buchen), [Inventur buchen](hilfe:lager-inventur).
- Damit Behandlungen Material verbrauchen, das Material bei der Behandlung aufnehmen. Das geht unter **Verwaltung** › **Behandlungen**, Bereich „Durchführung“, Gruppe „Material je Termin“: [Material einer Behandlung erfassen](hilfe:kosten-material-erfassen).
- Ein angelegtes Material bearbeiten: Im Bestand die Zeile doppelklicken und in der Seitenleiste auf **Ändern** klicken. Lieferanten stehen unter [Lieferanten pflegen](hilfe:lager-lieferanten).
- Mit einem Kassa-Artikel ist höchstens ein Material verknüpft.

## Code automatisch vergeben {#code-automatisch}

Material ohne Herstellercode bekommt von AISPA Studio einen eigenen Code. Der Scanner findet es damit im Lager und an der Kassa.

- Beim Anlegen ist **Code automatisch vergeben** angekreuzt, solange das Feld **Barcode** leer ist. Der Code entsteht beim Speichern.
- Tippe oder scanne einen Code, schaltet sich das Kästchen aus. Leere das Feld, schaltet es sich wieder ein.
- Ein eigener Code beginnt mit 20 und hat 13 Stellen. Die dritte Ziffer nennt die Art. 1 steht für Verkauf, 5 für Material. Die letzte Ziffer ist die Prüfziffer.
- Codes vom Hersteller bleiben, wie sie sind. AISPA Studio ändert sie nie.
- Stimmt die Prüfziffer eines eigenen Codes nicht, speichert AISPA Studio das Material trotzdem. Dazu erscheint der Hinweis „Bitte prüfen“.
- Material ohne Code hat im Formular den Knopf **Code vergeben**. Damit bekommt auch Altbestand einen Code, Material für Material.

Felder im Einzelnen: [Material anlegen](hilfe:lager#material-anlegen).
