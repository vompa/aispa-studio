---
art: ablauf
bereich: Kunden
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: kunden
stichwoerter: Kunde bearbeiten, Kundendaten ändern, Name ändern, Anrede ändern, Titel eintragen, Rufname, Postanschrift, Telefonnummer ändern, E-Mail ändern, Geburtstag eintragen, Notiz ändern, Tippfehler, Rechnungsempfänger, Firma hinterlegen, Rechnungsadresse, UID speichern, Firmenkunde, Adresse ändern, edit customer, billing address, company details
---
# Kundendaten ändern

Name, Anrede, Rufname, Titel, Postanschrift, Telefon, E-Mail, Geburtstag und Notiz jederzeit in der Kundenkarte ändern. Dort steht auch der Rechnungsempfänger, zum Beispiel die Firma der Kundin. Die Kassa füllt damit die [Rechnung mit Empfänger](hilfe:kassa-rechnung-mit-empfaenger) vor.

## Name, Anrede, Titel, Anschrift, Telefon, E-Mail, Geburtstag, Notiz {#stammdaten}

1. Die [Kundenkarte](hilfe:kunden-kundenkarte) öffnen.
2. Im Kopf der Karte im Menü **…** auf **Bearbeiten (Name, Anrede, Kontakt, Notiz)** klicken.
3. Die Felder ändern. Das Formular hat die Gruppen **Name**, **Kontakt** und **Anschrift**.
  Selten genutzte Angaben (Rufname, Pronomen, Titel, Notiz) stehen in **Weitere Angaben**. Ein Klick auf **Weitere Angaben** öffnet den Bereich. Er ist auch offen, wenn schon etwas darin steht.
  Den Geburtstag als TT.MM.JJJJ eintippen, zum Beispiel `14.03.1985`. Bei den Titeln tippen und einen Vorschlag wählen.
  Vor dem Speichern zeigen die Zeilen unter dem Namen Adresszeile und Anrede. Was die Felder bewirken: [Name, Anrede und Titel](hilfe:kunden-name-und-anrede).
4. Auf **Speichern** klicken. Die Karte zeigt die neuen Daten.

![Stammdaten in der Kundenkarte bearbeiten](images/app/kunden-bearbeiten.png)

- Pflicht ist ein Name: Vorname oder Nachname. Ein Stern kennzeichnet das Feld. Fehlt der Name, markiert **Speichern** das Feld rot und nennt, was fehlt.
- Ein geleertes Feld löscht den gespeicherten Wert.
- Ist eine Eingabe ungültig, färbt sich das Feld rot. Der Text darunter nennt die erwartete Eingabe. Der Cursor springt ins erste solche Feld.
- Ungültig ist zum Beispiel eine PLZ mit zu wenigen Ziffern. Ungültig sind auch eine E-Mail ohne @ und ein Geburtstag, den es nicht gibt.
- Kann AISPA Studio nicht speichern, steht über **Speichern** die Meldung „Nicht gespeichert“ mit **Erneut versuchen**. Ein Grund ist zum Beispiel eine fehlende Verbindung.

![Fehler am Feld: die PLZ hat vier Ziffern](images/app/kunden-bearbeiten-fehler.png)

- AISPA Studio protokolliert eine Änderung am gültigen Namen, Vorname oder Nachname. Die Änderung steht unter „Kennzahlen“ als „Name geändert“. Ausgestellte Belege bleiben unverändert.
- **Abbrechen** verwirft die Eingabe.
- Immer nur ein Bereich der Kundenkarte ist in Bearbeitung. Öffnet sich ein anderer Bereich, schließt sich der offene Bereich ohne Speichern. Zum Öffnen dient zum Beispiel der Stift bei den Wünschen.
- Mit der Tastatur arbeiten: Der Cursor steht im ersten Feld, sobald ein Bereich öffnet (Stift, **+** oder ein Link unter „Noch nicht erfasst“).
- Enter in einem Eingabefeld speichert. In mehrzeiligen Feldern speichert Strg+Enter.
- In einer Auswahlliste öffnet und wählt Enter.
- Esc schließt den Bereich ohne Speichern. Nach dem Tippen in einem Feld setzt das erste Esc nur dieses Feld zurück.
- In die Notiz gehören Vorlieben, keine Gesundheitsdaten. Diese gehören in die Anamnese. Die Anamnese ist der Gesundheitsfragebogen des Gastes.
- Ändern dürfen alle, die buchen dürfen: Rezeption, Standortleitung, Manager und Inhaber. Ohne Verbindung geht das nicht. Die Meldung nennt das.

