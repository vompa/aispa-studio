---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: Wareneingang, Lieferung, Ware eingegangen, Zugang buchen, Einkauf, Charge, Ablaufdatum, MHD, Lieferschein, goods receipt, delivery, receive stock, batch, expiry
---
# Wareneingang buchen

Mit einem Handscanner geht das Buchen schneller: [Mit dem Handscanner arbeiten](hilfe:lager#scanner).

Ein Wareneingang erhöht den Bestand am gewählten Standort, im Hauptlager. Gehört die Ware zu einer Bestellung, die Ware besser dort als Lieferung buchen: [Bestellen und Lieferung buchen](hilfe:lager-bestellen#lieferung).

## Schritte {#schritte}

![Lager, Seitenleiste Bewegung buchen mit Art Wareneingang und Feldern](images/app/verwaltung-lager-wareneingang.png)

1. In der Verwaltung **Lager** öffnen. Bei mehreren Standorten oben den **Standort** wählen.
2. Auf **Bewegung buchen** klicken. In der Seitenleiste ist die Art **Wareneingang** vorgewählt.
   Zur Wahl stehen **Wareneingang**, **Nachfüllen**, **Umbuchen** und **Korrektur**.
3. Bei **Material** das Material wählen. Anderer Weg: Den Namen eintippen.
4. Bei mehreren Lagerorten ist bei **Lagerort** das Hauptlager vorbelegt. Nur ändern, wenn die Ware gleich an einen anderen Ort kommt.
5. **Menge** in der Einheit des Materials eintragen.
6. Nach Wunsch **Preis netto je Einheit**, **Charge** und **Ablaufdatum** eintragen. Dazu nach Wunsch einen **Grund** eintragen.
7. Auf **Buchen** klicken oder Strg+S in der Seitenleiste drücken.
   Unten erscheint kurz die Bestätigung, zum Beispiel „Gebucht: 5 Stück Massageöl, Hauptlager“.

## In Packungen oder Gebinden erfassen {#gebinde}

Kennt das Material Packung oder Gebinde, erscheint das Feld **Erfasst in**.

1. Bei **Erfasst in** die Ebene wählen, zum Beispiel „Karton (4 × 500 ml)“.
2. Bei **Menge** die Anzahl Kartons eintragen. Unter dem Feld steht, was das in der Einheit des Materials ergibt, zum Beispiel „= 2.000 ml“.
3. Der **Preis** gilt je Karton. Das Lager rechnet ihn in den Preis je Einheit um.
4. Auf **Buchen** klicken. Unten erscheint kurz die gebuchte Menge in der Einheit des Materials.
   Ein Beispiel ist „Gebucht: 2.000 ml Massageöl, Hauptlager“.

## Gut zu wissen {#hinweise}

- Die Seitenleiste bleibt nach dem Buchen offen und leer. So folgt gleich das nächste Material.
- Schließen mit Eingaben fragt „Bewegung noch buchen?“. Zur Wahl stehen **Buchen**, **Verwerfen** und **Abbrechen**.
- Die Menge muss größer als 0 sein.
- Mit Eingangspreis berechnet das Lager den Einkaufspreis neu. Das ist ein gleitender Durchschnitt über den Bestand der Standorte mit derselben Währung. Preise in anderen Währungen bleiben. Der gleitende Durchschnitt mittelt den alten und den neuen Preis nach Menge. Ohne Preis bleibt er unverändert.
- Mit Ablaufdatum steht die Charge rechtzeitig im Reiter **Zu tun** unter „Was ist zu tun“. Die Charge steht auch in der Ansicht [Chargen](hilfe:lager-ablauf-aufgaben) des Reiters **Bestand**.
- Von dort die Charge mit [Nachfüllen](hilfe:lager-nachfuellen) auf andere Lagerorte verteilen. Charge und Ablaufdatum gehen mit.
- Charge und Ablaufdatum gibt es nur beim Wareneingang.
