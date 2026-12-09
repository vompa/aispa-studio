# 0013. Gemeinsamer Kundenstamm über Standorte, Gesundheitsdaten getrennt, Anamnese auf drei Wegen

- **Status:** angenommen
- **Datum:** 17.10.2026
- **Entschieden von:** Auftraggeber

## Kontext

Auftraggeber: mehrere Standorte, „die sich den Kundenpool usw. teilen“. Anamnesen enthalten Gesundheitsdaten nach Art. 9 DSGVO. Für den Anamnesebogen verlangte der Auftraggeber, dass Papier immer möglich bleibt.

## Optionen

| Option | Bewertung |
| --- | --- |
| Getrennte Konten je Standort | kein gemeinsamer Kundenstamm |
| Eine Firma für alles | passt nicht zu Gruppen mit getrennten Gesellschaften |
| Gesundheitsdaten frei teilen | rechtlich nicht haltbar ohne Einwilligung |
| Rein digitaler Anamnesebogen | Gäste ohne Handy und Internetausfall bleiben außen vor |
| Gemeinsames Profil, Gesundheitsdaten als eigene Klasse, drei Anamnese-Wege | gewählt |

## Entscheidung

Ein Kundenprofil für alle Standorte, jeder Standort kann eine eigene Firma sein. Vorlieben sehen alle Standorte, Gesundheitsdaten nur mit Einwilligung; die Rezeption sieht nur „Hinweis vorhanden“. Anamnese gleichwertig per Link am Handy, am Tablet per QR-Code oder auf Papier mit Foto und KI-Übernahme; unsichere Felder werden gelb markiert und geprüft.

## Begründung

Kein geprüfter Anbieter belegt, dass getrennte Firmen Kunden und Gutscheine teilen können; kleine Day-Spa-Gruppen sind aber oft so organisiert.

## Folgen und Stand