## Aus dem Kalender ergänzen {#aus-dem-kalender}

Beim Buchen oder Einchecken fehlen oft noch Angaben zum Gast. Die Kundenkarte muss dafür nicht offen sein:

1. Im Kalender den Termin anklicken.
2. Im Terminfenster auf den **Stift** neben dem Namen klicken.
3. Anrede, Rufname, Pronomen, Titel, Anschrift, Telefon, E-Mail, Geburtstag, Sprache oder Notiz ergänzen.
  Das Formular ist dasselbe wie in der Kundenkarte, mit derselben Prüfung.
  Das Formular steht im Reiter **Kunde** neben dem Reiter **Termin**.
  Der Reiter **Termin** zeigt den Termin wieder. Das Formular bleibt mit den Eingaben offen.
  Der Stift oder der Reiter **Kunde** führt zurück zum Formular.
  Das Terminfenster ist dafür breiter. **Speichern** und **Abbrechen** stehen fest am unteren Rand. Der Kopf mit dem Gast bleibt oben.
4. **Speichern** klicken. Der Kalender lädt neu und zeigt den Termin mit den neuen Daten (zum Beispiel ♀/♂ und Rufname). **Abbrechen** verwirft die Eingabe. Beides führt zurück auf den Reiter **Termin**, das Terminfenster bleibt offen.

![Kundendaten im Seitenfenster des Kalenders ergänzen](images/app/kalender-kundendaten.png)

- Den Stift sieht, wer buchen darf. Bei einem Gast ohne Namen heißt der Weg [Namen nachtragen](hilfe:kalender-paar-und-spa-tag#ohne-namen).
- Zur Kundenkarte für Termine, Rabatt und Rechnungsempfänger führt die [Kundenübersicht](hilfe:seite-kalender#kundenuebersicht): Klick auf Initialen oder Namen im Kopf, dann **Kundenkarte öffnen**. **…** › **Bearbeiten** dort öffnet dasselbe Formular.

## Weitere E-Mail-Adressen {#weitere-adressen}

Die Hauptadresse steht bei **…** › **Bearbeiten**. Für einen Gast mit mehreren Adressen (privat, geschäftlich) weitere Adressen hinzufügen. Nachrichten von dort ordnet die KI-Terminannahme dem Kunden sicher zu.

1. Die [Kundenkarte](hilfe:kunden-kundenkarte) öffnen.
2. Im Menü **…** auf **Weitere E-Mail-Adresse** klicken, die Adresse eintippen und auf **Hinzufügen** klicken. Die Karte zeigt die Adressen unter „Weitere E-Mail-Adressen“.
3. Ein Klick auf das Kreuz hinter einer Adresse entfernt sie wieder.

- Höchstens zehn weitere Adressen sind möglich. AISPA Studio weist die Hauptadresse und doppelte Adressen ab.
- Die Suche findet Kunden auch über weitere Adressen.
- Diese Änderungen gehen nur mit Verbindung.
- Die Adresse eines Absenders aus dem Posteingang gleich merken: [Absender einem Kunden zuordnen](hilfe:anfragen-wer-ist-das).

## Rechnungsempfänger {#rechnungsempfaenger}

1. Die [Kundenkarte](hilfe:kunden-kundenkarte) öffnen.
2. Im Menü **…** auf **Rechnungsempfänger** klicken. Ist schon einer eingetragen, geht auch der Stift beim Rechnungsempfänger.
3. „Empfänger (Name oder Firma)“ und „Anschrift“ ausfüllen, bei Bedarf die „UID-Nummer, z. B. ATU12345678“.
4. Auf **Speichern** klicken. Die Karte zeigt den Empfänger.

- **Entfernen** löscht den eingetragenen Empfänger. **Abbrechen** verwirft die Eingabe.
- Name und Anschrift sind Pflicht.
- An der Kassa bei der Rechnung den Empfänger auch gleich bei der Kundin merken lassen.
- Schon ausgestellte Rechnungen ändern sich dadurch nicht.

## Rabatt {#rabatt}

Den dauerhaften Rabatt auf derselben Karte ändern: [Dauerhafter Rabatt](hilfe:kunden-rabatt).
