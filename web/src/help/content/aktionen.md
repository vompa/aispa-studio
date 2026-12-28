---
art: einstellung
bereich: Aktionen
oberflaeche: verwaltung
rollen: leitung, inhaber
seite: verwaltung
stichwoerter: Aktion, Aktionen, Rabattaktion, Angebot, Sonderangebot, Rabatt, Prozent, Betrag, Herbstaktion, Zeitraum, pausieren, archivieren, laufende Aktionen, kurzfristig, Last Minute, schwache Zeiten, ruhige Zeiten, Wochenraster, Vorlauf, Gästepreis, promotion, offer, discount, campaign, sale, last minute, off-peak
---
# Aktionen

Eine Aktion ist ein Rabatt auf Behandlungen oder Pakete, an allen oder an ausgewählten Standorten.

Es gibt drei Arten: **Befristet**, **Kurzfristig frei** und **Schwache Zeiten**. Was sie bedeuten, steht unter [Art](#art). Die Kassa schlägt eine laufende Aktion vor, wenn eine passende Behandlung auf der Rechnung steht. Den Rabatt setzt die Kassa erst, wenn jemand auf **Anwenden** klickt. Der Beleg nennt dann den Namen der Aktion.

Die Aktion legt nur den Rabatt fest. Buchung, Steuer und Signatur laufen wie bei jedem Verkauf über den Beleg: [Aktion an der Kassa anwenden](hilfe:kassa-aktion-anwenden).

Inhaber, Manager und Standortleitung dürfen Aktionen verwalten. Das Recht heißt „Katalog pflegen“. Die Standortleitung sieht und ändert nur Aktionen ihrer eigenen Standorte. Sie legt keine Aktion für alle Standorte an.

Alle Zugänge kennen die laufenden Aktionen eines Standorts, weil Kassa und Assistent sie brauchen. Der Assistent beantwortet damit „Welche Rabatte oder Aktionen laufen gerade?“.

## Aktionen verwalten {#aktionen}

1. In der Windows-App unter „Verwaltung“ **Aktionen** öffnen.
2. Die Liste zeigt bei jeder Aktion die Art und den Zustand. Der Zustand ist Läuft, Geplant, Pausiert oder Abgelaufen.
   Archivierte Aktionen erscheinen erst, wenn **Archivierte anzeigen** unter der Liste eingeschaltet ist.
3. Links eine Aktion wählen oder oben auf **Neue Aktion** klicken.
   Rechts die Eingabefelder ausfüllen und auf **Speichern** klicken oder Strg+S drücken. Neben den Knöpfen erscheint kurz „Gespeichert“.

![Aktionen in der Windows-App: Liste mit Art und Zustand, rechts eine befristete Aktion](images/app/verwaltung-aktionen.png)

Der heutige Tag am Standort entscheidet, ob eine Aktion läuft. **Pausiert** ist eine Aktion, die jemand angehalten hat und die noch nicht abgelaufen ist. **Abgelaufen** ist sie am Tag nach ihrem Ende.

Im Menü **⋯** im Kopf der Aktion stehen **Pausieren** oder **Fortsetzen** und **Archivieren**. Bei einer archivierten Aktion holt der Knopf **Zurückholen** sie zurück.

AISPA Studio löscht nie eine Aktion. Abgelaufene und archivierte Aktionen bleiben als Verlauf erhalten. Sie laufen nur nicht mehr und stehen nicht mehr an der Kassa. Bereits gegebene Rabatte auf Belegen ändern sich dadurch nicht.

## Aktion {#aktion}

- **Name**: Der Name ist kurz. Er hat höchstens 40 Zeichen und steht auf dem Beleg, zum Beispiel „Aktion Herbst 10 %“. Pflichtfeld. Unter den nicht archivierten Aktionen gibt es jeden Namen nur einmal.
- **Gästetext**: Ein kurzer Satz für Gäste und den Assistenten mit höchstens 200 Zeichen, zum Beispiel „10 % auf alle Massagen im Oktober“. Pflichtfeld.

## Art {#art}

- **Befristet**: Der Rabatt gilt an jedem Tag des Zeitraums, zum Beispiel „Herbst: 10 % auf alle Massagen bis Ende Oktober“.
- **Kurzfristig frei**: Der Rabatt gilt für Termine, die jemand höchstens so viele Stunden vor Beginn bucht. Die Stunden stehen bei **Vorlauf (Stunden)** und sind 1 bis 168, also höchstens eine Woche. Bei 24 bekommt ein Termin um 10 Uhr den Rabatt. Das gilt, wenn jemand ihn am Vortag um 10 Uhr oder später bucht.
- **Schwache Zeiten**: Der Rabatt gilt für Termine, die in einem abgehakten Feld des Wochenrasters beginnen. Mindestens ein Feld abhaken. Alle Felder einer Aktion haben denselben Rabatt. Für einen anderen Rabatt eine zweite Aktion anlegen.

Das Wochenraster hat für jeden Wochentag drei Felder, jeweils in der Zeit des Standorts:

- Vormittag: bis 12 Uhr.
- Nachmittag: 12 bis 17 Uhr.
- Abend: ab 17 Uhr.


![Schwache Zeiten mit Wochenraster und Vorschau des Gästepreises](images/app/verwaltung-aktionen-schwache-zeiten.png)

Rechts neben den Eingabefeldern steht **So sieht es der Gast**. Dort steht ein Beispieltermin, an dem die Aktion gilt. Für die ersten Behandlungen stehen dort der Preis und der Preis mit Rabatt.

Die Vorschau rechnet wie die Kassa. Sie ändert sich bei jeder Eingabe, auch vor dem Speichern.

In der Online-Buchung sehen Gäste weiter den vollen Preis. Den Rabatt gibt es an der Kassa.

## Rabatt {#rabatt}

Entweder **Prozent** oder **Betrag**, nie beides.

- **Prozent**: Prozent vom Preis der Position (eine Zeile der Rechnung), zwischen 0,01 und 99,99. Die Kassa rundet auf Cent.
- **Betrag**: Ein fester Betrag je Position, nicht je Stück. Je Position heißt: je Behandlung oder je Paket. Manchmal ist der Betrag nicht kleiner als der Preis der Position. Dann schlägt die Kassa die Aktion für diese Position nicht vor.

Der Beleg nennt immer den Prozentsatz, auch bei einem Betrag. Ein Beispiel ist „Aktion Fünfer 6,3 %“, wenn 5 € von 79 € abgehen.

## Zeitraum {#zeitraum}

**Von** und **Bis** sind Kalendertage am Standort. Beide Tage zählen mit. Das Ende darf nicht vor dem Beginn liegen.

Bei **Kurzfristig frei** und **Schwache Zeiten** ist das der Zeitraum, in dem die Regel gilt. Eine neue Aktion dieser Arten läuft zunächst ein Jahr.

Ist **Aktiv** ausgeschaltet, ist die Aktion pausiert. Die Kassa schlägt sie dann nicht vor, bis jemand sie wieder einschaltet.

## Gilt für {#gilt-fuer}

- **Alle Behandlungen**: Jede Behandlung, die als Termin auf der Rechnung steht.
- **Ausgewählte Behandlungen**: Nur die Behandlungen, die jemand unter **Behandlung hinzufügen** wählt. Dort den Namen eintippen und aus der Liste wählen. Das Kreuz entfernt eine Behandlung wieder.
- **Pakete ausgewählter Behandlungen**: Der Verkauf eines Pakets (Mehrfachkarte, zum Beispiel 10er-Block) dieser Behandlungen. Der Rabatt senkt den Paketpreis. Der Gutschein trägt den bezahlten Wert.
- Pakete ausgewählter Behandlungen gibt es nur bei befristeten Aktionen. Die beiden anderen Arten sind an den Termin gebunden.

Keine Aktion wirkt auf diese Dinge:

- Gutscheine mit einem Wert
- Anzahlungen
- Artikel
- Eintritte

Positionen, die schon einen Rabatt haben, bekommen keine Aktion dazu. Das gilt für einen Kundenrabatt, einen von Hand gegebenen Rabatt und eine andere Aktion. Rabatte stapeln sich nicht.

Passen mehrere Aktionen, schlägt die Kassa die mit dem höheren Rabatt zuerst vor.

## Standorte {#standorte}

Wählbar sind **Alle Standorte** oder **Ausgewählte Standorte**, mit einem Häkchen je Standort. Aktionen für alle Standorte legt nur der Inhaber an.
