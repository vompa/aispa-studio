---
art: ablauf
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: bestellen, Bestellung, Bestellvorschlag, nachbestellen, Lieferant, Teillieferung, Lieferung buchen, Bestelltext, Einkauf, purchase order, reorder, supplier, partial delivery, Bestellung als PDF, Bestellung per Mail, Bestellung drucken, Bestellung schicken, PDF an Lieferanten, order PDF, email order
---
# Bestellen und Lieferung buchen

Der Bestellvorschlag rechnet, wie viel bis zur Höchstmenge fehlt. Dazu nimmt der Bestellvorschlag diese Werte: den Tagesverbrauch der letzten 90 Tage, die gebuchten Termine und die Lieferzeit des Lieferanten. Daraus entsteht je Lieferant ein Entwurf. Ohne Bestätigung der Leitung geht nichts an einen Lieferanten.

## Bestellen und senden in der Windows-App {#senden}

1. In der Verwaltung **Lager** öffnen.
2. Den Reiter **Bestellen** öffnen.
3. Den **Bestellvorschlag** prüfen. Unter der Bezeichnung steht der Code des Materials, wenn es einen hat.
4. Auf **Bestellung anlegen** klicken. Je Lieferant entsteht ein Entwurf.
5. Bei Bedarf die Mengen ändern und auf **Mengen speichern** klicken.
   Eine Menge 0 nimmt die Position heraus.
   Für die letzte Position **Entwurf verwerfen** nehmen.
6. Auf **Bestellen und senden** klicken und die Rückfrage bestätigen.
   Die Bestellung geht per Mail an den Lieferanten und steht auf „bestellt“.

**Entwurf verwerfen** storniert den Entwurf. An den Lieferanten geht dann nichts. Der Knopf **Bestellen und senden** ist nur aktiv, wenn beim Lieferanten eine Mailadresse eingetragen ist: [Lieferanten](hilfe:lager-lieferanten). Liegt der Entwurf unter dem Mindestbestellwert des Lieferanten, warnt die Seite mit dem fehlenden Betrag. Senden geht trotzdem.

## So rechnet der Vorschlag {#rechnung}

Das Beispiel nimmt Massageöl. Die Werte:

- Tagesverbrauch: 30 ml
- Lieferzeit: 5 Tage
- Bestand: 100 ml
- In gebuchten Terminen: 90 ml
- Höchstmenge: 1.000 ml

Bis zur Lieferung sind 150 ml und 90 ml nötig. Der erwartete Stand ist also -140 ml. Bis zur Höchstmenge fehlen 1.140 ml. Bei Flaschen zu 500 ml schlägt AISPA Studio 3 Flaschen vor.

- **Tagesverbrauch**: Verbrauch und Verkauf der letzten 90 Tage. Diese Menge geteilt durch 90 ergibt den Tagesverbrauch.
- **Termine**: Material der gebuchten Termine innerhalb der Lieferzeit.
- **Offene Bestellungen** zieht der Bestellvorschlag ab.
- **Vorschlag**: nur wenn der erwartete Stand unter den Mindestbestand fällt. Bei Mindestbestand 0 gilt der Vorschlag nur, wenn der erwartete Stand nicht über 0 liegt.
- Der Bestellvorschlag füllt bis zur Höchstmenge auf, mindestens aber bis zum Mindestbestand. Er rundet auf ganze Packungen auf.
- **Ohne Lieferzeit** beim Lieferanten zählen die Termine der nächsten 14 Tage und kein Tagesverbrauch.

