# Handtests: Hilfe und Assistent

Start: `dotnet run --project src/AispaStudio.AppHost` mit Beispieldaten, im Aspire-Dashboard die Ressource `windows-app` starten, als Rezeption anmelden, Standort Wien. Abweichungen stehen am Abschnitt.

## Assistent in der Leiste „KI und Hilfe“

1. Auf einer Seite außerhalb des Kalenders (z. B. **Kassa**) die Leiste „KI und Hilfe“ mit Strg+Leertaste öffnen und einen Gast mit nächstem Termin nennen, z. B. „schick der Moser den Bogen“. Der Kalender muss den Standort des Gasts zeigen.
Expected: Der Assistent bietet den Auftrag an (Knopf „Termin mit Anamnese öffnen“).
Quelle: #007.1 (T-022) · Stand: gesehen 30.11.2026

2. Den Vorschlag anklicken, den Abschnitt „Anamnese“ und den Hinweis oben im Panel ansehen.
Expected: Der Kalender öffnet den Termin, und der Abschnitt „Anamnese“ liegt ganz im Bild (inklusive „Foto hochladen“); der Fokus steht dort. Der Hinweis „Vom KI-Assistenten geöffnet …“ steht noch da; kein Weg (Tablet, Papier, Foto) ist vorgewählt.
Quelle: #007.2, #007.3 (T-022) · Stand: offen

3. Zwei Fragen stellen, z. B. „wer ist heute noch frei“, und unter dem Fragefeld „Zuletzt gefragt“ ansehen.
Expected: „Zuletzt gefragt“ zeigt die frühere Frage; die gerade gestellte Frage steht mit ihrer Antwort darüber und nicht noch einmal in der Liste (Befund 21c). Nach dem erneuten Öffnen des Panels stehen beide Fragen in der Liste.
Quelle: #014.1 (T-029) · Stand: gesehen 30.11.2026 (nach dem erneuten Öffnen des Panels zeigt „Zuletzt gefragt“ beide Fragen; unmittelbar nach der zweiten Frage steht die letzte nur als offene Antwort darüber und die Überschrift „Zuletzt gefragt“ ist am oberen Rand des Panels abgeschnitten; der Assistent antwortet auch ohne Claude-Schlüssel; Erwartung am 30.11.2026 berichtigt)

4. Die Leiste offen lassen und über Mitternacht (bis höchstens eine Stunde danach) warten; danach im Fragefeld Pfeil nach oben drücken. Der Test beginnt vor 24 Uhr.
Expected: „Zuletzt gefragt“ ist leer, ohne dass die Leiste geschlossen oder etwas gefragt wurde; eine offene Frage mit Antwort bleibt stehen. Pfeil nach oben bringt die Fragen von gestern nicht zurück.
Quelle: #014.2, #014.3 (T-029) · Stand: offen

5. Mit KI-Schlüssel: In der Leiste „Wann ist morgen eine Massage frei?“ fragen und eine Zeit anklicken.
Expected: Unter „Für wen?“ stehen Suchfeld und **Neuer Gast …**.
Quelle: #105.1 (Leiste „KI und Hilfe“, neuer Gast) · Stand: Sonderumgebung: Claude-Schlüssel

6. „Mara Neu“ ins Suchfeld tippen, **Neuer Gast …** klicken, eine Telefonnummer ergänzen und **Anlegen** klicken.
Expected: Vor- und Nachname waren schon eingetragen; nach dem Anlegen steht „Mara Neu“ unter „Für wen?“, **Termin buchen** ist bereit. In **Kunden** gibt es Mara Neu.
Quelle: #105.2 (Leiste „KI und Hilfe“, neuer Gast) · Stand: Sonderumgebung: Claude-Schlüssel

## Handbuch an der App

7. In der Leiste **KI und Hilfe** „Termin buchen“ aufschlagen und den Kalenderkopf daneben vergleichen.
Expected: Das Handbuch nennt den Knopf **Termin**, so steht er im Kopf.
Quelle: #037.1 (Rezeptions-Lücken H) · Stand: gesehen 30.11.2026 (Handbuch „Termin buchen“ nennt im Abschnitt „Mit Taste oder Knopf“ den Knopf „Termin“ im Kalenderkopf; so steht er dort: „+ Termin“)

