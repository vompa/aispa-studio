---
art: seite
bereich: Verwaltung
oberflaeche: windows-app
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Verwaltung, Admin, Administration, Einstellungen, Stammdaten, Zugänge, Dienstplan, Zeiten, Lager, Kosten, Buchhaltung, Lohn, Backoffice, settings, admin area, wo finde ich
---
# Seite „Verwaltung“ in der Windows-App

Unter „Verwaltung“ liegen in der Windows-App alle Verwaltungen: Betrieb, Behandlungen, Aktionen, Team mit Dienstplan und Zeiten, Lager, Kassa und Geld, Kontakt und Zahlen.

Alle Seiten der Verwaltung sind Teil der App. Einen Browser braucht die Verwaltung nicht. Die Verwaltung arbeitet mit dem Zugang, mit dem die Person in der App angemeldet ist.

## Der Weg zur Verwaltung {#hinkommen}

1. Links in der Leiste auf **Verwaltung** klicken. Der Eintrag steht über **Hilfe**, unter den Empfangsbereichen.
2. Der Balken zeigt die Gruppen, die der eigene Zugang sehen darf. Die Gruppen heißen **Betrieb**, **Behandlungen**, **Aktionen**, **Team**, **Lager**, **Kassa & Geld**, **Kontakt** und **Zahlen**.
3. Eine Gruppe anklicken. Hat die Gruppe mehrere Seiten, erscheinen diese als Reiter. Ein Beispiel sind unter **Betrieb** die **Firmendaten** und die **Schließzeiten**.

Beim Öffnen ist die erste erlaubte Seite gewählt. Kehrt eine Person zu einer Gruppe zurück, steht wieder die zuletzt gewählte Seite da.

![Verwaltung in der Windows-App](images/app/verwaltung.png)

### Tastatur und schmales Fenster {#tastatur}

Ein Tastenkürzel für die Verwaltung gibt es nicht. Der Balken ist mit der Tabulatortaste ein Halt. Dann gilt:

- Die Pfeiltasten gehen zum nächsten Eintrag.
- Enter oder die Leertaste öffnet den Eintrag.
- F6 springt zwischen der Leiste der App, Balken, Reitern und Seite.

Reicht die Breite des Fensters nicht, stehen die übrigen Einträge im Menü **Mehr**. Ist dort einer gewählt, zeigt das Menü ihn mit einem Punkt.

## Welche Bereiche wer sieht {#bereiche}

Der Balken zeigt nur, was die eigene Rolle darf. Eine Gruppe ohne erlaubte Seite fehlt. Die Reihenfolge ist immer dieselbe:

- **Betrieb**: Die Firmendaten gibt es nur für Inhaber und Manager. Standorte & Räume und Schließzeiten mit den Raumsperren gibt es auch für die Standortleitung. Das Gleiche gilt für Kalender-Abos und Handbuch. Mehr dazu: [Einrichtung des Spas](hilfe:seite-masterdata).
- **Behandlungen** und **Aktionen**: je eine Gruppe mit einer Seite, für Inhaber, Manager und Standortleitung.

### Team {#bereich-team}

**Team**: alle Rollen mit einer der Ansichten.

- Eine Leiste über der Fläche schaltet zwischen diesen Ansichten um: Personen, Wochenplan, Zeiten, Lohn sowie Rechte und Zuständigkeiten.
- Die Anträge öffnen im Wochenplan als Seitenleiste.
- Die Personenkarte hat oben Kennzahl-Kacheln. Darunter stehen die Bereiche Profil, Arbeitszeit sowie Lohn und Akte.
- Der Verlauf öffnet über einen Knopf im Kopf der Karte als Seitenleiste.
- „Zugänge“, „Qualifikationen“, „Dienstplan“ und „Zeiten“ gibt es in der App nicht mehr als eigene Bereiche. Mehr dazu: [Team](hilfe:team), [Zugänge](hilfe:zugaenge), [Seite „Dienstplan“](hilfe:seite-roster) und [Seite „Zeiten“](hilfe:seite-time).

Für drei Ansichten gilt:

