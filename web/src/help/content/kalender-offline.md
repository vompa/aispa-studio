---
art: ablauf
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, therapeut, leitung, inhaber, manager
seite: kalender
stichwoerter: offline, ohne Internet, ohne Verbindung, Internet weg, Server nicht erreichbar, Ausfall, Netzwerkausfall, vorgemerkt, vormerken, Abgleich, synchronisieren, nicht übernommen, Konflikt, offline mode, no connection, sync, pending
---
# Arbeiten ohne Verbindung

Fällt die Verbindung aus, zeigt der Kalender den zuletzt geladenen Stand. Die wichtigsten Schritte gehen weiter.

Die App merkt diese Schritte vor und sendet sie beim nächsten Kontakt. AISPA Studio prüft sie dann wie sonst auch.

## Ausfall erkennen {#erkennen}

- In der Leiste steht links **Offline** statt **Online**. Solange die App Vorgemerktes sendet, steht dort **Gleicht ab**.
- Am PC des Einzelplatzes, auf dem die Datenbank läuft, gibt es diese Pille nicht. Dort zeigt nur die Warnung den Ausfall.
- Oben erscheint eine Warnung mit der Zahl der vorgemerkten Änderungen. Sie beginnt mit „Keine Verbindung. Kalender und Kunden zeigen den zuletzt geladenen Stand; …“.
- Die App prüft alle 15 Sekunden von selbst. **Verbindung prüfen** fragt sofort an, statt auf den nächsten Durchgang zu warten. Danach steht kurz „Verbunden“ oder „Noch keine Verbindung“.
- Oben stehen höchstens zwei solche Meldungen. Steht eine dritte an, zum Beispiel die Erinnerung an die Sicherung, zeigt **Alle zeigen** auch sie.
- Unter dem Datum steht „Ohne Verbindung · Stand 19.10. 08:45“.

![Kalender ohne Verbindung](images/app/kalender-offline.png)

## Was weiter geht {#geht}

- [Termin buchen](hilfe:kalender-termin-buchen), auch mit neuer Kundin oder neuem Kunden. Die Kundensuche sucht in den zuletzt geladenen Kunden.
- [Verschieben](hilfe:kalender-termin-verschieben) per Ziehen oder Alt + Pfeile.
- [Status setzen](hilfe:kalender-status-setzen): einchecken, erledigt, nicht erschienen.
- Einzelnen Termin [stornieren](hilfe:kalender-termin-stornieren).
- [Paar oder Spa-Tag](hilfe:kalender-paar-und-spa-tag#offline) mit selbst eingetragenem Beginn.
- [Sauna-Eintritt](hilfe:kalender-sauna-eintritt) buchen.

Solche Termine tragen im Kalender „vorgemerkt“. Eine Paar- oder Spa-Tag-Buchung erscheint erst nach dem Abgleich.

## Was nicht geht {#geht-nicht}

- Kassieren mit signiertem Beleg. Die Kassa gibt stattdessen einen [Ersatzbeleg](hilfe:kassa-ersatzbeleg) aus.
- Freie Zeit suchen und Wunsch eintippen (KI).
- Pausen, Sperrzeiten, Notizen und Tagesnotizen.
- Krank melden und Ausfall-Assistent.
- Ganze gemeinsame Buchung verschieben oder stornieren, **Rückgängig** nach dem Verschieben.
- Eintritte stornieren, Gutscheine, Pakete und Rabatte.

## Abgleich {#abgleich}

1. Sobald die Verbindung zurück ist, sendet die App das Vorgemerkte der Reihe nach. Dann lädt die App den Kalender und den Posteingang neu. Die Kundenliste lädt sie ebenso neu, wenn gerade keine Kundenkarte offen ist.
2. AISPA Studio lehnt manche Änderungen ab, zum Beispiel weil die Person inzwischen belegt ist. Oben steht dann die Fehlermeldung „Beim Abgleich nicht übernommen“. Darunter steht jede Änderung mit der Begründung.
3. Den Fall mit dem Gast klären und neu buchen oder verschieben. Dann **Erledigt** neben der Meldung klicken.

Außerdem gilt beim Abgleich:

- Ein Termin, den inzwischen jemand an einem anderen Arbeitsplatz geändert hat, steht ebenfalls unter „Beim Abgleich nicht übernommen“. Der Termin bleibt dann so, wie der andere Arbeitsplatz ihn gespeichert hat.
- Mehrere eigene Änderungen am selben Termin gehen dagegen der Reihe nach durch.

## Gut zu wissen {#hinweise}

- Antwortet AISPA Studio beim Start nicht gleich, zeigt die App den Startbildschirm mit dem Stand. Ein Beispiel ist „Datenbank wird vorbereitet …“ oder „Anmeldung wird geladen …“. Der Grund kann sein, dass AISPA Studio noch startet.
- Nach zehn Sekunden steht unter dem Stand auf dem Startbildschirm „Das dauert länger als üblich.“ **Technische Angaben** zeigt die Adresse und die Phase.
- Nach drei Minuten ohne Antwort steht „Keine Verbindung“ mit **Erneut versuchen**. Die Anmeldung bleibt gemerkt.
- Bei bestehender Verbindung lädt die App etwa alle zehn Minuten Daten vor. So überrascht ein Ausfall nicht.
- Die App lädt dabei den Kalender der nächsten sieben Tage aller Standorte vor. Dazu kommen die Kundenkarten dieser Gäste und die Kassa-Artikel.
- Der lokale Stand liegt verschlüsselt im Windows-Benutzerprofil. Die App speichert Gesundheitsdaten nie zwischen.
- Beim Abmelden und beim Wechsel der Person am Empfangsgerät löscht die App den Stand.
- Besteht beim Abmelden eine Verbindung, sendet die App das eigene Vorgemerkte zuerst. Die Zeile **Abmelden** zeigt dabei „Gleicht ab …“, höchstens 10 Sekunden lang.
- Vorgemerktes, das noch nicht gesendet ist, bleibt dabei erhalten. Die App sendet es erst, wenn sich die Person wieder anmeldet, die es vorgemerkt hat.
- Meldet sich eine andere Person an, steht oben „Vorgemerkt von anderen Personen“. Darunter stehen Name und Anzahl.
- Kommt die Person nicht wieder, **Unter meinem Namen senden** wählen und die Rückfrage mit **Senden** bestätigen. Im Änderungsprotokoll steht dann der eigene Name.
- Im Einzelplatz-Betrieb arbeitet die Windows-App mit eigener Datenbank. Wie sie sich mit einer zentralen Datenbank abgleicht, steht unter [Abgleich](hilfe:abgleich).
