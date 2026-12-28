---
art: ablauf
bereich: Berichte
oberflaeche: verwaltung
rollen: rezeption, leitung, inhaber, manager
seite: verwaltung
stichwoerter: Tagesstart, Morgen, Briefing, Tagesüberblick, Übersicht, was steht heute an, Handlungsbedarf, Personal, wer ist da, Krankenstand, Erstbesuch, Geburtstag, gesperrte Räume, Anfangsbestand, KI-Zusammenfassung, morning briefing, daily overview
---
# Tagesstart lesen

Der Reiter „Tagesstart“ fasst für die Rezeption einen Tag an einem Standort zusammen. Er zeigt, was ansteht und wo etwas zu tun ist.

## Tagesstart öffnen {#oeffnen}

1. In der Windows-App unter „Verwaltung“ **Zahlen** öffnen und den Reiter **Tagesstart** wählen. Wer Berichte sehen darf, landet zuerst bei **Berichte**. Für alle anderen ist **Tagesstart** schon gewählt.
2. **Standort** und **Datum** wählen. Beide stehen im Kopf der Seite. Vorbelegt ist heute.

![Tagesstart der Rezeption](images/app/verwaltung-berichte-tagesstart.png)

## Was der Tagesstart zeigt {#inhalt}

- **Status**: ein Satz zuerst. „Nichts Dringendes offen“ heißt, dass nichts zu tun ist. Sonst steht dort zum Beispiel „2 Punkte brauchen Aufmerksamkeit“ als Warnung.
- Die Punkte folgen darunter. Das sind Termine, bei denen die Person keinen Dienst hat. Dazu kommen Erstbesuche ohne Gesundheitsfragebogen und abgeschlossene Termine von gestern, die noch nicht abgerechnet sind.
- **Werte**: eine Zeile mit Behandlungen, Auslastung, im Dienst und abwesend.
- **Personal**: jede Person als Zeitleiste von der Öffnung bis zum Schluss. Die Balken sind die Dienstzeiten. Die Zeiten stehen daneben als Text. Bei Abwesenden steht statt der Leiste der Grund, zum Beispiel „Urlaub“.
- **Gäste**: Erstbesuche und Geburtstage.
- **Räume und Geräte**: was zu welcher Zeit gesperrt ist und warum.
- **Kassa**: der Anfangsbestand laut letztem Abschluss als Wert, bei einer Kassa ohne Abschluss „kein Abschluss“. Warnungen der Kassa stehen darunter als Warnung, zum Beispiel zur Signatur (der vorgeschriebene Prüfcode auf jedem Beleg).
- **Wichtig laut Handbuch**: Einträge des [Rezeptionshandbuchs](hilfe:handbuch), die als „wichtig – am Tagesstart erinnern“ markiert sind und an diesem Wochentag gelten.
- **Bereitstellen**: die Summen des Tages, zum Beispiel „6 × Früchteteller: 11:20, 12:40 …“. Darunter steht je Termin eine Zeile mit Uhrzeit, Gast, Raum und Wunsch des Gastes. Ein Beispiel ist die Teesorte.
- Bei **Bereitstellen** mit einem Häkchen abhaken. AISPA Studio speichert Person und Zeit.
- Wo ein Gesundheitsfragebogen vorliegt, steht bei **Bereitstellen** „Anamnese beachten“, nie sein Inhalt. Das Einrichten steht unter [Behandlungen, Zum Termin bereitstellen](hilfe:behandlungen#zum-termin-bereitstellen).

## Mit KI-Zusammenfassung {#ki}

Ist die KI eingerichtet, erscheint oben zusätzlich eine kurze Zusammenfassung in zwei oder drei Sätzen. Solange die Zusammenfassung entsteht, steht dort „Die KI fasst den Tag zusammen …“. Darunter steht immer „Von der KI aus den Angaben unten zusammengefasst. Maßgeblich sind die Angaben selbst.“

- Die KI rechnet nichts. AISPA Studio verwirft eine Zusammenfassung mit Zahlen, die nicht in den Angaben stehen.
- Gesundheitsdaten bekommt die KI nicht zu sehen.
- Namen von Gästen bekommt die KI nicht. Die Angaben unten nennen sie weiterhin.
- Von Abwesenden erfährt die KI nur „abwesend“, nicht den Grund.
- Ändert sich etwas am Tag, schreibt die KI die Zusammenfassung neu. Beispiele sind ein neuer Termin oder eine Krankmeldung.

## Gut zu wissen {#hinweise}

- Den Reiter sehen Rezeption, Standortleitung, Manager und Inhaber. Therapeut:innen und das Backoffice sehen ihn nicht.
- Eine Frage wie „Was steht heute an?“ beantwortet auch der [KI-Assistent](hilfe:ki-assistent-fragen).
