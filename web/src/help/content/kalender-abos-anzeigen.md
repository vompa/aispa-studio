---
art: ablauf
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, therapeut, leitung, inhaber
seite: kalender
stichwoerter: Kalender-Abo, Abo, Feiertag, Feiertage, Schulferien, Ferien, Hinweis, ausblenden, einblenden, zeigen, Chip Kalender, Falsch melden, Datumstitel, Tooltip, Stand, Quelle, calendar subscription, hide holidays
---
# Kalender-Abos im Kalender ansehen

Der Kalender zeigt Feiertage, Schulferien und Hinweise aus den [Kalender-Abos](hilfe:kalender-abos) des Spas. Die Einträge stehen an dem Tag, an dem sie gelten.

Jede Person stellt für sich ein, welche Abos sie im Kalender sehen will. Diese Einstellung ändert nur die Anzeige für diese Person. Öffnungszeiten, Buchung und Antworten des Assistenten bleiben gleich.

## Feiertag im Datum {#datum}

Ein gesetzlicher Feiertag steht im Titel des Tages. Das ist in der Team- und der Raumansicht gleich. Ein Beispiel ist **Montag, 26. Oktober 2026 · Nationalfeiertag**. Mehrere Einträge trennt „ · “. Ist der Platz knapp, kürzt der Kalender den Titel.

![Kalenderkopf: Feiertag hinter dem Datum, daneben der Chip Kalender](images/app/kalender-abos-titel.png)

Ein **Tooltip** (Hinweis, wenn die Maus darauf steht) am Datum nennt alles vollständig mit Quelle und Stand. Er nennt, woher der Eintrag kommt („Feiertagsregeln Österreich, Wien“ oder „Abo ‚Feiertage Salzburg‘“). Er nennt auch, wann AISPA Studio das Abo zuletzt abgerufen hat („Stand gestern“).

Schulferien, Hinweise und Sonstiges stehen **nicht im Titel**. Sie stehen im Tooltip am Datum und im Tagesüberblick. Heute stehen sie in der Leiste **Jetzt** unter **Tag**. An anderen Tagen gilt: Ein Klick auf den Zähler in der Kopfzeile („17 Termine · 2 da“) zeigt oben die Zeile **Heute:**. Ein Beispiel ist „Heute: Nationalfeiertag · Herbstferien bis 2.11.“. Die Spalten und Köpfe der Räume bleiben unverändert.

Ein Feiertag sperrt den Tag nicht. Buchen geht wie bisher. Der Titel gibt nur einen Hinweis.

## Abos ein- oder ausblenden {#zeigen}

1. In der zweiten Zeile der Kopfzeile auf den Chip **Kalender** klicken.
2. In der Liste bei einem Abo den Schalter **Zeigen** umlegen. Der Schalter wirkt sofort. Neuladen ist nicht nötig.

![Chip Kalender mit der Liste der Abos, Schaltern Zeigen und Aktiv für alle](images/app/kalender-abos-liste.png)

Die Liste nennt zu jedem Abo:

- den Namen
- die Art (Feiertage, Schulferien, Hinweise)
- den Stand des letzten Abrufs
- bei einem fehlgeschlagenen Abruf den Grund

Sind Abos ausgeblendet, trägt der Chip **Kalender** einen kleinen Punkt. Der Feiertag aus den Feiertagsregeln des Programms bleibt auch bei ausgeblendetem Abo im Titel stehen.

Bei Abos für gesetzliche Feiertage steht der Hinweis „Nur zur Information, ändert keine Buchung; aktiv/inaktiv nur Leitung“. Ausblenden gilt nur für die eigene Person. Die Leitung bestimmt, ob das Abo überhaupt gilt.

Die Leitung (Inhaber, Manager, Standortleitung) sieht bei jedem Abo zusätzlich den Schalter **Aktiv (für alle)**. Ist das Abo ausgeschaltet, gilt es für niemanden mehr. Abos anlegen und ausführlich bearbeiten geht in der Windows-App unter **Verwaltung** › **Betrieb** › **Kalender-Abos**. Mehr dazu unter [Kalender-Abos](hilfe:kalender-abos). Auf dieser Seite steht auch der Haken **Im Kalender zeigen**. Er schaltet dasselbe um wie der Schalter **Zeigen**.

## Falsch melden {#falsch-melden}

Stimmt ein Tag eines Abos nicht, geht eine Meldung an die Leitung. Zum Beispiel ist am angezeigten Feiertag geschlossen oder geöffnet. Die Meldung geht so:

1. Im Chip **Kalender** bei dem Abo auf **Falsch melden** klicken.
2. Den **Grund** eintragen (3 bis 300 Zeichen). Die Meldung betrifft den Tag, der im Kalender angezeigt ist. Der Tag steht im Text der Rückfrage.
3. Auf **Melden** klicken.

![Rückfrage Falsch melden mit dem Feld Grund](images/app/kalender-abos-falsch-melden-dialog.png)

Das Abo ändert sich dadurch nicht. Die Leitung bekommt eine Meldung in der Seitenleiste [Meldungen](hilfe:kalender-meldungen). Die Meldung nennt Tag und Grund. Die Leitung entscheidet in der Verwaltung, was geschieht:

- Sie schaltet das Abo aus.
- Sie [ignoriert](hilfe:kalender-abos#widersprueche) den Tag.
- Sie tauscht die Quelle.

## Meldungen zu Abos {#meldungen}

Die Seitenleiste [Meldungen](hilfe:kalender-meldungen) zeigt zu den Abos:

- **Kalender-Abo geändert**: Die Meldung kommt nach einem Abruf, zum Beispiel „Abo ‚Feiertage Salzburg‘: 2 neue Tage, 1 Tag entfernt“. **Erledigt** blendet die Meldung für alle aus.
- **Kalender-Abo nicht abgerufen**: Der Abruf ist fehlgeschlagen. Die zuletzt gespeicherte Kopie gilt weiter. **Erneut versuchen** stößt den Abruf an. Das darf nur die Leitung.
- **Feiertage für das übernächste Jahr prüfen**: Die Meldung kommt jedes Jahr im November. Nur die Leitung sieht sie.
- **Falsch gemeldet**: Eine Person hat einen Tag mit Grund gemeldet. Nur die Leitung sieht die Meldung.
