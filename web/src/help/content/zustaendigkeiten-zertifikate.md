---
art: einstellung
bereich: Team
oberflaeche: verwaltung, windows-app, handy
rollen: inhaber, manager
seite: verwaltung
stichwoerter: Zuständigkeit, Ersthelfer, Ersthelferin, Erste Hilfe, Sicherheitsvertrauensperson, Brandschutz, Hygiene, Lager, Zertifikat, Kurs, Nachweis, ablaufen, erneuern, Scan, Erinnerung, Vertretung
---
# Zuständigkeiten und Zertifikate

Zuständigkeiten zeigen, wer Ersthelferin ist und wer sich um das Lager kümmert. Zertifikate zeigen, wessen Erste-Hilfe-Kurs bald abläuft.

In der Windows-App liegt beides im Bereich **Verwaltung** › **Team**, an zwei Stellen:

- Auf der Karte einer Person im Bereich **Profil**, Abschnitt **Zuständigkeiten**.
- Für alle zusammen in der Ansicht **Rechte und Zuständigkeiten**. Die Tabelle **Wer darf was, wer ist zuständig?** zeigt dort, wer wofür zuständig ist. Darunter stehen **Zertifikate und Liste der Zuständigkeiten**.

Nur Inhaber und Manager sehen und ändern beides.

> Hinweis: Das Programm prüft keine Rechtsvorschrift. Wie viele Ersthelferinnen, Brandschutzbeauftragte oder Sicherheitsvertrauenspersonen ein Spa braucht, legt die Leitung selbst fest. Die App erinnert und warnt nur nach den Angaben in der Liste.

Eine Zuständigkeit gibt keine Rechte. Wer das Lager öffnen oder die Kassa abschließen darf, entscheiden weiter Rolle und Vollmachten. Die Rolle steht im Abschnitt **Zugang und Rolle**. Mehr zu den Vollmachten unter [Regelungen und Vollmachten](hilfe:regelungen-vollmachten).

![Abschnitt Zuständigkeiten im Bereich Profil auf der Karte von Lena Huber mit abgelaufenem Erste-Hilfe-Kurs](images/app/verwaltung-team-person-zustaendigkeiten.png)

## Auf der Karte einer Person {#person}

Der Abschnitt **Zuständigkeiten** zeigt zwei Listen. Bei einer ausgeschiedenen Person ist der Abschnitt nur zum Lesen.

Anlegen und Ändern öffnen das Formular in einer Seitenleiste. **Verwerfen** schließt die Seitenleiste ohne zu speichern. Bei **Esc** oder Kreuz mit Eingaben fragt AISPA Studio „Änderungen speichern?“.

### Zuständigkeit {#zustaendigkeit}

**Zuständigkeit hinzufügen** öffnet das Formular in einer Seitenleiste. Der Hauptknopf heißt **Zuständigkeit speichern**. Das Formular hat diese Felder:

- **Zuständigkeit**: ein Eintrag aus der Liste des Spas, zum Beispiel Ersthelfer, Lager oder Hygiene.
- **Gültig von** zeigt zuerst das heutige Datum. **Gültig bis** darf leer bleiben. Der Tag bei **Gültig bis** zählt noch mit.
- **Vertretung**: eine andere Person im Team. Die Vertretung bekommt die Lageraufgaben, wenn die zuständige Person laut Dienstplan abwesend ist.

Eine Zuständigkeit gilt für alle Standorte.

### Zertifikat {#zertifikat}

**Zertifikat hinzufügen** öffnet das Formular in einer Seitenleiste. Der Hauptknopf heißt **Zertifikat speichern**. Das Formular hat diese Felder:

