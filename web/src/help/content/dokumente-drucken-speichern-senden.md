---
art: ablauf
bereich: Dokumente
oberflaeche: windows-app, verwaltung
rollen: rezeption, therapeut, leitung, inhaber, manager
seite: kassa
stichwoerter: PDF, PDF speichern, drucken, ausdrucken, per Mail senden, Rechnung schicken, Rechnung per Mail, Beleg per Mail, Kopie, Nachdruck, Dokument, Anhang, Standarddrucker, Druckdialog, Drucker wählen, Querformat, A4, Bon-Format, Vermerk, Gesendet an, print, save as PDF, send by email, email invoice, attachment, copy of receipt
---
# Dokumente drucken, als PDF speichern und per Mail senden

Beleg, Rechnung, Terminbestätigung, Tagesplan und viele weitere Dokumente gibt es als PDF. Überall steht derselbe Block mit den Knöpfen **Drucken**, **PDF speichern** und **Per Mail senden**. AISPA Studio rechnet, was im PDF steht. Die App zeigt es nur an.

## Der Knopfblock {#knopfblock}

Der Block steht dort, wo das Dokument entsteht. Er sieht überall gleich aus: drei weiße Knöpfe mit Rahmen und Symbol.

![Beleg in der Kassa mit den Knöpfen Drucken, PDF speichern und Per Mail senden](images/app/kassa-beleg-als-pdf.png)

