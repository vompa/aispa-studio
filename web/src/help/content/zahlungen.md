---
art: einstellung
bereich: Stammdaten
oberflaeche: verwaltung
rollen: inhaber, manager
seite: verwaltung
betrieb: server
---
# Zahlungen

Hier legt das Spa fest, auf welches Konto Online-Zahlungen gehen. Der Ort in der Windows-App ist „Verwaltung“ › „Kassa & Geld“ › „Zahlungen“.

Ändern darf das, wer die Firmendaten pflegen darf (Inhaber und Manager). Die Windows-App zeigt einen eingetragenen Schlüssel nur als „••••“ mit seinen letzten vier Zeichen. Ein leeres Feld behält den gespeicherten Schlüssel.

![Zahlungen in der Windows-App](images/app/verwaltung-zahlungen.png)

## Online-Zahlungen {#online-zahlungen}

Diese Zahlungen laufen online im Kundenbereich:

- Gutscheine, die Gäste online kaufen,
- eingetragene Karten für eine Ausfallgebühr (No-Show-Schutz),
- Ausfallgebühren, die die Kassenaufsicht später belastet. „Kassenaufsicht“ heißt: jeden Beleg stornieren und Bargeld aus der Lade entnehmen.

Das Geld geht immer direkt auf das Stripe-Konto des Spas. AISPA hält kein Geld. Jede Online-Zahlung bekommt trotzdem ihren Beleg an der Kassa des Standorts. Das ist wie bei einer Kartenzahlung vor Ort.

Ganz oben steht der Stand des Zahlungskontos, zum Beispiel „Verbunden. Online-Zahlungen gehen direkt auf das Stripe-Konto des Spas.“ oder „Noch kein Zahlungskonto: online gibt es keine Gutscheine und keine Ausfallgebühr.“

## Wie nimmt das Spa Online-Zahlungen an? {#zahlungsart}

Das Spa hat drei Möglichkeiten. Genau eine davon gilt.

### Mit Stripe verbinden (empfohlen) {#auswahl-connect}

Das Spa verbindet sein eigenes Stripe-Konto mit wenigen Klicks. Das Spa kopiert dafür keine Schlüssel. Stripe fragt Firmendaten und Bankkonto selbst ab. Stripe zahlt direkt an das Spa aus. Stripe verrechnet seine Gebühren mit dem Spa. AISPA behält derzeit keine eigene Gebühr ein.

Steht darunter „Auf diesem Server nicht eingerichtet.“, ist der Server noch nicht als Stripe-Plattform angemeldet. Das richtet der Betreiber von AISPA einmal ein. Die Anleitung steht weiter unten unter „Stripe Connect als Plattform einrichten“. Bis dahin funktionieren die eigenen Stripe-Schlüssel.

### Eigene Stripe-Schlüssel {#auswahl-eigene-schluessel}

Dieser Weg ist für ein Spa, das schon ein Stripe-Konto hat. Das Spa muss das Konto selbst einrichten können. Das Spa trägt den geheimen Schlüssel und das Webhook-Geheimnis aus seinem Stripe-Dashboard ein. Das geht sofort, auch ohne Plattform-Anmeldung.

### Keine Online-Zahlung {#auswahl-keine}

Online gibt es dann keine Gutscheine und keine Ausfallgebühr. Gehört der Server dem Spa selbst (Einzelbetrieb), gilt eine Ausnahme. Ist dort ein Stripe-Konto des Servers eingetragen, gilt stattdessen dieses Konto. Die Oberfläche sagt dann „Es gilt das Stripe-Konto dieses Servers.“

### Wechsel des Kontos {#wechsel}

Eingetragene Karten und frühere Zahlungen gehören zum bisherigen Konto. Nach einem Wechsel belastet oder erstattet AISPA sie nicht mehr. Das geht dann nur noch im Stripe-Dashboard. Die Oberfläche warnt vor dem Wechsel.

## Stripe Connect {#stripe-connect}

1. „Mit Stripe verbinden“ wählen. AISPA legt im Hintergrund ein Stripe-Konto für das Spa an. Dann holt AISPA einen Einrichtungslink („Stripe wird vorbereitet …“).
2. „Stripe öffnen“ öffnet die Einrichtung bei Stripe im Browser. Dort Firmendaten, vertretungsberechtigte Person und Bankkonto angeben.
3. Danach zu AISPA zurückkehren. Die Rückkehrseite im Browser nennt den nächsten Schritt. In der Windows-App **Stand abfragen** wählen.
4. Sobald Stripe das Konto freigibt, steht „Verbunden“ da. Ab dann verkauft der Kundenbereich Gutscheine und verlangt Ausfallgebühren.