8. „Paar und Spa-Tag“ und „Termin stornieren“ aufschlagen, einen Teil einer Paarbuchung anklicken.
Expected: Der Kasten im Terminfenster heißt **Paar**; **Ganze Buchung stornieren** fragt nach, wie beschrieben.
Quelle: #037.2 (Rezeptions-Lücken H) · Stand: offen

9. „Gutschein einlösen“ aufschlagen und in der **Kassa** das Feld **Gutschein-Code** ansehen.
Expected: Beispiel und Platzhalter haben die Form `K7M3-Q9XA-B2CD`.
Quelle: #037.3 (Rezeptions-Lücken H) · Stand: gesehen 30.11.2026 (Platzhalter „z. B. K7M3-Q9XA-B2CD“ im Feld Gutschein-Code der Kassa, dasselbe Beispiel im Handbuch „Gutschein einlösen“)

10. „Kunden“ aufschlagen und eine Kundenkarte öffnen.
Expected: Kein Knopf **Bearbeiten** neben dem Kopf; der Weg geht über **…** › **Bearbeiten (Name, Anrede, Kontakt, Notiz)** oder den Stift **Notiz ändern**, wie beschrieben.
Quelle: #037.4 (Rezeptions-Lücken H) · Stand: offen (Kundenkarte gesehen: kein Knopf „Bearbeiten“ neben dem Kopf, im Menü „…“ steht „Bearbeiten (Name, Anrede, Kontakt, Notiz)“; Handbuchtext „Kunden“ und der Stift „Notiz ändern“ nicht gegengelesen)

11. In der **Hilfe** das Thema `ki-assistent-fragen` öffnen und die Bilder `ki-und-hilfe-buchen`, `ki-auftrag-buchen`, `ki-antwort-liste`, `ki-antwort-fehler` und `ki-betrieb-*` ansehen.
Expected: „Neu beginnen“ steht im Kopf neben dem Kreuz; `ki-auftrag-buchen` zeigt „Neuer Termin“ vorausgefüllt mit Hinweis über „Termin buchen“. Alle Bilder zeigen die aktuelle Leiste (Kopf mit Kreuz, ohne alten Knopf in der Zeile „Assistent“).
Quelle: #011.1, #011.2 (T-026) · Stand: offen (gesehen: ki-und-hilfe-buchen mit „Neu beginnen“ neben dem Kreuz, ki-auftrag-buchen mit „Neuer Termin“ vorausgefüllt und Hinweis über „Termin buchen“, Bild „Neuer Gast direkt in der Leiste“; ki-antwort-liste, ki-antwort-fehler und ki-betrieb-* nicht angesehen)

12. Die Bilder `kunden-bearbeiten`, `kunden-bearbeiten-fehler`, `kunden-kennzeichen`, `kunden-vorlieben` und `kassa-belege` ansehen.
Expected: Die Masken stimmen mit der laufenden App überein (gleiche Beschriftungen, keine alten Spalten).
Quelle: #011.3 (T-026) · Stand: offen

13. Das Thema „Dienst für einen Tag planen oder ändern“ öffnen und `verwaltung-team-karte-dienstplan` ansehen.
Expected: Der Tag steht als Feld an der Zelle.
Quelle: #011.4 (T-026) · Stand: gesehen 30.11.2026 (Handbuchbild „Tag im Dienstplan planen, auf der Personenkarte“ zeigt das Feld mit Dienst, Notiz und Speichern direkt an der Zelle des Tages)

14. Als Inhaberin die Hilfe aus der App öffnen (WebView2; alternativ im Browser `/help/`) und in der linken Themenliste eine Gruppe wie „Kalender“ aufklappen.
Expected: Gruppentitel („Kalender“, „Erste Schritte“) sind deutlich lesbar (14 px, fett, grau), die Themeneinträge darunter größer (16 px), keine Zeile wirkt gedrängt, Zeilen mit zwei Zeilen Text sind lesbar.
Quelle: #142.1 (T-114) · Stand: gesehen 30.11.2026 (Gruppentitel grau und halbfett kleiner, Themeneinträge darunter größer, zweizeilige Einträge lesbar; Pixelgrößen nicht gemessen)

