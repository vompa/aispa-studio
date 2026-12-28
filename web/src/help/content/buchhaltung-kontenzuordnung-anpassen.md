---
art: ablauf
bereich: Buchhaltung
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Kontenzuordnung, Konten ändern, Kontenrahmen, SKR03, EKR, Österreich, Schweiz, Verrechnungskonto, Kassakonto, Beraternummer, Mandantennummer, BU-Schlüssel, MWST-Code, umschlüsseln, zurücksetzen, chart of accounts, account mapping
---
# Kontenzuordnung anpassen

Die Kontenzuordnung legt fest, auf welche Konten der Buchhaltungsexport Geld, Verrechnung und Kassendifferenzen bucht. Dazu kommen die Angaben für DATEV und die Schweiz.

Die Zuordnung gilt als Standard oder für alle Kassen eines Landes.

## Zuordnung ändern {#aendern}

![Buchhaltung, Bereich Kontenzuordnung mit Gilt für und Feldern wie Kassa bar](images/app/verwaltung-buchhaltung.png)

1. **Buchhaltung** öffnen und zum Bereich **Kontenzuordnung** gehen.
2. Bei **Gilt für** wählen, wofür die Zuordnung gelten soll: **Standard (alle Länder)**, **Österreich**, **Deutschland** oder **Schweiz**.
3. Die Konten mit der Steuerberatung abstimmen und eintragen, zum Beispiel **Kassa bar** oder **Verrechnungskonto Kassa**.
4. Bei Bedarf die DATEV-Angaben, die **MWST-Codes Schweiz je Satz (z. B. 8.1=UN81)** oder **Erlöskonten umschlüsseln (z. B. 4000=3400)** ausfüllen.
5. **Speichern** anklicken. Neben den Knöpfen erscheint kurz „Gespeichert“.

## Eigene Zuordnung eines Landes entfernen {#zuruecksetzen}

1. Bei **Gilt für** das Land wählen.
2. **Auf Standard zurücksetzen** anklicken. Die Rückfrage nennt das Land.
   Mit **Zurücksetzen** bestätigen. Mit **Abbrechen** bleibt die Zuordnung bestehen.
   Nach dem Bestätigen erscheint unten kurz „Eigene Zuordnung entfernt, es gilt der Standard“.

Der Knopf erscheint nur, wenn das Land eine eigene Zuordnung hat.

## Gut zu wissen {#hinweise}

- Speichern und zurücksetzen dürfen nur Inhaber und Manager. Alle anderen sehen die Zuordnung und den Satz „Ändern kann nur der Inhaber, weil die Zuordnung für alle Standorte eines Landes gilt.“
- Hat ein Land noch keine eigene Zuordnung, zeigt die Seite den Standard. Erst **Speichern** legt die eigene an.
- Die Vorgaben entsprechen dem deutschen Kontenrahmen SKR03. Für Österreich und die Schweiz die Vorgaben anpassen.
- Alle Felder im Einzelnen: [Buchhaltung, Kontenzuordnung](hilfe:buchhaltung#kontenzuordnung), BU-Schlüssel unter [DATEV-BU-Schlüssel je Steuersatz](hilfe:buchhaltung#datev-bu-schluessel).