Ist die Einrichtung unterbrochen, setzt „Einrichtung bei Stripe fortsetzen“ sie an der letzten Stelle fort. Ein Einrichtungslink gilt bei Stripe nur wenige Minuten. AISPA holt bei Bedarf einen neuen. „Angaben bei Stripe gemacht; Stripe prüft sie noch.“ heißt: Alles ist eingegeben, Stripe prüft noch.

## Eigene Stripe-Schlüssel {#eigene-schluessel}

Geheimer Schlüssel und Webhook-Geheimnis stehen im Stripe-Dashboard unter „Entwickler“. AISPA speichert die Schlüssel verschlüsselt. AISPA zeigt sie nie wieder an, nur ihren Anfang und ihr Ende.

### Geheimer Schlüssel {#geheimer-schluessel}

Ein Schlüssel für echtes Geld beginnt mit `sk_live_`. Ein Schlüssel zur Probe beginnt mit `sk_test_`. Ein eingeschränkter Schlüssel beginnt mit `rk_`. Dieser Schlüssel braucht Schreibrechte für Checkout-Sitzungen, Kunden, Zahlungen und Erstattungen.

Nach dem Speichern prüft AISPA den Schlüssel bei Stripe. Kennt Stripe ihn nicht, ist das Konto nicht bereit. Bei einem Testschlüssel steht „Testschlüssel hinterlegt: Zahlungen sind nur Probe, es fließt kein echtes Geld.“

### Webhook-Geheimnis {#webhook-geheimnis}

Das Webhook-Geheimnis beginnt mit `whsec_`. Ein Webhook ist die Nachricht, mit der Stripe an AISPA eine Zahlung meldet. Das Geheimnis belegt, dass die Nachricht wirklich von Stripe kommt. Ohne das Geheimnis erfährt AISPA nicht, dass eine Zahlung eingegangen ist.

Den Webhook so einrichten:

1. Im Stripe-Dashboard „Entwickler“ › „Webhooks“ › „Endpunkt hinzufügen“ wählen.
2. Als Adresse die Webhook-Adresse eintragen. AISPA zeigt sie nach dem Speichern unter den Feldern an. Die Webhook-Adresse endet auf `/api/hooks/payments/stripe/` und der Kennung des Spas.
3. Diese Ereignisse auswählen: `checkout.session.completed`, `checkout.session.expired`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`.
4. Das angezeigte Signaturgeheimnis (`whsec_…`) kopieren und in AISPA als Webhook-Geheimnis eintragen. Danach „Speichern“ wählen.

## Stripe Connect als Plattform einrichten {#plattform-einrichten}

Diese Anleitung ist für den Betreiber von AISPA, nicht für das einzelne Spa. Der Betreiber macht das einmal je Server. Danach können alle Spas auf diesem Server „Mit Stripe verbinden“ wählen. Die Anmeldung ist eine Vereinbarung mit Stripe. Deshalb schließt nur der Betreiber selbst sie ab.

Stripe Connect ist eine Einstellung des Servers. Ohne Stripe Connect funktioniert alles mit eigenen Stripe-Schlüsseln weiter.

### Was der Betreiber braucht {#plattform-voraussetzungen}

- Ein Stripe-Konto für das Unternehmen, das AISPA betreibt. Zum Konto gehören Firmendaten, Firmenbuchnummer oder UID und ein Geschäftskonto.
- Die öffentliche Adresse des Kundenbereichs, unter der Stripe den Server erreicht (zum Beispiel `https://buchen.example.at`). Die Adresse steht in der Server-Einstellung `OnlineBooking:PublicUrl`.
- Zugriff auf die Einstellungen des Servers (Geheimnisspeicher, Umgebungsvariablen oder user-secrets).

### Bei Stripe anmelden {#plattform-schritte}

