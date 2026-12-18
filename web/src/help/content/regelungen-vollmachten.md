---
art: einstellung
bereich: Team
oberflaeche: verwaltung
rollen: inhaber, manager
seite: team
---
# Regelungen und Vollmachten

Hinweise, Sonderregelungen und Vollmachten stehen in der Windows-App auf der Karte einer Person unter **Verwaltung** › **Team**. Die Karte zeigt sie im Bereich **Lohn und Akte**, Abschnitt **Regelungen und Vollmachten**. Nur Inhaber und Manager sehen und ändern Hinweise, Sonderregelungen und Vollmachten. Was heute gilt, steht als Kennzeichen oben auf der Karte und in der Teamliste. Abgelaufene Einträge stehen im Abschnitt ausgegraut und zählen nicht mehr.

Bei einer ausgeschiedenen Person ist der Abschnitt nur lesbar.

Anlegen und Ändern öffnen das Formular in einer Seitenleiste. Der Hauptknopf heißt **Hinweis speichern**, **Sonderregelung speichern** oder **Vollmacht speichern**. **Verwerfen** schließt die Seitenleiste ohne zu speichern. Bei **Esc** oder Kreuz mit Eingaben fragt AISPA Studio „Änderungen speichern?“.

## Hinweis {#hinweis}

**Hinweis anlegen** hält einen kurzen Text fest. Unter **Sichtbar für** entweder **Nur Leitung** oder **Ganzes Team** wählen. **Als Symbol im Dienstplan und im Kalender zeigen** anhaken, wenn der Hinweis dort neben dem Namen stehen soll. Das Symbol zeigt den Hinweis als Tooltip. **Gültig von** und **Gültig bis** dürfen leer bleiben.

## Sonderregelung {#sonderregelung}

**Sonderregelung anlegen** bietet vier Arten:

- **Keine Termine nach Uhrzeit**: Die App warnt, wenn ein Dienst oder Termin nach dieser Uhrzeit endet.
- **Höchstens Stunden pro Tag**: Die App warnt, wenn die Dienste oder Termine eines Tages zusammen mehr ergeben.
- **Feste freie Wochentage**: Die App warnt, wenn ein Dienst oder Termin auf einem dieser Wochentage liegt.
- **Schutzfrist**: Die App warnt, wenn ein Dienst oder Termin im gültigen Zeitraum liegt.

Die Regelung warnt, sie sperrt nie.

- Beim Speichern im Tageseditor des Dienstplans nennt der Tageseditor die Regelung. **Trotzdem speichern** speichert den Tag.
- Beim Buchen im Kalender nennt die Warnung die Regelung. **Trotzdem buchen** bucht den Termin.
- Der Begleiter nennt die Regelung und bucht nicht. Das Buchen geht dann im Kalender.
- Das Verschieben gelingt trotzdem. Der Kalender zeigt die Warnung danach als Meldung.

Serien, Gruppenbuchungen, ohne Verbindung vorgemerkte Termine und **Wie Wochenarbeitszeit** prüft die App nicht.

### Grund {#grund}

Den **Grund** sehen nur Inhaber und Manager im Abschnitt. Die Warnungen beim Planen und Buchen nennen den Grund nicht, auch nicht für die Leitung.

## Vollmacht {#vollmacht}

**Vollmacht erteilen** wählt eine Vollmacht aus der festen Liste und den Zeitraum. Die Vollmacht gilt am Tag **Gültig bis** noch. Die App merkt sich, wer die Vollmacht erteilt hat. Eine Vollmacht gibt nie mehr, als die Rolle erlaubt.

Nur **Kassa-Storno** und **Bestellungen auslösen** prüft die App:

- Solange im Spa niemand eine Vollmacht dieser Art hat, gilt nur die Rolle.
- Gibt es eine Vollmacht dieser Art, auch eine abgelaufene, reicht die Rolle nicht mehr. Dann braucht jede Rolle außer Inhaber und Manager eine heute gültige Vollmacht. Sonst lehnt die App ab und nennt die abgelaufene Vollmacht.

Die übrigen Vollmachten zeigen nur, wer zuständig ist:

- Kassa-Abschluss
- Tresor
- Bankeinzahlung
- Schlüssel
- Lieferungen annehmen
- Vertretung der Leitung

## Wer darf was? {#wer-darf-was}

**Verwaltung** › **Team** › **Rechte und Zuständigkeiten** zeigt oben die Tabelle **Wer darf was, wer ist zuständig?**. Vollmachten und Zuständigkeiten stehen dort zusammen. Die Tabelle ist nach Themen geordnet (Kassa und Geld, Lager, Sicherheit und Vertretung, Weiteres). Jede Zeile hat drei Angaben:

- **Name und Hinweis**: Die Angabe nennt, wofür die Aufgabe da ist. Bei Zuständigkeiten steht dort auch das verlangte Zertifikat.
- **Wirkung**: „Schaltet frei“ heißt, die App prüft die Vollmacht zusätzlich zur Rolle (Kassa-Storno, Bestellungen auslösen). „Nur Aushang“ heißt, der Eintrag zeigt nur, wer zuständig ist. Zuständigkeiten, die in der App etwas tun, sagen es dort: „Warnt im Dienstplan“ beim Ersthelfer, „Erinnert an Bestellungen und Ablauf“ beim Lager.
- **Personen**: Die Zeile zeigt die eingetragenen Personen als Kennzeichen. Abgelaufene stehen ausgegraut mit „abgelaufen am …“. Wer sie erteilt hat und bis wann, steht im Hinweis am Kennzeichen.
- Steht niemand in der Zeile, zeigt ein Warnkennzeichen „Niemand eingetragen“.

**+ Person** trägt eine Person ein (ab heute, ohne Ende). Das Kreuz am Kennzeichen entfernt die Person nach Rückfrage. Dasselbe steht auf der Karte der Person unter **Regelungen und Vollmachten** oder **Zuständigkeiten**. An beiden Stellen ändert sich dasselbe. Befristung, Vertretung und Zertifikate pflegt die Karte.

Über der Tabelle zeigen die Filter **Alle**, **Unbesetzt** und **Schaltet etwas frei** jeweils die Zahl der Zeilen. Gibt es mehr als einen Standort, begrenzt die Standortauswahl im Kopf die Tabelle. Die Tabelle zeigt dann nur die Personen, die am gewählten Standort arbeiten. „Unbesetzt“ gilt dann für diesen Standort.

![Tabelle Wer darf was, wer ist zuständig? mit Themen, Wirkung und Personen](images/app/verwaltung-team-wer-darf-was.png)

## Verlauf {#verlauf}

Die Seitenleiste **Verlauf** (Knopf im Kopf der Karte) nennt unter **Regelungen und Vollmachten**, wer wann einen Eintrag angelegt, geändert oder gelöscht hat. Die Seitenleiste nennt nie den Inhalt.