- **Wochenplan**: alle Rollen. Planen dürfen nur Inhaber, Manager und Standortleitung.
- **Zeiten**: Inhaber, Manager und Standortleitung ändern, das Backoffice liest.
- **Lohn**: Inhaber und Manager ändern, das Backoffice liest. Der Lohn steht als Abschnitt im Bereich **Lohn und Akte** der Personenkarte. Mehr dazu: [Lohn](hilfe:lohn).

### Weitere Bereiche {#bereich-weitere}

- **Lager**: Inhaber, Manager, Standortleitung und Rezeption. Die Rezeption sieht den Bestand nur an. Mehr dazu: [Seite „Lager“](hilfe:seite-stock).
- **Kassa & Geld**: Kassa und Zahlungen gibt es nur für Inhaber und Manager. Kosten und Buchhaltung gibt es für Inhaber, Manager und Backoffice. Andere Rollen brauchen das einzeln vergebene Recht „Berichte mit Beträgen“. Mehr dazu: [Seite „Kosten“](hilfe:seite-costs) und [Buchhaltung](hilfe:buchhaltung).
- **Kontakt**: Erinnerungen, Postfach & Nummern und KI gibt es nur für Inhaber und Manager.
- **Zahlen**: Berichte und Betriebsinfo für alle Rollen. Jede Rolle hat ihre eigenen Auswertungen. Mehr dazu: [Seite „Berichte“](hilfe:seite-reports).

Eine Standortleitung sieht in jedem Bereich nur ihre eigenen Standorte. Was eine Rolle darf, steht unter [Rollen und was sie dürfen](hilfe:zugaenge#rollen).

## Wenn eine Seite nicht aufgeht {#nicht-erreichbar}

- Die Meldung „Diese Maske lässt sich mit der eigenen Rolle nicht öffnen. Das Recht vergibt die Leitung im Bereich „Team“.“ erscheint nach einem Sprung über einen Link, etwa aus einer Antwort des Assistenten. Der Link führt zu einer Seite, die die eigene Rolle nicht sieht.
- Bei dieser Meldung zeigt die App stattdessen die erste Seite, die die Rolle öffnen darf. Der Hinweis steht über der Seite.
- Den Hinweis über der Seite kann die Person schließen. Der Hinweis verschwindet mit dem nächsten Wechsel.
- Die Meldung „Diese Stelle gibt es in der Windows-App nicht. Die passende Maske oben im Balken der Verwaltung wählen.“ erscheint, wenn es das Ziel des Links nicht gibt. Auch dann öffnet die erste erlaubte Seite.
- Hat der Zugang gar keine Seite, bleibt die App auf der aktuellen Seite. Unten zeigt die App die Meldung „Diese Maske braucht ein Recht, das die Leitung vergibt“ oder „Diese Stelle gibt es in der Windows-App nicht“.
- Die Rolle prüft die Person mit Verwaltungsrecht unter **Verwaltung** › **Team**, Bereich **Profil**, Abschnitt **Zugang und Rolle**. Mehr dazu: [Rollen und was sie dürfen](hilfe:zugaenge#rollen).
- Ohne Verbindung speichert die App keine Eingaben der Verwaltung. Kalender, Kunden und Vormerken gehen weiter.

Links auf fremde Seiten öffnen sich im normalen Browser, nicht in der App. Ein Beispiel ist die Einrichtung bei Stripe. Kalender, Anfragen, Geräte und Anmeldung haben eigene Einträge in der linken Leiste. Wer Code für die Windows-App oder einen Passkey braucht, findet die Seite „Anmelden“ im Browser. Mehr dazu: [Seite „Anmelden“ im Browser](hilfe:anmelden-web).

## Abläufe {#ablaeufe}

- [Person einladen](hilfe:zugaenge-person-einladen)
- [Behandlung anlegen](hilfe:stammdaten-behandlung-anlegen)
- [Dienstplan für einen Tag planen](hilfe:dienstplan-tag-planen)
- [Urlaub oder Krankenstand eintragen](hilfe:dienstplan-abwesenheit-eintragen)
- [Arbeitszeit nachtragen](hilfe:zeiten-nachtragen)
- [Wareneingang buchen](hilfe:lager-wareneingang-buchen)
- [Vollkosten einer Behandlung ansehen](hilfe:kosten-vollkosten-ansehen)