Anamnese AES-256-GCM verschlüsselt im Schema `health` (PR #9), Tablet, Papier und Foto in PR #15. Behandlungskarte zeigt nur den Stand des Fragebogens, nie den Inhalt (PR #16). Offen: protokollierter Abruf der Gesundheitshinweise auf der Karte.

Nachtrag (02.11.2026, Runde R05 Slice 128, Ä304): API und Web ließen die Rezeption bis dahin die Antworten lesen. Der Auftraggeber hat am 31.10.2026 entschieden, die API zu verschärfen, und am 02.11.2026 festgelegt, wer fotografierte Bögen prüft. Seither gilt das Recht „Anamnese lesen“ (`ViewHealthData`): Inhaber, Manager, Standortleitung und Therapeut:innen lesen die Antworten und dürfen fotografierte Bögen ansehen, prüfen, übernehmen und verwerfen, auch ohne Recht zum Buchen. Die Rezeption sieht nur den Stand und den Hinweis „Anamnese prüfen“; Tablet-Link, Papierbogen und Hochladen eines Fotos bleiben ihr, weil sie keine Antworten liefern. Das Backoffice sieht nichts. Die Abstimmung mit der Datenschutz-Beratung ist offen.

Nachtrag (02.11.2026, Quick-Fix Ä309): Der Auftraggeber hat entschieden, dass für die Anamnese dieselben Grenzen gelten wie für die Kundendaten: Wer im Programm mit Kunden arbeitet, darf sie lesen. Seither hat auch die Rezeption das Recht „Anamnese lesen“ und prüft fotografierte Bögen; das Backoffice sieht weiter nichts, die Berichte nur den Stand. Das Recht bleibt ein eigenes, damit eine spätere Einschränkung nur die Rollentabelle ändert. Die Abstimmung mit der Datenschutz-Beratung gilt nun dieser Regel und ist offen.

Nachtrag (05.11.2026, Aufgabe T-013): Die Regel aus Ä309 ist bestätigt (Auftraggeber); die Abstimmung ist abgeschlossen. Die Tabelle zeigt den Stand nach Ä309.

| Aufruf | Inhaber, Manager, Standortleitung | Rezeption | Therapeut:in | Backoffice |
| --- | --- | --- | --- | --- |
| Stand und Hinweis „Anamnese prüfen“ | ja | ja | ja | nein |
| Antworten lesen | ja | ja | ja | nein |
| Tablet-Link, Papierbogen, Foto hochladen | ja | ja | nein | nein |
| Foto ansehen, prüfen, übernehmen, verwerfen | ja | ja | ja | nein |

Nachtrag (19.11.2026, Block „Behandlung und Kalender“): Gesundheitshinweise auf der Behandlungskarte mit protokolliertem Abruf. Der Auftraggeber hat festgelegt, wer die Hinweise auf der Karte sieht: die Person, die den Gast behandelt, die Rezeption und die Standortleitung (je an ihren Standorten); Inhaber, Manager und Backoffice nicht. Die Karte selbst sagt nur, ob es Hinweise gibt; die Hinweise (nur „Ja“-Antworten und Sonstiges mit Text) kommen erst auf Klick über einen eigenen Aufruf. Jeder Lesezugriff auf Gesundheitsdaten steht seither im Protokoll `HealthDataAccesses` (Person, Zeit, Gast, Termin, Zweck: Behandlungskarte, Bogen im Termin, fotografierter Bogen, Datenschutz-Auskunft), ohne Gesundheitsdaten selbst. Das Protokoll liest nur die Leitung (Recht, Personal zu verwalten). Die Regel aus Ä309 für den Bogen im Termin bleibt unverändert.

Nachtrag (08.12.2026, Aufgabe T-227): Drei Wege fehlten im Protokoll. Der Auftraggeber hat entschieden, sie nur zu protokollieren; Rechte und Antworten des Assistenten bleiben gleich. Entschlüsselt der KI-Assistent für eine Antwort den Bogen eines Gastes, entsteht ein Eintrag mit dem neuen Zweck „KI-Assistent“ (`Assistant`), auch wenn keine Frage mit Ja beantwortet ist; ohne Bogen oder ohne das Recht entsteht keiner. Der Abruf des Fotos eines Papierbogens steht als „fotografierter Bogen“ im Protokoll, die Antwort auf das Übernehmen (sie enthält den Bogen) als „Bogen im Termin“, je mit dem Termin des Fotos. Keine Migration, der Zweck liegt als Text vor. Folge: Die Windows-App liest die Zwecke streng. Eine ältere App an einem neueren Server kann deshalb die Abrufliste eines Gastes mit einem Assistenten-Eintrag nicht laden (nicht ausgeführt). Ein älterer Server an einer Datenbank mit solchen Einträgen wird nicht abgewiesen, weil es keine Migration gibt. Angenommen ist, dass noch keine Version bei Kunden im Betrieb ist.

Nachtrag (08.12.2026, Aufgaben T-249 und T-250): Zwei Wege aus dem Handtest-Lauf sind geschlossen (Auftraggeber: Paket 1 freigegeben). Erstens hat ein Termin eines Gastes ohne Namen noch keine Person, obwohl er technisch auf die buchende Person läuft: kein Bogen, keine Einwilligung, keine Vorlieben und kein Verlauf der buchenden Person; Tablet, Papier, Foto und Bogen lesen mit diesem Termin lehnt der Server ab, ebenso Anamnese-Links und fotografierte Bögen zu einem inzwischen umgehängten Termin. Aufrufe, die nur den Kunden kennen (Übersicht, Bogen ohne Termin, Werbe-Einwilligung, Vorlieben), kann der Server nicht unterscheiden; dort blendet die Oberfläche aus. Zweitens geht ein Krankenstand nicht an ein Sprachmodell: Die KI-Zusammenfassung des Tagesstarts erfährt bei jeder Abwesenheit nur „abwesend“, und der Assistent lässt Antworten mit Krankenstand unformuliert. Offen bleibt, dass eine getippte Frage selbst an das Modell geht.

Nachtrag (08.12.2026, Aufgaben T-263 und T-258, Entscheidung des Auftraggebers): Die Auskunft der buchenden Person lässt bei Terminen und Eintritten eines Gastes ohne Namen auch Stornogrund und Eintrittsnotiz weg. Der Tagesstart gibt der KI keine Gastnamen mehr („Gast“ statt des Namens); Oberfläche und Antwort der Schnittstelle nennen sie weiter.

Nachtrag (09.12.2026, Aufgabe V9, Entscheidung des Auftraggebers): Liest der eigene Tagesplan das Allergie-Kennzeichen (nur ja oder nein) aus dem Bogen eines Gastes, ist das ein Abruf von Gesundheitsdaten. Es entsteht ein Eintrag mit dem neuen Zweck „Allergie-Kennzeichen im Tagesplan“ (`AllergyFlag`), höchstens einer je Person (Konto), Gast und UTC-Kalendertag. Er entsteht, sobald der Bogen gelesen wurde, auch bei der Antwort „nein“; bei gleichzeitigen Abrufen können es mehrere sein (Prüfen und Schreiben sind nicht atomar, kein eindeutiger Index); ohne Bogen, im fremden Plan und bei Terminen ohne Namen entsteht keiner. Keine Migration, der Zweck liegt als Text vor; die API ändert sich nur additiv (ADR 0085). Folge wie am 08.12.2026: Eine ältere Windows-App kann die Abrufliste eines Gastes mit einem solchen Eintrag nicht laden.

## Quellen

- [Ergänzende Themen, Abschnitt 1](../konzepte/ergaenzende-themen.md#1-datenschutz-und-dsgvo)
