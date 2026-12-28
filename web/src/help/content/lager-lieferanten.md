---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Lieferant, Lieferanten, Lieferzeit, Mindestbestellwert, Bestellweg, Ansprechperson, Großhändler, supplier, vendor, lead time, minimum order
---
# Lieferanten pflegen

Lieferanten stehen in einem eigenen Stamm mit Kontakt, Lieferzeit, Mindestbestellwert und Bestellweg. Am Material steht der Lieferant aus diesem Stamm.

## Schritte {#schritte}

![Lager, Einrichtung, Lieferanten: Liste links, Formular zum Lieferanten rechts](images/app/verwaltung-lager-lieferanten.png)

1. In der Windows-App unter „Verwaltung“ **Lager** öffnen, auf **Einrichtung** klicken und **Lieferanten** wählen.
2. Über der Liste auf **Neuer Lieferant** klicken oder in der Liste einen vorhandenen Lieferanten wählen.
3. **Name** eintragen. Das ist das einzige Pflichtfeld.
4. Nach Wunsch **Ansprechperson**, **Telefon**, **Mail für Bestellungen**, **Lieferzeit in Tagen** und **Mindestbestellwert netto** eintragen.
5. Bei **Bestellweg** den Weg der Bestellung wählen: Mail, Telefon, Portal oder Vertreter.
6. Auf **Speichern** klicken.

## Lieferant am Material zuordnen {#zuordnen}

1. Im Reiter **Bestand** die Zeile des Materials doppelklicken und in der Seitenleiste auf **Ändern** klicken.
2. Bei **Lieferant** den Lieferanten wählen.
3. Auf **Speichern** klicken.

## Gut zu wissen {#hinweise}

- Liste und Formular rollen getrennt. Der Knopf **Speichern** bleibt dabei sichtbar.
- Zum Entfernen im Kopf der Karte das Menü **⋯** öffnen und **Löschen …** wählen. **Löschen …** prüft, ob dem Lieferanten noch Material zugeordnet ist.
- Ist kein Material zugeordnet, ist der Lieferant nach der Rückfrage gelöscht.
- Ist noch Material zugeordnet, nennt der Dialog „lässt sich nicht löschen“ die Zahl der Materialien. Der Dialog bietet **Nicht mehr verwenden** an.
- Nach **Nicht mehr verwenden** steht der Lieferant bei neuem Material nicht mehr zur Auswahl. Bestehende Zuordnungen bleiben. Bestellungen behalten den Namen.
- Mit **Aktiv** steht der Lieferant wieder zur Auswahl.
- Der [Bestellvorschlag](hilfe:lager-bestellen#rechnung) berücksichtigt die Lieferzeit. Unter dem Mindestbestellwert warnt die Bestellung mit dem fehlenden Betrag. Fehlt ein Einkaufspreis, meldet sie „nicht prüfbar“.
- **Bestellen und senden** schickt die Bestellung an die Mailadresse. Der Bestellweg ist nur eingetragen.
