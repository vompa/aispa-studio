---
art: ablauf
bereich: Anfragen
oberflaeche: windows-app
rollen: rezeption, leitung, inhaber, manager
seite: anfragen
stichwoerter: Antwort freigeben, Antwort senden, Entwurf prüfen, Antwort bearbeiten, Antwort überarbeiten, freundlicher formulieren, kürzer formulieren, Siezen, Duzen, Sie, du, Entschuldigung, KI-Entwurf, Mail beantworten, SMS beantworten, reply, approve answer, send reply, rewrite
---
# Antwort prüfen, überarbeiten und senden

Die KI entwirft zu jeder Anfrage eine Antwort. Nichts geht hinaus, bevor die Rezeption den Entwurf prüft und auf **Senden** klickt.

## Schritte {#schritte}

1. In **Anfragen** links die Nachricht anklicken.
2. Rechts den Entwurf im Feld „Antwort an …“ lesen.
   Bei SMS heißt das Feld „Antwort per SMS an …“, bei WhatsApp „Antwort per WhatsApp an …“. Bei Mails steht der Betreff darüber.
3. Bei Bedarf Betreff und Text direkt im Feld ändern.
4. Auf **Senden** klicken oder im Antworttext Strg+Enter drücken. **Senden** speichert Änderungen selbst.
   Es erscheint „Antwort wird gesendet.“, danach „Gesendet.“

- Unter dem Textfeld steht, was beim Senden angehängt wird: „Beim Senden angehängt: „…““. Das ist der Hinweis auf die KI.
- Ohne zu senden geht nichts verloren. AISPA Studio speichert geänderte Entwürfe von selbst:
  beim Wechseln der Nachricht, beim Schließen und vor Aktionen an der Nachricht.
  Scheitert das Speichern, bleibt die Nachricht offen und die Fehlermeldung steht da.
- **Entwurf speichern** speichert sofort.

![Antwortentwurf mit Kontrollübersetzung und Knöpfen zum Überarbeiten](images/app/posteingang-uebersetzt.png)

## Mit KI überarbeiten {#ueberarbeiten}

Unter „Mit KI überarbeiten“ schreibt die KI den Entwurf um:

1. Einen der Knöpfe wählen: **Freundlicher formulieren**, **Kürzer formulieren**, **Siezen**, **Duzen** oder **Entschuldigung ergänzen**.
2. Oder ins Feld „Eigener Hinweis“ etwas eintippen, zum Beispiel „Parkplatz erwähnen“. Dann auf **Überarbeiten** klicken.
3. Es erscheint „Die KI überarbeitet den Entwurf …“, danach der neue Text.
4. Gefällt der neue Text nicht, holt **Rückgängig** die vorige Fassung zurück.
   Anderer Weg: Außerhalb des Textfelds Strg+Z drücken.
5. Gefällt der Text, auf **Senden** klicken.

- Während die KI überarbeitet, sind Betreff und Text gesperrt.
- Datum, Uhrzeit und Preis übernimmt die KI nur aus dem Entwurf. Erfindet die KI eine Zahl, bleibt der Entwurf, wie er ist.
- Ohne API-Schlüssel (der Zugangscode für Claude) für die KI steht „Überarbeiten mit KI ist ohne API-Schlüssel nicht verfügbar.“

## Fragen von Gästen {#fragen}

Stellt ein Gast eine Frage (Öffnungszeiten, Preis, Anreise), schlägt die KI eine Antwort vor. Die KI nutzt dafür nur diese Angaben des Spas:

- Standorte mit Adresse, Anreise und Parken
- Öffnungszeiten
- Schließtage der nächsten 90 Tage mit dem Text für Gäste
- Stornofrist
- Behandlungen mit Dauer, Preis und Hinweis für Gäste
- die Links zum Buchen und zum Gutscheinkauf

Interne Gründe einer Schließzeit, das Rezeptionshandbuch und die Betriebsinformationen bekommt die KI nicht. Steht die Antwort nicht in diesen Angaben, bleibt es bei der Eingangsbestätigung. Die Rezeption antwortet dann selbst.

## Antwort in einer anderen Sprache {#fremdsprache}

Schreibt der Gast in einer anderen Sprache, entwirft die KI die Antwort in seiner Sprache. Darunter zeigt die KI „Auf Deutsch, zur Kontrolle“. Nach eigenen Änderungen verschwindet die Kontrollübersetzung, bis die KI wieder überarbeitet. Siehe [Nachricht übersetzen](hilfe:anfragen-uebersetzen).

## Gut zu wissen {#hinweise}

- Jede Antwort trägt den Hinweis auf die KI. Er lässt sich nicht weglassen.
- Eine eingetragene oder stornierte Anfrage mit ungesendetem Entwurf bleibt offen. Will niemand antworten, auf **Keine Antwort nötig** klicken. Es erscheint „Entwurf verworfen.“
- Ist zuerst eine [Zeit gebucht](hilfe:anfragen-annehmen), entwirft die KI die Bestätigung neu. Erst diese Bestätigung senden.
- An einer gesendeten Antwort ist keine Änderung mehr möglich.