15. Ein Thema öffnen und rechts (ab 1180 px Fensterbreite) „Auf dieser Seite“ ansehen; das Fenster schmal ziehen und „Inhalt“ über dem Text ansehen.
Expected: Titel und Einträge haben 14 px; der gelesene Abschnitt ist fett mit Strich in der Akzentfarbe.
Quelle: #142.2 (T-114) · Stand: gesehen 30.11.2026 (rechts „Auf dieser Seite“ mit fett hervorgehobenem gelesenem Abschnitt und Strich in der Akzentfarbe; bei schmalem Fenster steht „Inhalt“ aufklappbar über dem Text, Titel fett; Pixelgrößen nicht gemessen)

16. Mit Tab durch die Liste gehen, einen Eintrag mit Enter öffnen.
Expected: Fokusring sichtbar, Thema öffnet; der gewählte Eintrag bleibt als Pille hervorgehoben.
Quelle: #142.3 (T-114) · Stand: gesehen 30.11.2026 (Tab bis zum Eintrag mit sichtbarem Fokusring, Enter öffnet das Thema, der gewählte Eintrag bleibt als Pille umrandet)

17. Die Hilfe auf Handybreite (etwa 400 px) ansehen.
Expected: Nichts läuft über den Rand, kein waagerechtes Scrollen.
Quelle: #142.4 (T-114) · Stand: offen

18. Im Kalender die Hilfe im Panel **KI und Hilfe** öffnen (Strg+Leertaste) (Erwartung überholt?: früher „Hilfe-Schublade“).
Expected: Das Panel sieht aus wie vorher.
Quelle: #142.5 (T-114) · Stand: offen

## Verwaltung › Kontakt › KI (Inhaberin)

Start dieses Abschnitts: als Inhaberin anmelden, **Verwaltung** › **Kontakt** › **KI** öffnen. Für die ersten Schritte ohne `Ai:Claude:ApiKey` in User-Secrets und Umgebung starten; für die Schritte mit „Claude-Schlüssel“ einen echten Schlüssel aus der Claude Console bereithalten.

19. Die Maske ansehen.
Expected: Bei Claude steht „Aus: es ist kein API-Schlüssel gesetzt.“, darunter „API-Schlüssel“ mit Fragezeichen und „Kein Schlüssel eingetragen.“. **Speichern** ist gesperrt, solange das Feld leer ist; **Prüfen** und **Entfernen** sind gesperrt.
Quelle: #138.1 (T-111) · Stand: gesehen 30.11.2026

20. Einen ungültigen Text wie „hallo“ eintragen und **Speichern** klicken.
Expected: Eine rote Meldung erklärt, dass der Schlüssel mit „sk-ant-“ beginnt und wo er steht. Nichts ist gespeichert.
Quelle: #138.2 (T-111) · Stand: gesehen 30.11.2026 (rote Meldung: „Das sieht nicht nach einem Claude-Schlüssel aus. Er beginnt mit „sk-ant-“ und steht in der Claude Console unter „API Keys“.“; nichts gespeichert; die Meldung bleibt stehen, auch nachdem das Feld wieder geleert ist)

21. Den echten Schlüssel einfügen und **Speichern** klicken.
Expected: Das Feld ist wieder leer, die Zeile zeigt „Eingetragen: sk-ant-…“ mit den letzten vier Zeichen, bei Claude steht „Eingeschaltet.“, ohne Neustart. Der Schlüssel steht nirgends im Klartext, auch nicht im Log der API im Aspire-Dashboard.
Quelle: #138.3 (T-111) · Stand: Sonderumgebung: Claude-Schlüssel

22. **Prüfen** klicken.
Expected: Grüne Meldung „Der Schlüssel ist gültig: Claude hat geantwortet.“.
Quelle: #138.4 (T-111) · Stand: Sonderumgebung: Claude-Schlüssel

23. In der Verwaltung **Berichte** öffnen und **Mit KI auswerten** ansehen.
Expected: Der Knopf ist bedienbar, ohne Neustart der API.
Quelle: #138.5 (T-111) · Stand: Sonderumgebung: Claude-Schlüssel

24. Zurück zu **KI**, **Entfernen** klicken, in der Rückfrage zuerst **Abbrechen**, dann noch einmal **Entfernen** und **Entfernen**.
Expected: Nach „Abbrechen“ bleibt alles. Danach steht „Kein Schlüssel eingetragen.“ und bei Claude „Aus: …“. Im Management-Bericht ist **Mit KI auswerten** wieder gesperrt.
Quelle: #138.6 (T-111) · Stand: Sonderumgebung: Claude-Schlüssel

