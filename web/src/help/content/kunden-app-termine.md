---
art: ablauf
bereich: Kunden-App
oberflaeche: handy
rollen: rezeption, leitung, inhaber, manager
stichwoerter: Kunden-App, Handy, installieren, Meine Termine, Gast sagt ab, späte Absage, Stornogebühr, Ausfallgebühr, ics, Kalender, Gutschein Restwert, Fragebogen vorab, customer app, late cancellation
betrieb: server
---
# Was Gäste in der Kunden-App tun können

Gäste installieren den Kundenbereich auf dem Handy und verwalten dort ihre Termine selbst. Frist und Gebühr kommen aus den Online-Regeln des Standorts.

## Was die App zeigt {#inhalt}

![Meine Termine mit Ihr nächster Termin, Route planen und Gesundheitsfragebogen ausfüllen](images/web/customer-app-appointments.png)

- Oben steht **Ihr nächster Termin**. Darunter stehen alle weiteren und die vergangenen Termine.
- **Zum Kalender hinzufügen** lädt den Termin als Datei mit Zeit, Behandlung und Adresse.
- **Termin verschieben** bietet die online freien Zeiten an. Das geht bis zur Stornofrist und höchstens zweimal. Ist die Frist für die neue Zeit abgelaufen, fragt die App nach.
- **Meine Gutscheine** nennt den Restwert von Paketen und online gekauften Gutscheinen. An der Kassa ohne Namen verkaufte Gutscheine fehlen dort.
- **Gesundheitsfragebogen ausfüllen** erscheint, solange kein gültiger Fragebogen vorliegt. Die Antworten liegen verschlüsselt gespeichert.
- **Termin buchen** bleibt in derselben App und braucht kein Konto.

## Anmelden {#anmelden}

**Meine Termine** zeigt die Termine eines Gastes erst nach der Anmeldung. Die Anmeldung braucht kein Passwort.

1. In der App auf **Anmelden** tippen.
2. Die **E-Mail-Adresse** eintragen und auf **Code senden** tippen.
3. Den sechsstelligen Code aus der E-Mail bei **Code aus der E-Mail** eintragen. Der Code gilt 10 Minuten.
4. Auf **Anmelden** tippen.

Der Code kommt nur, wenn ein Mailversand eingerichtet ist. Sonst lehnt die App die Anmeldung per Code mit einem Hinweis ab.

- Hat der Server genau ein Spa, geht der Code auch über das Postfach des Spas.
- Hat der Server mehrere Spas, geht der Code immer über den gemeinsamen Mailversand des Servers.

### Mit Gesicht, Fingerabdruck oder Geräte-PIN {#passkey}

Ein Passkey ist die Anmeldung mit Gesicht, Fingerabdruck oder Geräte-PIN statt Code. Hat der Gast einen eingerichtet, geht die Anmeldung auf zwei Wegen:

- In das Feld **E-Mail-Adresse** tippen und den vorgeschlagenen Passkey wählen. Den Vorschlag zeigen nur Browser, die das unterstützen.
- **Mit Passkey anmelden** wählen.

### Passkey einrichten {#passkey-einrichten}

Wer noch keinen Passkey hat, bekommt nach der Anmeldung ein Angebot. Das Angebot steht oben auf **Meine Termine** und unter der Buchungsbestätigung. Es erscheint nur auf Geräten mit Gesichtserkennung, Fingerabdruck oder PIN.

1. Auf **Einrichten** tippen.
2. Mit Gesicht, Fingerabdruck oder Geräte-PIN bestätigen.

**Nicht jetzt** blendet das Angebot auf diesem Gerät dauerhaft aus. Später richtet der Gast den Passkey unter **Ihre Daten** mit **Passkey für schnellere Anmeldung anlegen** ein.

> Hinweis: Einen Passkey nur auf dem eigenen Gerät einrichten. Wer das Gerät entsperren kann, kann sich damit anmelden.

## Google und Apple verbinden {#anmeldewege}

Die Knöpfe **Mit Google fortfahren** und **Mit Apple fortfahren** gibt es nur, wenn eingerichtet. Ein Gast verbindet oder löst sie auch nach der Anmeldung selbst.

1. **Meine Termine** öffnen und zum Abschnitt **Anmeldung** gehen. Dort steht je Anbieter **Verbunden** oder **Nicht verbunden**.
2. Auf **Google verbinden** oder **Apple verbinden** tippen und sich beim Anbieter anmelden.
3. Zurück in der App auf **Code senden** tippen. Der Code geht an die Adresse des Kundenkontos.
4. Den Code eintragen und bestätigen.

Zum Lösen auf **Google lösen** oder **Apple lösen** tippen und ebenfalls mit einem Code bestätigen. Danach sind die anderen Geräte abgemeldet. Die Anmeldung mit Code per E-Mail bleibt immer möglich. Über Verbinden und Lösen kommt eine E-Mail an die Adresse des Kontos.

Gäste, die bei Apple ihre E-Mail-Adresse verbergen, können unter **Ihre E-Mail-Adresse** eine eigene Adresse bestätigen. Zuerst kommt ein Code an die verborgene Adresse, über Apples Weiterleitung. Danach kommt ein zweiter Code an die neue Adresse. Gehört die neue Adresse schon zu einem Konto, lehnt die App sie ab. Das ist freiwillig. Ohne diesen Schritt leitet Apple die Mails weiter. Nach der ersten Buchung gibt es das Angebot nicht mehr.

## Absagen nach der Frist {#spaet}

1. Der Gast tippt auf **Termin stornieren**. Die App nennt die Gebühr, der der Gast beim Buchen zugestimmt hat.
2. Der Gast bestätigt mit **Ja, stornieren**. Der Termin ist abgesagt, der Platz wieder frei.
3. Die Gebühr ist damit noch nicht belastet. Wer die Kassenaufsicht hat, belastet sie danach im Termin unter **Ausfallgebühr belasten …**, wie bei „Nicht erschienen“. „Kassenaufsicht“ heißt: jeden Beleg stornieren und Bargeld aus der Lade entnehmen. Mehr dazu: [Termin stornieren](hilfe:kalender-termin-stornieren).

> Hinweis: Ohne hinterlegte Karte sagt die App nach der Frist nur noch „Bitte rufen Sie uns an“. Das gilt auch für jeden Termin mit bezahlter Anzahlung, ob online oder vor Ort. Die Telefonnummer des Standorts steht als Link dabei, wenn sie hinterlegt ist. Das gilt auch bei „Ich komme später“ und beim Verschieben.

## App installieren {#installieren}

1. Den Link zur Online-Buchung am Handy öffnen.
2. Android: im Browsermenü **App installieren** wählen. iPhone: **Teilen** und dann **Zum Home-Bildschirm** wählen.
3. Die App startet mit **Meine Termine**. Das Gerät speichert keine Termine und keine Gesundheitsdaten.
   Ohne Netz öffnet sich die App nur und zeigt keine Daten.