- **Bezeichnung**: Die Liste schlägt die verlangten Zertifikate vor. Eine andere Bezeichnung geht auch.
- Ein Zertifikat erfüllt eine Zuständigkeit, wenn seine Bezeichnung dem verlangten Zertifikat gleicht. Groß- und Kleinschreibung zählen dabei nicht.
- **Ausgestellt am** und **Ausstellende Stelle** sind freiwillig.
- **Gültig bis**: Leer heißt unbefristet. Dann gibt es keine Erinnerung.
- **Erinnerungsfrist in Tagen**: Zuerst stehen dort 60 Tage. Erlaubt sind 1 bis 365 Tage.

### Erneuern {#erneuern}

**Erneuern** an einem Zertifikat öffnet ein neues Formular in der Seitenleiste. Darin stehen Bezeichnung, ausstellende Stelle und Erinnerungsfrist des alten Zertifikats. Das Ausstellungsdatum ist heute.

Das alte Zertifikat bleibt als Verlauf stehen. Sobald das neue ein späteres **Gültig bis** hat, endet die Erinnerung an das alte.

### Scan {#scan}

**Scan hinzufügen** lädt ein PDF, JPG oder PNG bis 5 MB zum Zertifikat. Der Scan liegt verschlüsselt in der Datenbank.

Ist der Schlüssel für vertrauliche Daten nicht eingerichtet, speichert AISPA Studio den Scan nicht. Das Zertifikat selbst speichert AISPA Studio dann schon.

**Scan speichern unter …** legt den Scan als Datei ab. **Scan entfernen** löscht den Scan.

### Warnung und Kennzeichen {#kennzeichen}

Ein Zertifikat in der Erinnerungsfrist zeigt „Läuft am … ab“ mit Warnsymbol. Ein abgelaufenes Zertifikat zeigt „Abgelaufen am …“ mit Warnsymbol.

Oben auf der Karte und in der Teamliste stehen die heute gültigen Zuständigkeiten als Kennzeichen. Fehlt das verlangte Zertifikat oder ist es abgelaufen, steht an beiden Stellen zuerst „Warnung: Ersthelfer – Erste-Hilfe-Kurs abgelaufen am 3.10.“.

## Wer ist wofür zuständig? {#uebersicht}

Die Tabelle **Wer darf was, wer ist zuständig?** zeigt, wer wofür zuständig ist. Die Tabelle steht oben in der Ansicht **Rechte und Zuständigkeiten**. Dort zeigt sie auch die Vollmachten und ist nach Themen geordnet.

- Steht niemand in einer Zeile, steht dort „Niemand eingetragen“.
- **+ Person** trägt jemanden ein. Das Kreuz am Kennzeichen entfernt die Person.
- Vertretung und Gültigkeit pflegt die Karte der Person.

