---
art: seite
bereich: Lager
oberflaeche: verwaltung
rollen: inhaber, manager, leitung, rezeption
seite: verwaltung
stichwoerter: Lager, Bestand, Lagerbestand, Lagerort, Hauptlager, Material, Verbrauchsmaterial, Produkte, Warenwirtschaft, Bestellung, Mindestbestand, Ablaufdatum, Charge, nachfüllen, Schrank, Export, Excel, CSV, Bestand exportieren, Inventurliste, inventory, stock, warehouse, supplies
---
# Seite „Lager“

Das Lager zeigt je Standort den Bestand an Verbrauchsmaterial und Verkaufsprodukten. Es zeigt dazu Wert, geplanten Verbrauch und Bestellvorschlag, auf Wunsch je Lagerort (Hauptlager, Schrank eines Raums, Verkaufsregal).

Verbrauch durch Behandlungen und Verkäufe an der Kassa bucht AISPA Studio selbst. Wareneingang, Nachfüllen, Umbuchen, Korrektur und Inventur buchen Personen von Hand.

In der Windows-App steht das Lager unter „Verwaltung“ › „Lager“. Dort sind die Kennzahl-Kacheln und die Reiter **Zu tun**, **Bestand**, **Bestellen** und **Inventur** nativ. Dazu kommt die Seite **Einrichtung** mit **Lagerorte** und **Lieferanten**. Auch das Buchen von Lieferungen, die Bedarfsprüfung und **Charge zurückverfolgen** gibt es dort.

## Wer was sieht {#rechte}

**Rezeption**, an ihrem Standort:

- Sichtbar sind die Kacheln und **Zu tun**.
- Im Bestand sind die Ansichten **Material** und **Bewegungen** sichtbar.
- Im Reiter **Bestellen** ist die Bedarfsprüfung sichtbar, ohne Bestellvorschlag und Bestellungen.
- Über **Bewegung buchen** bucht die Rezeption Wareneingang, Nachfüllen, Umbuchen und Korrektur.

**Standortleitung**, an ihren eigenen Standorten, zusätzlich:

- Die Reiter **Bestellen** und **Inventur**.
- Im Bestand die Ansicht **Chargen**.
- Die **Einrichtung** mit **Lagerorte**.
- **Ausbuchen** ablaufender Chargen.

Mit dem Recht auf den Katalog kommen **Material anlegen** und in der **Einrichtung** die **Lieferanten** dazu.

**Inhaber**: alles an allen Standorten.

## Aufbau {#aufbau}

Oben stehen die Kennzahl-Kacheln. Die Kacheln sind in jedem Reiter sichtbar. Darunter stehen die vier Reiter **Zu tun**, **Bestand**, **Bestellen** und **Inventur**.

Rechts neben den Reitern stehen diese Elemente:

- Das Feld **Material suchen oder scannen**.
- Bei mehr als einem Standort die Auswahl **Standort**.
- **Exportieren**
- **Einrichtung**
- Das Fragezeichen.
- **Bewegung buchen**

Bei schmalem Fenster stehen diese Elemente in der Zeile darunter.

Im Bestand steht außerdem die Auswahl **Ansicht**. Daneben steht das Feld **Lagerort** („Alle Lagerorte“ zuerst). Das Feld gilt für Material und Bewegungen.

### Kacheln und Reiter {#kacheln-reiter}