25. Beim Fragezeichen neben „API-Schlüssel“ klicken.
Expected: Die Hilfe „Claude-Schlüssel eintragen“ öffnet sich.
Quelle: #138.8 (T-111) · Stand: gesehen 30.11.2026

26. Mit gültigem Claude-Schlüssel (in der App eingetragen oder `Ai:Claude:ApiKey`), ohne `Ai:Claude:Model` und `Ai:Claude:ModelExtract`: die Maske **KI** öffnen.
Expected: Unter „Eingeschaltet.“ steht „Modelle: claude-opus-5-5 für Texte, claude-haiku-5-5 zum Auslesen von Mails, Lieferscheinen und Bögen.“
Quelle: #141.1 (T-112b), #145.1 (T-119) · Stand: Sonderumgebung: Claude-Schlüssel

27. Bei einem frischen Betrieb den Abschnitt „Verbrauch (letzte 30 Tage)“ ansehen.
Expected: Unter der Überschrift steht „Noch keine Aufrufe gemessen.“, daneben ein Fragezeichen.
Quelle: #140.1 (T-112a) · Stand: Sonderumgebung: Claude-Schlüssel

28. Im Assistenten eine Frage stellen, etwa „Was steht morgen an?“, dann die Maske **KI** neu öffnen.
Expected: Die Tabelle zeigt Zeilen wie „Assistent: Frage verstehen“ mit dem Modell, mindestens einem Aufruf und Zahlen bei Tokens Eingang und Tokens Ausgang. Es steht kein Geldbetrag da.
Quelle: #140.2 (T-112a) · Stand: Sonderumgebung: Claude-Schlüssel

29. Zwei Mails mit Terminwunsch kurz nacheinander an das Postfach der Terminannahme schicken, etwa „Lava-Hot-Stone-Massage am Freitag um 15 Uhr“, und im Posteingang abwarten, bis beide gelesen sind.
Expected: Bei beiden ist die richtige Behandlung erkannt, und es stehen passende Vorschläge oder ein Termin da.
Quelle: #141.2 (T-112b) · Stand: Sonderumgebung: Claude-Schlüssel

30. Die Maske **KI** neu öffnen und die Tabelle „Verbrauch (letzte 30 Tage)“ ansehen.
Expected: „Terminwunsch lesen“ steht mit `claude-haiku-5-5`, „Antwortentwurf“ mit `claude-opus-5-5`. Bei „Terminwunsch lesen“ ist „Cache gelesen“ größer als 0, sobald System-Prompt und Katalog zusammen lang genug für den Cache sind (Spa mit vielen Behandlungen).
Quelle: #141.3 (T-112b) · Stand: Sonderumgebung: Claude-Schlüssel

31. Beim Fragezeichen neben „Verbrauch (letzte 30 Tage)“ klicken.
Expected: Die Hilfe „KI“ öffnet sich beim Abschnitt „Verbrauch“.
Quelle: #140.5 (T-112a) · Stand: gesehen 30.11.2026 (Hilfe „Verbrauch“ aus dem Thema KI öffnet sich im Panel)

## Stichprobe vor dem ersten Betrieb: kleines Modell gegen großes beim Auslesen

Zweck: Der Auftraggeber prüft vor dem ersten echten Betrieb, ob `claude-haiku-5-5` handschriftliche Anamnesebögen und Lieferscheine so gut liest wie `claude-opus-5-5` (Entscheidung 27.11.2026: Haiku bleibt Vorgabe bis zur Messung).
Vorbereitung: je 10 echte, handschriftlich ausgefüllte Anamnesebögen und 10 Lieferscheine (gemischt: sauber, schief fotografiert, schwer lesbar), ohne echte Gästedaten oder mit Einwilligung; ein Betrieb mit den passenden Artikeln und offenen Bestellungen; für jedes Blatt eine Zeile in einer Vergleichstabelle (Blatt, Feld, richtig laut Papier, Haiku, Opus). Start mit gültigem Claude-Schlüssel, ohne `Ai:Claude:ModelExtract` (Vorgabe Haiku).

