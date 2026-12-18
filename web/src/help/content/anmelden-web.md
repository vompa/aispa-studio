---
art: ablauf
bereich: Anmeldung
seite: anmeldung
stichwoerter: Anmelden im Browser, Code für die Windows-App, Einladung annehmen, Passkey hinzufügen, Spa registrieren, Registrierung, Mein Tag anmelden, Passwort, Einzelplatz, Testkonto, sign in, accept invitation, register, passkey, device code
betrieb: server
---
# Seite „Anmelden“ im Browser

Die Seite „Anmelden“ liegt im Browser unter der Adresse des Spas mit `/anmelden/`. Diese Seite erledigt die Anmeldung, die in der Windows-App nicht möglich ist.

Die Seite ersetzt die frühere Team-Oberfläche im Browser. Die Verwaltung läuft nur noch in der Windows-App.

## Wofür die Seite da ist {#wofuer}

- **Code für die Windows-App** holen: [Anmelden](hilfe:anmeldung-anmelden#code).
- Eine **Einladung annehmen** und dabei den Passkey anlegen: [Person einladen](hilfe:zugaenge-person-einladen).
- Einen weiteren **Passkey hinzufügen**, zum Beispiel für ein neues Gerät.
- Ein **neues Spa registrieren**. Das geht nur im Betrieb mit Server.
- Im Einzelplatz (AISPA Studio läuft nur auf einem PC, ohne Server) mit Benutzername und Passwort anmelden, vor allem für „Mein Tag“ am Handy: [„Mein Tag“ aufs Handy holen](hilfe:mein-tag-aufs-handy-holen).

## Code für die Windows-App holen {#code}

![Seite „Anmelden“ mit den Knöpfen Code für die Windows-App und Passkey hinzufügen](images/web/signin-web.png)

1. Die Seite „Anmelden“ im Browser öffnen.
2. Mit **Mit Passkey anmelden** anmelden. Im Einzelplatz stattdessen Benutzername und Passwort eintragen.
3. Auf **Code für die Windows-App** klicken. Die Seite zeigt den Code und die Uhrzeit, bis wann er gilt.
4. Den Code in der Windows-App im Feld „ABCD-EFGH“ eintippen und **Anmelden** wählen.

Der Code gilt nur einmal und nur kurz. Läuft er ab, auf der Seite einen neuen holen.

## Einladung annehmen {#einladung}

1. Den Einladungslink aus der Mail öffnen. Die Seite begrüßt die eingeladene Person mit Namen.
2. **Einladung annehmen und Passkey anlegen** wählen und den Passkey bestätigen.
   Das geht mit Fingerabdruck, Gesichtserkennung oder Geräte-PIN. Ein Passwort gibt es dabei nicht.
3. Danach ist die Person angemeldet und kann **Code für die Windows-App** holen.

Der Link gilt 7 Tage und nur einmal. Eine abgelaufene oder zurückgezogene Einladung nimmt die Seite nicht an. Die Leitung lädt dann neu ein.

## Weiteren Passkey hinzufügen {#passkey}

Nach der Anmeldung auf **Passkey hinzufügen** klicken und den Anweisungen des Geräts folgen. Danach steht „Passkey hinzugefügt.“ auf der Seite. Im Einzelplatz gibt es die Passkeys nicht.

## Neues Spa registrieren {#registrieren}

Das geht nur im Betrieb mit Server. Das erste Spa eines Servers lässt sich immer anlegen. Ein weiteres Spa nimmt der Server nur an, wenn der Betreiber das erlaubt. Sonst meldet die Seite, dass sich keine weiteren Spas registrieren lassen.

Auf **Neues Spa registrieren** klicken. Dann Name des Spas, Land, den eigenen Namen und die E-Mail eintragen.

Die Person ist danach Inhaber:in des Spas. Die Person meldet sich danach mit einem Passkey an, ohne Passwort. Das Team lädt sie in der Windows-App unter **Verwaltung** › **Team** ein.

## Gut zu wissen {#hinweise}

- Nach der Einrichtung des Zahlungskontos bei Stripe erscheint diese Seite mit dem Hinweis „Zahlungskonto verbunden“. Weiter geht es in der Windows-App unter **Verwaltung** › **Kassa & Geld** › **Zahlungen**: [Zahlungskonto verbinden](hilfe:stammdaten-zahlungskonto-verbinden).
- In der Entwicklung bietet die Seite Testkonten zur Auswahl an. Im Betrieb gibt es die Testkonten nicht.
- Kann der Browser keine Passkeys, weist die Seite darauf hin. Dann einen aktuellen Browser nehmen.
- Passwort vergessen (Einzelplatz): [Passwort vergessen](hilfe:anmeldung-passwort-vergessen).