1. Unter [dashboard.stripe.com/register](https://dashboard.stripe.com/register) ein Stripe-Konto für den Betreiber anlegen und die Firmenprüfung abschließen (Firmendaten, vertretungsberechtigte Person, Bankkonto).
2. Im Stripe-Dashboard „Connect“ öffnen und die Einrichtung als Plattform starten. Als Geschäftsmodell „Plattform“ wählen. „Plattform“ heißt: Software, über die eigenständige Betriebe (die Spas) Zahlungen ihrer Kundinnen annehmen.
3. Als Kontotyp der verbundenen Konten **Standard** wählen. Dann hat jedes Spa ein vollwertiges eigenes Stripe-Konto mit eigenem Dashboard.
   Jedes Spa ist selbst Händler gegenüber dem Gast. Es trägt Stripe-Gebühren und Rückbuchungen selbst. Es bekommt die Auszahlungen direkt.
   Das passt zu AISPA: Die App erzeugt direkte Zahlungen auf dem Konto des Spas.
4. Das Plattformprofil ausfüllen: was die Plattform macht, Branche Wellness und Spa, Länder Österreich, Deutschland, Schweiz. Den Bedingungen für Connect zustimmen. Stripe prüft das Profil. Die Prüfung kann einige Tage dauern.
5. Unter „Connect“ › „Einstellungen“ das Erscheinungsbild der Einrichtung festlegen (Name „AISPA Studio“, Symbol, Farbe). Das sehen die Spas, wenn sie „Stripe öffnen“ klicken.
6. Zuerst im **Testmodus** weitermachen: Unter „Entwickler“ › „API-Schlüssel“ den geheimen Schlüssel kopieren (`sk_test_…`).
7. Unter „Entwickler“ › „Webhooks“ einen Endpunkt anlegen, der **Ereignisse von verbundenen Konten** empfängt.
   Adresse: die öffentliche Adresse plus `/api/hooks/payments/stripe`, also zum Beispiel `https://buchen.example.at/api/hooks/payments/stripe`.
   Ereignisse: `account.updated`, `checkout.session.completed`, `checkout.session.expired`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`.
   Das Signaturgeheimnis (`whsec_…`) kopieren.

### Am Server einschalten {#plattform-server}

Diese Einstellungen setzen und den Server neu starten. Schlüssel gehören in den Geheimnisspeicher oder in Umgebungsvariablen, nie in Dateien im Repository.

- `OnlineVouchers:Stripe:Connect` = `true`
- `OnlineVouchers:Stripe:SecretKey` = der geheime Schlüssel der Plattform
- `OnlineVouchers:Stripe:ConnectWebhookSecret` = das Signaturgeheimnis aus dem Webhook
- `OnlineBooking:PublicUrl` = die öffentliche Adresse des Kundenbereichs

In Umgebungsvariablen (Docker, Windows-Dienst) den Doppelpunkt als zwei Unterstriche schreiben. Zum Beispiel: `OnlineVouchers__Stripe__Connect=true`. Auf einem Entwicklungsrechner geht es mit `dotnet user-secrets set "OnlineVouchers:Stripe:Connect" "true" --project src/AispaStudio.Api`.

### Ausprobieren und live schalten {#plattform-live}

1. In AISPA unter „Verwaltung“ › „Kassa & Geld“ › „Zahlungen“ ist „Mit Stripe verbinden“ jetzt wählbar. Mit einem Test-Spa einmal alles durchspielen:
   Das Test-Spa verbinden. Die Einrichtung bei Stripe mit Testdaten abschließen.
   Im Kundenbereich einen Gutschein mit einer Stripe-Testkarte kaufen. Prüfen, dass der Beleg an der Kassa entsteht.
2. Wenn alles passt, im Stripe-Dashboard den Testmodus verlassen. API-Schlüssel und Webhook im Live-Modus noch einmal anlegen (`sk_live_…`, neuer Webhook mit neuem Geheimnis). Dann die Werte am Server ersetzen.

### Gut zu wissen {#plattform-hinweise}

- Auf einer Plattform zahlt der Schlüssel der Plattform nie selbst. Jede Zahlung läuft auf dem verbundenen Konto des jeweiligen Spas.
- Ohne `Connect` gilt ein am Server eingetragener Schlüssel (mit `OnlineVouchers:Stripe:WebhookSecret`) als Konto des Servers. Dieses Konto gilt für Spas ohne eigenes Zahlungskonto. Das ist für einen Server gedacht, der einem einzigen Spa gehört.
- `OnlineVouchers:PaymentProvider` = `None` schaltet Online-Zahlung am ganzen Server ab. Der Wert `Test` simuliert Zahlungen für Spas ohne Konto (nur zum Ausprobieren).
- Die Schlüssel der Spas (eigene Schlüssel) sind an den Schlüsselring des Servers gebunden. Wechselt ein Spa auf einen anderen Server, trägt es die Schlüssel dort neu ein.