- **Kassa**: Beleg, Rechnung, Gutschein, Tagesabschluss und Gutscheinliste. Mehr dazu unter [Belege ansehen und drucken](hilfe:kassa-beleg-drucken), [Gutschein verkaufen](hilfe:kassa-gutschein-verkaufen#pdf) und [Tagesabschluss](hilfe:kassa-tagesabschluss#pdf).
- **Kalender**: Terminbestätigung, Tagesplan und Warteliste. Mehr dazu unter [Terminbestätigung](hilfe:kalender-terminbestaetigung), [Tagesplan drucken](hilfe:kalender-tagesplan-drucken) und [Warteliste ansehen](hilfe:kalender-warteliste#pdf).
- **Kundenkarte**: Auskunft über gespeicherte Daten und Stammblatt. Mehr dazu unter [Kundenkarte ansehen](hilfe:kunden-kundenkarte#pdf).
- **Verwaltung**: Dienstplan-Aushang und persönliche Dienstpläne (im Dialog **Exportieren** des Wochenplans), Stundenliste, Zählliste und Inventurliste, Bestellung und Ablaufliste. Mehr dazu unter [Dienstplan exportieren und senden](hilfe:dienstplan-exportieren), [Aushang drucken](hilfe:dienstplan-veroeffentlichen#aushang), [Arbeitszeit korrigieren](hilfe:zeiten-korrigieren#stundenliste), [Inventur buchen](hilfe:lager-inventur#pdf), [Bestellen](hilfe:lager-bestellen#pdf) und [Bald ablaufende Chargen](hilfe:lager-ablauf-aufgaben#pdf).

Nicht jedes Dokument gibt es zum Senden. Wo es keinen Empfänger gibt (Tagesabschluss, Stundenliste, Auskunft), fehlt der Knopf **Per Mail senden**. Im Dienstplan heißt der Knopf **Per E-Mail senden …**. Er sendet die persönlichen Pläne an die Anmeldekonten: [Dienstplan exportieren und senden](hilfe:dienstplan-exportieren#senden).

## Drucken {#drucken}

1. Auf **Drucken** klicken. Nach ein bis zwei Sekunden öffnet sich der Druckdialog von Windows. Unten steht kurz „Druckdialog geöffnet“.
2. Drucker, Ausrichtung, Seiten und Kopien wählen. Vorbelegt ist der Standarddrucker von Windows.
3. Auf **Drucken** im Dialog klicken. **Abbrechen** schließt den Dialog, ohne zu drucken.

Ein Querformat-Dokument wie der Dienstplan-Aushang braucht im Dialog die Ausrichtung **Querformat**.

Ohne Drucker in Windows steht „Kein Drucker eingerichtet“. Öffnet sich der Dialog nicht, steht „Der Druckdialog ließ sich nicht öffnen“. Dann das Dokument mit **PDF speichern** sichern und aus einem anderen Programm drucken.

In der Kassa gibt es zwei Druckknöpfe. **Drucken** bedient wie bisher den Bondrucker. **A4 drucken** öffnet den Druckdialog für den Beleg als A4-Seite.

## PDF speichern {#speichern}

1. Auf **PDF speichern** klicken. Der Speicherdialog von Windows öffnet sich.
  AISPA Studio schlägt einen Dateinamen vor, zum Beispiel `Rechnung-482913-142.pdf`.
2. Ordner wählen und speichern. Danach steht kurz „Gespeichert: …“ mit dem Dateinamen.

Beim Beleg hat **PDF speichern** einen Pfeil. **PDF im Bon-Format speichern** erzeugt dasselbe Dokument schmal wie einen Bon (80 mm).

## Per Mail senden {#per-mail}

1. Auf **Per Mail senden** klicken. Es öffnet sich die Rückfrage „… per Mail senden?“.
2. **An** prüfen. Die Adresse ist vorbelegt.
  Bei Beleg und Gutschein stammt sie aus der Kundenkarte. Bei der Bestellung stammt sie aus den Daten des Lieferanten. Ist keine bekannt, bleibt das Feld leer.
3. **Betreff** und **Text** prüfen und bei Bedarf ändern. Beide sind vorbelegt, der Text mit Gruß.
4. Auf **Senden** klicken.
  Fehlt die Adresse oder ist sie keine Mailadresse („Das ist keine gültige Mailadresse.“), markiert **Senden** das Feld rot.
  Dasselbe gilt bei leerem Betreff. **Senden** nennt, was fehlt. Die Mail geht dann nicht hinaus.
  **Abbrechen** oder Esc schließt die Rückfrage ohne Versand.

![Rückfrage Per Mail senden mit Adresse, Betreff und Text](images/app/dokumente-per-mail-senden.png)

Ist kein Mailversand eingerichtet, geht nichts hinaus. Dann erscheint eine Meldung, und es entsteht kein Vermerk.

Der Empfänger bekommt das PDF als Anhang. Absender ist der Name des Spas. Antworten gehen an das Postfach des Spas. Mit dem Anhang darf die Mail höchstens 5 MB groß sein.

Nach dem Senden steht kurz „Gesendet an …“. Bei Beleg, Rechnung, Terminbestätigung, Bestellung und Gutschein bleibt ein Vermerk. Der Vermerk sagt, wohin die Mail ging, wann und von wem.

- Beleg und Rechnung: unter dem Beleg „Per Mail gesendet an … am … von …“.
- Terminbestätigung: im [Verlauf des Termins](hilfe:kalender-termin-verlauf) „Bestätigung per Mail an … gesendet von …“.
- Bestellung: unter den Knöpfen „Gesendet am … an … von …“. Ein zweites Senden fügt eine zweite Zeile hinzu.
- Gutschein: in der Gutscheinliste, siehe [Gutscheinliste drucken](hilfe:kassa-gutschein-verkaufen#gutscheinliste).

## Wenn ein Knopf grau ist {#gesperrt}

Ein grauer Knopf nennt den Grund, sobald der Mauszeiger darauf steht. Screenreader lesen den Grund als Hilfetext des Knopfes vor. Die Dokumente folgen den Rechten der Daten, aus denen sie entstehen:

- „Dafür braucht es das Recht „Berichte mit Beträgen“.“ beim Tagesabschluss.
- „Die Stundenliste druckt nur, wer die Zeiten lesen darf.“ bei der Stundenliste.
- „Die Inventur druckt nur die Standortleitung.“ bei Zählliste und Inventurliste, „Die Ablaufliste druckt nur die Standortleitung.“ bei der Ablaufliste.
- „Das Ende darf nicht vor dem Beginn liegen.“ in der Gutscheinliste, wenn die Daten nicht stimmen.

Während ein Dokument lädt, sind alle Knöpfe des Blocks kurz grau. Fehler stehen als rote Meldung unter den Knöpfen. Das Kreuz schließt die Meldung. Beispiele: „Nicht gespeichert: …“ oder „Das Dokument kam nicht an.“.

## Gut zu wissen {#hinweise}

- Jedes PDF trägt oben Spa-Name und [Firmendaten](hilfe:firmendaten). Unten steht „Erstellt am … von …“ mit Vorname und Seitenzahl. Ohne Eintrag als Person im Team fehlt der Vorname.
- Jedes PDF zeigt Text und Linien nur in Schwarz und Grau. Deshalb druckt es auch auf einem Schwarzweißdrucker sauber. Nur das [Logo](hilfe:stammdaten-logo-hinterlegen) steht in Farbe darauf.
- Ein Nachdruck eines Belegs trägt den Vermerk „Kopie“.
- Gesundheitsangaben stehen in keinem Dokument außer der Auskunft über gespeicherte Daten. Dort stehen sie nur mit dem Recht für die Anamnese. Die Anamnese ist der Gesundheitsfragebogen des Gastes. Sonst steht der Satz „Gesundheitsangaben: vorhanden, Auskunft durch die Leitung“.
- Die Dokumente brauchen eine Verbindung, weil die App sie nicht erstellt.