32. Die 10 Bögen im Termin-Panel über die Karte **Anamnese** als Papierbogen fotografieren und beim Prüfen jede erkannte Antwort mit dem Papier vergleichen, ohne zu bestätigen; die 10 Lieferscheine am Handy über **Lieferschein fotografieren (optional)** einlesen und Menge, Charge und Ablaufdatum je Position vergleichen, ohne zu buchen. Ergebnis in die Spalte „Haiku“.
Expected: Jede Abweichung steht als „Bitte prüfen: …“ da oder ist in der Tabelle als falsch erkannt vermerkt.
Quelle: #145.2 (T-119) · Stand: Sonderumgebung: Claude-Schlüssel

33. Die AppHost beenden, `Ai:Claude:ModelExtract` auf `claude-opus-5-5` setzen (`dotnet user-secrets set "Ai:Claude:ModelExtract" "claude-opus-5-5" --project src/AispaStudio.Api`), neu starten, die Maske **KI** öffnen und Schritt 32 mit denselben 20 Blättern wiederholen. Ergebnis in die Spalte „Opus“.
Expected: Die Zeile „Modelle“ nennt zweimal `claude-opus-5-5`; die Maske **KI** nennt jetzt `claude-opus-5-5` auch zum Auslesen.
Quelle: #141.5 (T-112b), #145.3 (T-119) · Stand: Sonderumgebung: Claude-Schlüssel

34. Die Maske **KI** öffnen und unter „Verbrauch (letzte 30 Tage)“ die Zeilen „Anamnesebogen lesen“ und „Lieferschein lesen“ je Modell ablesen.
Expected: Je Modell 10 Aufrufe je Aufgabe mit Tokens; daraus lassen sich die Kosten je Blatt vergleichen.
Quelle: #145.4 (T-119) · Stand: Sonderumgebung: Claude-Schlüssel

35. Auswerten: Anteil falsch gelesener Felder je Modell, getrennt nach Bogen und Lieferschein; dazu Fälle, in denen Haiku falsch lag, ohne „Bitte prüfen“ zu zeigen.
Expected: Entscheidung des Auftraggebers: Haiku bleibt, oder `Ai:Claude:ModelExtract` wird für den Betrieb auf Opus gesetzt. Danach den Eintrag mit `dotnet user-secrets remove "Ai:Claude:ModelExtract" --project src/AispaStudio.Api` entfernen, wenn Haiku bleibt.
Quelle: #145.5 (T-119) · Stand: Sonderumgebung: Claude-Schlüssel

## Technische Prüfschritte

36. Die API mit `Ai__Claude__ApiKey=sk-ant-…` (beliebiger Text mit diesem Anfang) neu starten und **Verwaltung** › **Kontakt** › **KI** öffnen.
Expected: Die Zeile zeigt „Aus der Konfiguration gesetzt: sk-ant-…“. Feld, **Speichern** und **Entfernen** sind gesperrt; beim Zeigen auf sie erklärt ein Hinweis, dass der Schlüssel nur am Server zu ändern ist. **Prüfen** meldet bei einem erfundenen Schlüssel „Der Schlüssel ist ungültig …“.
Quelle: #138.7 (T-111) · Stand: offen

37. Im Aspire-Dashboard das Log der API nach „Claude-Aufruf“ durchsuchen (nach Schritt 28 und nach Schritt 29).
Expected: Je Aufruf ein Eintrag mit Aufgabe, Modell, Tokens und Spa, ohne Text der Frage und ohne Schlüssel. Beim zweiten „Terminwunsch lesen“ stehen Tokens bei „Cache gelesen“, beim ersten bei „Cache geschrieben“; kein Fehler 400 von Claude.
Quelle: #140.3 (T-112a), #141.4 (T-112b) · Stand: Sonderumgebung: Claude-Schlüssel

38. Als Rezeption anmelden und `GET /api/v1/system/ai/usage` aufrufen (oder die Verwaltung öffnen).
Expected: 403; der Reiter KI erscheint nicht.
Quelle: #140.4 (T-112a) · Stand: Sonderumgebung: Rollenwechsel

## Gestrichen

- #003 alle Schritte (T-018): abgeschlossen ☑
- #013 alle Schritte (T-028): abgeschlossen ☑

Result: ☐