Die Höchstmenge steht beim Lagerort: [Mindestmengen](hilfe:lager-lagerorte#mindestmengen). Das Ziel des Standorts ist die Summe seiner aktiven Lagerorte. Der Versand braucht einen eingerichteten Mailzugang, sonst bleibt die Bestellung Entwurf.

## Bestellung als PDF drucken oder senden {#pdf}

Unter den Knöpfen jeder Bestellung steht der Knopfblock **Drucken**, **PDF speichern** und **Per Mail senden**. Er steht bei jeder Bestellung.

- Das PDF `Bestellung-<Nummer>-<Lieferant>.pdf` zeigt Lieferant, Ansprechperson und Bestelldatum. „Lieferung an“ ist der Standort. Die „Erwartete Lieferung“ steht nur mit Lieferzeit beim Lieferanten.
- Das PDF zeigt die Positionen mit Menge, Einheit, Artikelnummer, Bezeichnung, Einzelpreis und Summe. Dazu kommen die Gesamtsumme netto und der Hinweis.
- Eine Bestellung behält die Währung des Standorts vom Anlegen. Wechselt der Standort die Währung, gilt ihr Preis beim Liefern nicht mehr.
- **Per Mail senden** fragt nach. Die Rückfrage hat die Mailadresse des Lieferanten, den Betreff „Bestellung <Nummer> vom <Datum>“ und einen Text mit Gruß. Die Mailadresse ist leer, wenn keine eingetragen ist.
- Nach **Senden** erscheint unten kurz „Gesendet an …“. Die Mail geht mit dem PDF im Anhang hinaus. Unter den Knöpfen steht der Vermerk „Gesendet am … an … von …“.
- Ein zweites Senden fügt eine zweite Zeile hinzu.
- Der Stand der Bestellung ändert sich dabei nicht: ein Entwurf bleibt Entwurf. Bestellt ist die Bestellung erst mit **Bestellen und senden** oder **Als bestellt markieren**.
- Für Vollmachten gilt dieselbe Regel wie bei **Bestellen und senden**. Fehlt die gültige Vollmacht „Bestellungen auslösen“, nennt die App den Grund. Dann geht keine Mail hinaus, siehe [Regelungen und Vollmachten](hilfe:regelungen-vollmachten#vollmacht).
- Ist beim Lieferanten keine Mailadresse eingetragen, bleibt das Feld **An** leer. Die Mailadresse ist dann einzutippen.

Wie die Knöpfe arbeiten: [Dokumente drucken, speichern und senden](hilfe:dokumente-drucken-speichern-senden).

## Selbst beim Lieferanten bestellen {#anlegen}

1. Im Reiter **Bestellen** auf **Bestellung anlegen** klicken.
2. Beim Entwurf auf **Bestelltext** klicken.
3. Auf **Kopieren** klicken.
4. Den Text selbst an den Lieferanten schicken.
5. Auf **Als bestellt markieren** klicken. AISPA Studio schickt dabei nichts hinaus.

AISPA Studio speichert geänderte Mengen vor dem Bestelltext und vor dem Markieren. Steht „Es ist nichts zu bestellen, oder dem Material fehlt der Lieferant.“, fehlt nichts. Oder dem Material ist kein Lieferant zugeordnet.

## Lieferung buchen {#lieferung}

1. Bei einer Bestellung mit dem Stand „bestellt“ oder „teilweise geliefert“ bei **Geliefert** die gelieferten Mengen eintragen.
   Vorbelegt ist die noch offene Menge.
   Die Menge 0 heißt: Diese Position kam nicht.
2. Optional je Position **Charge** und **Ablaufdatum** eintragen.
   Einmal den **Lieferschein** eintragen.
3. Auf **Lieferung buchen** klicken.

![Lager, Bestellung mit Feldern zur Lieferung und Bestelltext](images/app/verwaltung-lager-bestelltext.png)

AISPA Studio bucht jede Position als Wareneingang zum Bestellpreis ins Hauptlager des Standorts. Fehlt noch etwas, steht die Bestellung auf „teilweise geliefert“. Lädt das Lager neu, bleiben begonnene Eingaben stehen.

## Abschließen oder stornieren {#abschliessen}

- **Stornieren**: eine Bestellung ohne Lieferung verwerfen. AISPA Studio sagt beim Lieferanten nicht ab. Die Absage geht nur von Hand.
- **Abschließen**: nach einer Teillieferung, wenn der Rest nicht mehr kommt.

Beides fragt vorher nach.

## Gut zu wissen {#hinweise}

- Hat im Spa jemand eine Vollmacht **Bestellungen auslösen**, auch eine abgelaufene, gilt dann dies: Jede Rolle außer Inhaber und Manager braucht eine heute gültige Vollmacht. Das gilt zum Senden und zum Markieren als bestellt, siehe [Regelungen und Vollmachten](hilfe:regelungen-vollmachten#vollmacht).
- Hat jemand im Team die Zuständigkeit Lager, meldet der Kalender dieser Person den Bestellvorschlag. Die Leitung bekommt die Meldung dann nicht. Siehe [Zuständigkeiten und Zertifikate](hilfe:zustaendigkeiten-zertifikate#lager).
- Ändern geht nur bei Entwürfen. Eine Lieferung buchen geht erst, wenn die Bestellung als bestellt markiert ist.
- Der Bestellvorschlag zieht offene Bestellungen ab. Offene Bestellungen stehen im Bestand unter **Bestellt**.
- Bestellung und Lieferung gelten je Standort. Die Ware kommt ins Hauptlager. Von dort geht sie mit [Nachfüllen](hilfe:lager-nachfuellen) an die anderen Lagerorte.

Mehr dazu: [Lieferant](hilfe:lager#lieferant), [Mindestbestand](hilfe:lager#mindestbestand).