- **Kacheln** über den Reitern: **Lagerwert**, **Nachbestellen**, **Unter Minimum** und **Chargen laufen ab**. Den Lagerwert und die Einkaufspreise sehen nur Personen mit dem Recht für den Standort. **Mehrverbrauch** kommt dazu, wenn eine Person „Berichte mit Beträgen“ hat und den Standort verwaltet.
- **Zu tun**: „Was ist zu tun“ mit Links und der Abschnitt **Verbrauch** (Soll und Ist). Mehr dazu: [Kacheln und „Zu tun“](hilfe:lager#uebersicht).
- **Bestand, Ansicht Material**: Material, Bestand mit Balken, „Reicht für“ und Status. Doppelklick oder **Enter** öffnet die übrigen Werte in der Seitenleiste. Im schmalen Fenster steht sie statt der Seite da, **Zurück** führt wieder hin. Über der Liste steht **Material anlegen**. Mehr dazu: [Bestand lesen](hilfe:lager#bestand).
- **Bestand, Ansicht Chargen**: bald ablaufende Chargen, die Abverkaufsliste und Abgelaufenes zum Ausbuchen.
- **Bestand, Ansicht Bewegungen**: alle Zu- und Abgänge im gewählten Zeitraum mit Art, Material, Lagerort, Menge, Preis und Grund. Darunter steht **Charge zurückverfolgen**.
- **Bestellen**: **Bedarfsprüfung**, Bestellvorschlag mit **Bestellung anlegen**. Entwürfe ändern und nach Bestätigung per Mail senden. Lieferungen kommen ins Hauptlager.
- **Inventur**: einen Lagerort zählen.

### Einrichtung {#einrichtung}

Der Knopf **Einrichtung** öffnet eine eigene Seite mit **Zurück**. Dort stehen zwei Teile:

- **Lagerorte**: Lagerorte anlegen und pflegen, mit Mindestmengen.
- **Lieferanten**: mit Kontakt, Lieferzeit, Mindestbestellwert und Bestellweg.

Wer beide Rechte hat, wählt oben zwischen **Lagerorte** und **Lieferanten**. Wer keines der beiden Rechte hat, sieht den Knopf nicht.

### Exportieren {#exportieren}

In der Kopfzeile öffnet **Exportieren** einen Dialog. Im Dialog stehen diese Auswahlen:

- **Inhalt**: Bestand je Lagerort, Lagerbewegungen, Bestellungen, Ablaufliste, Inventur, Lagerartikel oder Zählliste.
- **Dateityp**: Excel oder CSV (Textdatei mit einer Tabelle).
- Bei den Lagerbewegungen der Zeitraum, zuerst die letzten 30 Tage.
- Bei der Zählliste das Kästchen **Soll-Bestand mitliefern**.

Der Dialog steht zuerst auf dem Inhalt, der zum offenen Reiter passt. Die App merkt sich den Dateityp.

Die Zählliste gilt für den Lagerort, der oben im Feld **Lagerort** gewählt ist. Bei „Alle Lagerorte“ gilt sie für das Hauptlager.

Was es am Standort noch nicht gibt, ist gesperrt. Die Sperre nennt den Grund, zum Beispiel „Noch keine Zählung an diesem Standort“. Die Inventur nimmt die zuletzt eingereichte Zählung. Die Lagerartikel gelten für das ganze Spa. Nach dem Speichern steht unten „Gespeichert: …“ mit **Ordner öffnen**.

Den Knopf **Exportieren** sehen nur Inhaber und Manager. Jeder Export steht im Verlauf.

![Dialog „Lager exportieren“ mit sieben Inhalten, dem Dateityp Excel oder CSV und dem Knopf Exportieren](images/app/lager-exportieren.png)

### Geplanter Verbrauch {#geplanter-verbrauch}

Der geplante Verbrauch kommt aus der Rezeptur der Behandlungen. Er gilt für die gebuchten Termine der nächsten 14 Tage. Die Rezeptur steht auf der Seite „Kosten“.

## Abläufe {#ablaeufe}

- [Lagerorte anlegen und Mindestmengen festlegen](hilfe:lager-lagerorte)
- [Material anlegen](hilfe:lager-material-anlegen)
- [Lagerartikel aus Excel importieren](hilfe:lager-import-export)
- [Lieferanten pflegen](hilfe:lager-lieferanten)
- [Bald ablaufende Chargen abarbeiten](hilfe:lager-ablauf-aufgaben)
- [Wareneingang buchen](hilfe:lager-wareneingang-buchen)
- [Aus dem Hauptlager nachfüllen](hilfe:lager-nachfuellen)
- [Bestellen und Lieferung buchen](hilfe:lager-bestellen)
- [Inventur buchen](hilfe:lager-inventur)
- [Bruch, Schwund oder Abgelaufenes ausbuchen](hilfe:lager-korrektur-buchen)
- [An einen anderen Standort umbuchen](hilfe:lager-umbuchen)
