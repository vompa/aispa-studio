---
art: ablauf
bereich: Kalender
oberflaeche: windows-app
rollen: rezeption, therapeut, leitung, inhaber, manager
seite: kalender
stichwoerter: Anamnese, Gesundheitsfragebogen, Fragebogen, Bogen, Tablet, QR-Code, Papierbogen, drucken, Foto, Scan, prüfen, bestätigen, Antworten, health questionnaire, anamnesis
---
# Anamnese am Termin

Im Terminfenster steht die Karte **Anamnese**. Sie zeigt, ob ein Bogen vorliegt und wie lange er gilt.

Die Anamnese ist der Gesundheitsfragebogen des Gastes. Fehlt der Bogen, füllt der Gast ihn am Tablet oder auf Papier aus. Die Antworten liest jede Person, die Kunden sieht. Das Backoffice liest sie nicht.

## Antworten lesen {#lesen}

1. Den Termin im Kalender anklicken. Rechts öffnet sich das Terminfenster.
2. In der Karte **Anamnese** auf **Ansehen** klicken. Die Antworten erscheinen. Ein „Ja“ erscheint hervorgehoben.
3. Zum Schluss auf **Ausblenden** klicken.

Die App lädt die Antworten erst mit dem Klick. Die Antworten stehen nur in der Karte.

## Gast ohne Namen {#ohne-namen}

Bei „Gast 2 · Name folgt“ gibt es keine Karte **Anamnese**. Erst [den Namen nachtragen](hilfe:kalender-paar-und-spa-tag#ohne-namen). Ein Anamnese-Link zu einem Termin gilt nicht mehr, sobald der Termin einer anderen Person gehört.

## Wer hat gelesen? {#abrufe}

Inhaber, Manager und Standortleitung sehen in der Karte **Anamnese** den Knopf **Abrufe ansehen**. Er listet, wer die Gesundheitsdaten des Gastes wann gelesen hat. Die neuesten stehen zuerst. Die Liste nennt diese Arten:

- **Behandlungskarte:** Gesundheitshinweise in „Mein Tag“ ([Eigenen Tag ansehen](hilfe:mein-tag-eigenen-tag-ansehen#gesundheit)).
- **Bogen im Termin:** **Ansehen** in dieser Karte oder **Übernehmen** eines Papierbogens.
- **Fotografierter Bogen:** der Vorschlag oder das Foto beim Prüfen eines Papierbogens.
- **Datenschutz-Auskunft:** die Auskunft als PDF mit den Antworten.
- **KI-Assistent:** eine Frage nach dem Fragebogen ([Den KI-Assistenten fragen](hilfe:ki-assistent-fragen)).
- **Allergie-Kennzeichen im Tagesplan:** der eigene Tagesplan liest den Bogen, meist einmal je Person, Gast und Tag.

Beim Öffnen von **Papierbogen prüfen** entstehen mehrere Einträge **Fotografierter Bogen**.

![Abrufe in der Karte Anamnese](images/app/termin-anamnese-abrufe.png)

## Am Tablet ausfüllen {#tablet}

1. Unter **Sprache des Bogens** die Sprache des Gastes wählen.
2. Auf **Am Tablet ausfüllen** klicken. Die Karte zeigt einen QR-Code und den Link.
3. Den Code mit dem Tablet scannen oder auf **Im Browser öffnen** klicken.

Der Link gilt kurz und nur einmal. Die Karte nennt die Uhrzeit, bis zu der der Link gilt.

Im Einzelplatz erreicht kein Tablet und kein Handy den Link. Dort fehlt der QR-Code. **Im Browser öffnen** auf dem PC wählen, auf dem AISPA Studio läuft.

## Papierbogen drucken {#papier}

1. Unter **Sprache des Bogens** die Sprache des Gastes wählen.
2. Auf **Papierbogen drucken** klicken. Der Standardbrowser öffnet den Bogen und den Druckdialog.

Der QR-Code auf dem Bogen führt zum selben Bogen im Kundenbereich. Der Gast nutzt ihn, wenn er lieber das Handy nimmt. Im Einzelplatz erreicht kein Handy den Bogen, der QR-Code fehlt dort. Der Gast füllt den Bogen auf Papier aus.

## Foto hochladen und prüfen {#foto}

1. Auf dem Papierbogen nachsehen, ob der Gast die Einwilligung angekreuzt hat. Nur dann **Einwilligung auf dem Bogen angekreuzt** ankreuzen.
   - Ohne Haken liest die KI den Bogen nicht. Die Felder im Dialog bleiben leer. Das Team überträgt die Antworten von Hand.
   - Mit eingerichtetem Claude nennt die Einwilligung auf dem Papier den KI-Dienst. Bögen ohne diesen Satz nicht mit KI lesen.
   - Der Haken gilt nur für ein Foto. Beim nächsten Foto neu ankreuzen.
2. Auf **Foto hochladen** klicken und das Foto des ausgefüllten Bogens wählen. Der Dialog **Papierbogen prüfen** öffnet sich, auch an der Rezeption. Ohne das Recht, Gesundheitsdaten zu lesen, öffnet sich kein Dialog. Das Foto wartet in der Karte, bis jemand mit Leserecht es prüft.
3. Mit Haken warten, bis die KI den Bogen gelesen hat. Links steht das Foto, rechts der Vorschlag.
4. Jede Antwort mit dem Foto vergleichen. Gelbe Felder sind unsicher. Ändert jemand ein gelbes Feld oder wählt eine Antwort, sieht es wieder normal aus.
5. Erst auf dem Papierbogen prüfen, ob er unterschrieben und die Einwilligung angekreuzt ist.
   - Im Feld **Name wie auf dem Bogen** den Namen eintragen. Dann **Der Bogen ist unterschrieben** und **Einwilligung ist auf dem Papier angekreuzt** ankreuzen.
   - Fehlt die Unterschrift oder das Kreuz, nichts ankreuzen. **Übernehmen** speichert den Bogen dann nicht. Den Gast den Bogen zuerst ergänzen lassen.
6. Auf **Übernehmen** klicken. Die Karte zeigt den neuen Stand.

Erst **Übernehmen** speichert den Bogen. **Schließen** speichert nichts. Das Foto wartet in der Karte unter **Prüfen**. **Foto verwerfen** löscht das Foto ohne weitere Rückfrage.

## Gut zu wissen {#gut-zu-wissen}

- Den Stand sieht, wer den Kalender sieht.
- **Ansehen** und **Prüfen** sehen alle, die Gesundheitsdaten lesen dürfen. Das sind Inhaber, Manager, Standortleitung, Therapeut:innen und die Rezeption, auch ohne Recht zum Buchen.
- Tablet, Papierbogen und **Foto hochladen** sehen alle, die buchen dürfen.
- Die Druckdatei enthält Name, Termin und Link, nie Antworten. Die App löscht sie nach fünf Minuten. Endet die App vorher, löscht sie die Datei beim nächsten Druck.
- Fotos verkleinert die App vor dem Hochladen. Die Dateiauswahl zeigt die passenden Formate.