Mehr dazu unter [Regelungen und Vollmachten](hilfe:regelungen-vollmachten#wer-darf-was).

Darunter steht der Abschnitt **Zertifikate und Liste der Zuständigkeiten**. Unter **Was läuft bald ab?** stehen nach Datum diese Zertifikate aktiver Personen:

- alle Zertifikate in der Erinnerungsfrist
- die abgelaufenen Zertifikate, die noch nicht erneuert sind

**Karte öffnen** neben einem Eintrag führt zu den Zuständigkeiten und Zertifikaten der Person. Dort ist das Erneuern des Zertifikats möglich.

![Abschnitt Zertifikate und Liste der Zuständigkeiten mit einem abgelaufenen Kurs und der Mindestzahl Ersthelfer](images/app/verwaltung-team-zustaendigkeiten.png)

## Liste der Zuständigkeiten {#liste}

Unter **Liste der Zuständigkeiten** pflegt die Leitung, welche Zuständigkeiten es im Spa gibt. Sieben Vorgaben sind von Anfang an da:

- Ersthelfer
- Sicherheitsvertrauensperson
- Lager
- Brandschutz
- Hygiene
- Kassa-Verantwortung
- Ausbildung

Die Leitung kann Vorgaben umbenennen und ausblenden, aber nicht löschen. **Eintrag hinzufügen** legt einen eigenen Eintrag an. **Speichern** oder **Strg+S** speichert die Liste.

### Verlangtes Zertifikat {#verlangtes-zertifikat}

Das **Verlangte Zertifikat** ist die Bezeichnung des Nachweises, den die Zuständigkeit braucht. Beim Ersthelfer ist das zum Beispiel „Erste-Hilfe-Kurs“. Fehlt der Nachweis einer zuständigen Person oder ist er abgelaufen, warnen Karte und Teamliste.

### Mindestzahl im Dienst {#mindestzahl}

Die **Mindestzahl im Dienst** gibt es nur beim Ersthelfer. Der Wert 1 steht zuerst im Feld. Der Wert 0 schaltet die Warnung ab. Die Warnung gilt erst, sobald mindestens eine Person als Ersthelfer eingetragen ist.

Beim Speichern eines Tages im Dienstplan zählt die App die Personen im Dienst am Standort. Es zählen nur Personen, die an diesem Tag als Ersthelfer zuständig sind. Dazu gehört ein gültiger Kurs.

Sind es weniger, warnt die Seite, zum Beispiel mit „Keine Ersthelferin im Dienst am Samstag, 7.11.“. **Trotzdem speichern** speichert den Tag. Trifft zugleich eine Sonderregelung zu, stehen beide Texte in derselben Warnung. Eine Sonderregelung ist eine Regel zur Arbeitszeit einer Person, zum Beispiel feste freie Wochentage. Mehr dazu unter [Dienst für einen Tag planen](hilfe:dienstplan-tag-planen#hinweise).

### Ausblenden {#ausblenden}

**Ausblenden** nimmt einen Eintrag aus der Auswahl im Formular und aus der Übersicht. Bestehende Zuständigkeiten bleiben gespeichert.

## Erinnerung {#erinnerung}

Ab „Gültig bis“ minus Erinnerungsfrist erinnert der Kalender mit einer Meldung, zum Beispiel „Erste-Hilfe-Kurs läuft am 31.12. ab“. Nach dem Ablauf heißt die Meldung „ist am … abgelaufen“. Die Meldung bleibt, bis einer dieser Fälle eintritt:

- Ein neueres Zertifikat gleicher Bezeichnung ist da.
- Die Person ist ausgeschieden.

Die Person selbst sieht ihre eigenen Erinnerungen im Kalender. In der Handy-App stehen diese Erinnerungen auf **Heute** unter **Erinnerungen**. Inhaber und Manager sehen die Erinnerungen aller aktiven Personen mit Namen. **Zur Personenkarte** führt zum Abschnitt **Zuständigkeiten** im Bereich **Profil**. Eine Mail oder Push-Nachricht gibt es nicht.

## Lager {#lager}

Für Bestellvorschläge eines Standorts gibt es eine Meldung im Kalender. Für bald ablaufende Chargen des Standorts gibt es eine eigene Meldung im Kalender. Jede Meldung geht an die Person, die heute als Lager zuständig ist. Ein Beispiel: „2 Materialien nachbestellen“.

Ist diese Person laut Dienstplan heute abwesend, geht die Meldung an ihre Vertretung. Hat niemand die Zuständigkeit Lager, geht die Meldung wie bisher an die Leitung des Standorts.

Den Knopf **Zum Lager** sieht nur, wer das Lager öffnen darf. Die Reiter **Aufgaben** und **Bestellen** im Lager bleiben für alle mit dem Recht dazu gleich. Mehr dazu unter [Bestellen und Lieferung buchen](hilfe:lager-bestellen) und [Bald ablaufende Chargen abarbeiten](hilfe:lager-ablauf-aufgaben).

## Verlauf {#verlauf}

Der Knopf für die Seitenleiste **Verlauf** steht im Kopf der Karte. Die Seitenleiste nennt unter **Zuständigkeiten und Zertifikate**, wer wann etwas angelegt, geändert oder gelöscht hat. Das gilt für Zuständigkeiten, Zertifikate und Scans. Den Inhalt nennt die Seitenleiste nie.
