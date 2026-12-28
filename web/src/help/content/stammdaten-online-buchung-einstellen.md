---
art: ablauf
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager, leitung
seite: verwaltung
stichwoerter: Route planen, Anreise im Kundenbereich, Karten-App, Online-Buchung, Onlinebuchung einstellen, online buchbar, Vorlauf, Stornofrist, No-Show, Ausfallgebühr, Kreditkarte hinterlegen, Raster, Hinweis für Gäste, online booking rules, cancellation policy
betrieb: server
---
# Online-Buchung eines Standorts einstellen

Je Standort ist einstellbar, ob und wie Gäste online buchen. Einstellbar sind Vorlauf, wie weit im Voraus, Stornofrist, Ausfallgebühr und ein Hinweis für Gäste.

## Schritte {#schritte}

1. In der Verwaltung **Betrieb** › **Standorte & Räume** öffnen.
2. Links den Standort anklicken und rechts zum Abschnitt **Online-Buchung** gehen.
3. **Termine an diesem Standort online buchbar** an- oder abhaken.
4. Die Werte einstellen, zum Beispiel **Vorlauf (Minuten)**, **Buchbar im Voraus (Tage)**, **Online-Storno bis (Stunden vorher)** und **Startzeiten im Raster**.
5. Für eine Ausfallgebühr **Ausfallgebühr (% des Preises, 0 = keine)** setzen.
   Bei Bedarf zusätzlich **Automatischer Storno ohne Karte oder Anzahlung (Stunden)** und **Ausfallgebühr nur von neuen Gästen verlangen …** einstellen.
6. Nach Wunsch **Hinweis für Gäste (erscheint vor dem Buchen)** eintragen.
7. Auf **Regeln speichern** klicken.

## Zurück zu den Vorgaben {#vorgaben}

Hat ein Standort eigene Regeln, setzt **Vorgaben wiederherstellen** ihn auf die Vorgaben für alle Standorte zurück. Solange ein Standort keine eigenen Regeln hat, steht oben „Es gelten die Vorgaben für alle Standorte. …“.

## Ohne Mailversand {#ohne-mailversand}

Ohne eingerichteten Mailversand bleibt der Standort online buchbar. Der Abschnitt **Online-Buchung** zeigt dann die Warnung „Kein Mailversand eingerichtet“. Es gilt:

- Der Gast bekommt keine Bestätigung per Mail. Die Buchungsseite zeigt ihm den Link zum Termin.
- Die Anmeldung per Code, die Warteliste und der Gutscheinkauf sind online nicht möglich.
- Termine ohne Karte oder Anzahlung storniert AISPA Studio nach der Frist nicht von selbst. Sie stehen im Kalender unter [Meldungen](hilfe:kalender-meldungen#gruppen).

Inhaber und Manager richten den Versand unter **Verwaltung** › **Kontakt** › **Postfach & Nummern** ein. Das Postfach braucht dafür die Einstellung „Aus diesem Postfach senden“. Siehe [Postfach verbinden](hilfe:stammdaten-postfach-verbinden).

## Was Gäste beim Standort sehen: Route planen {#route}

Bei einem gebuchten Termin zeigt der Kundenbereich unter dem Standort die Anschrift. Dort steht auch der Knopf **Route planen**.

Der Knopf öffnet die Karten-App des Geräts mit der Anschrift als Ziel. Auf iPhone, iPad und Mac ist das Apple Karten, sonst Google Maps.

Der Startpunkt ist der aktuelle Standort des Geräts. Den erfragt die Karten-App selbst. Der Kundenbereich fragt den Standort nie ab und speichert nichts.

Darunter steht, wenn eingetragen, der Text aus [Anreise und Parkplätze](hilfe:standorte#anreise). Dieselbe Anreise steht in der Bestätigungsmail der Buchung, mit dem Link zur Routenplanung.

![Kundenbereich: Termin mit Anschrift, Route planen und Anreise](images/web/kundenbereich-route.png)

- Ohne Anschrift gibt es keinen Knopf. Ohne Anreise-Text gibt es keine Zeile „Anreise“.
- Beides pflegen: bei **Verwaltung › Betrieb › Standorte & Räume**. Die Angabe steht je nach Art unter **Anschrift und Kontakt** oder unter **Anreise und Parkplätze**.

## Gut zu wissen {#hinweise}

- Eine [Schließzeit](hilfe:schliesszeiten) des Standorts sperrt die Online-Buchung in ihrer Zeit. Der Kundenbereich zeigt dann keine freien Zeiten. Bei der Buchung zeigt er den Hinweis „Vom … bis … geschlossen“ mit dem Text für Gäste.
- Ändern dürfen Inhaber, Manager und Standortleitung. Alle anderen sehen die Regeln nur.
- Wenn im Team bei Personen „Therapeutin“ oder „Therapeut“ eingetragen ist: Der Gast kann beim Buchen unter **Behandlung durch (freiwillig)** einen Wunsch wählen. Die freien Zeiten richten sich nach dem Wunsch. AISPA Studio bucht eine passende Person. Der Wunsch steht in der Notiz des Termins. Personen ohne Angabe passen zu jedem Wunsch. Der Wunsch gilt nur für diesen Termin.
- Sind beim Standort die Wiederbuchungs-Hinweise eingeschaltet, kann der Gast beim Buchen ankreuzen: Er möchte eine Erinnerung an die nächste Behandlung bekommen. Siehe [Erinnerungen](hilfe:erinnerungen).
- Eine Ausfallgebühr wirkt nur mit eingerichtetem Zahlungsanbieter. Siehe [Zahlungskonto verbinden](hilfe:stammdaten-zahlungskonto-verbinden).
- Eine Behandlung kann eigene Prozent für die Ausfallgebühr haben. Siehe [Behandlung ändern](hilfe:stammdaten-behandlung-anlegen#aendern).
- Die Online-Buchung ist ein Webmodul. Im Einzelplatz-Betrieb (AISPA Studio läuft nur auf einem PC, ohne Server) ist sie meist ausgeschaltet, siehe [Einzelplatz](hilfe:einzelplatz).

Felder im Einzelnen: [Online-Buchung](hilfe:standorte#online-buchung).
