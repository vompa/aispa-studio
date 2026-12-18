---
art: erklaerung
bereich: Kosten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: wie gerechnet, Berechnung, Formel, Vollkosten, Marge, Material, Personal, Raum, Raumpflege, Gemeinkosten, Mietanteil, Stundensatz, Öffnungsminuten, how costs are calculated, calculation
---
# Wie die Vollkosten gerechnet werden

Hier steht, wie AISPA Studio die Vollkosten je Behandlung rechnet. Die Tabelle selbst beschreibt [Vollkosten pro Behandlung](hilfe:kosten#berechnung).

## So wird gerechnet {#rechnung}

Die Vollkosten (alle Kosten einer Behandlung) je Termin sind die Summe aus fünf Teilen. AISPA Studio rundet jeden Teil auf Cent:

1. **Material**: Menge mal Preis je Einheit aller Zeilen im Bereich „Material“ der Behandlung.
  Der Bereich liegt in den Stammdaten (die festen Angaben des Betriebs). In der Windows-App ist das die Gruppe „Material je Termin“ im Bereich „Durchführung“.
2. **Personal**: Vorbereitung, Dauer und Nachbereitung der Behandlung zum Stundensatz, geteilt durch die „Produktive Arbeitszeit (%)“.
   - Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden.
   - Die Minuten stehen in den Stammdaten unter „Behandlungen“.
   - Eine Einwirkzeit der Behandlung zählt nicht als Personalzeit. In der Einwirkzeit ist die Person frei und der Raum belegt.
3. **Raum**: die Raumminuten zum Mietanteil je Minute.
  Raumminuten sind Vorbereitung, Dauer, Nachbereitung und die Raumpflege des Raums. Eine Einwirkzeit zählt voll mit, weil der Raum belegt bleibt.
4. **Raumpflege**: die Minuten für die Raumpflege zum Satz „Raumpflege pro Stunde“ plus das „Pflegematerial je Reinigung“ des Raums.
  Punkt 3 rechnet für diese Minuten nur die Miete. Punkt 4 rechnet Lohn und Material der Reinigung. Miete und Lohn der Raumpflege sind zwei verschiedene Kosten.
5. **Gemeinkosten**: die Raumminuten zum Gemeinkostensatz je Minute. Gemeinkosten sind Kosten des ganzen Betriebs, zum Beispiel Energie und Versicherung.

So kommen die Sätze zustande:

- **Öffnungsminuten**: für jeden Kalendertag des gewählten Monats die Öffnungszeiten seines Wochentags, zusammengezählt. Die Zahl steht über der Tabelle als „Öffnungsstunden je Raum im Monat“.
- **Nutzbare Minuten je Raum**: Öffnungsminuten mal „Geplante Raumauslastung (%)“.
- **Mietanteil je Minute**: „Miete und Nebenkosten pro Monat“ geteilt durch die nutzbaren Minuten. Passt eine Behandlung in mehrere Räume, gilt der Durchschnitt dieser Räume. Gleiches gilt für Raumpflege-Minuten und Pflegematerial.
- **Gemeinkostensatz je Minute**: „Gemeinkosten pro Monat“ geteilt durch die nutzbaren Minuten aller aktiven Räume des Standorts zusammen.
- **Stundensatz Personal**: der Durchschnitt der Stundensätze aller aktiven Personen mit Arbeitszeiten am Standort. Die Personen müssen alle Qualifikationen der Behandlung mitbringen. Wer keinen eigenen Satz hat, zählt mit dem „Standard-Stundensatz Personal“. Passt niemand, gilt der Standardsatz.
- Die Rechnung einer Behandlung zeigt diesen Satz nur Personen, die die [Stundensätze je Person](hilfe:kosten#personal) sehen. Sonst stehen dort nur Minuten und Betrag.
