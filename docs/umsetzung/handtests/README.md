# Handtests nach Themen

Je Maske ein Prüfgang, den eine Person in einem Zug an der laufenden App durchgeht. Die Blöcke je Aufgabe bis T-155 stehen unverändert im [Archiv](archive-2026-11.md); neue Aufgaben tragen ihren Block im [Eingang](../handtests.md) ein.

## Übersicht

| Thema | Schritte | offen | gesehen | nicht bestanden | Sonderumgebung | durch Test belegt | zuletzt gesehen | Result |
|---|---:|---:|---:|---:|---:|---:|---|---|
| [Kalender](calendar.md) | 77 | 24 | 44 | 2 | 5 | 2 | 08.12.2026 | ☒ |
| [Kunden](customers.md) | 20 | 7 | 6 | 0 | 6 | 1 | 08.12.2026 | ☐ |
| [Verlauf und Anfragen](history-and-requests.md) | 41 | 21 | 17 | 0 | 0 | 3 | 08.12.2026 | ☐ |
| [Kassa](pos.md) | 51 | 12 | 18 | 1 | 20 | 0 | 08.12.2026 | ☒ |
| [Kassa einrichten](pos-setup.md) | 23 | 0 | 17 | 0 | 6 | 0 | 28.11.2026 | ☑ |
| [Lager](stock.md) | 11 | 2 | 9 | 0 | 0 | 0 | 30.11.2026 | ☐ |
| [Team und Wochenplan](team.md) | 39 | 13 | 23 | 0 | 3 | 0 | 08.12.2026 | ☐ |
| [Zahlen und Berichte](reports.md) | 61 | 12 | 19 | 3 | 27 | 0 | 30.11.2026 | ☒ |
| [Verwaltung](admin.md) | 22 | 5 | 11 | 0 | 6 | 0 | 30.11.2026 | ☐ |
| [Hilfe und Assistent](help-and-assistant.md) | 38 | 9 | 12 | 0 | 17 | 0 | 30.11.2026 | ☐ |
| [Leiste, Farbschema, Schrift, Start und Beenden](shell.md) | 36 | 5 | 20 | 1 | 10 | 0 | 08.12.2026 | ☒ |
| [Handy-Apps, Kundenbereich und Mails](web-apps.md) | 25 | 18 | 3 | 0 | 4 | 0 | 08.12.2026 | ☐ |
| [Export, Import und PDF-Ausgaben](export-and-pdf.md) | 67 | 44 | 7 | 2 | 14 | 0 | 08.12.2026 | ☒ |
| [Prüfungen mit eigener Umgebung](special-setups.md) | 72 | 1 | 0 | 0 | 71 | 0 | – | ☐ |
| **Summe** | 583 | 173 | 206 | 9 | 189 | 6 | | |

Aus 779 Schritten in 161 Blöcken des Archivs sind 583 Schritte geworden. Die Zahlen schreibt ein Skript aus den Themendateien; nach einem Prüfgang werden sie neu erzeugt.

## Format

Jede Themendatei beginnt mit einer Zeile `Start:` für das ganze Thema. Darunter stehen Abschnitte in der Reihenfolge, in der die Maske bedient wird. Je Schritt drei Zeilen:

```
12. <Handlung>
Expected: <Erwartung an die heutige Oberfläche>
Quelle: #134.5 (T-104), #044.1 · Stand: offen
```

- `Quelle:` nennt Blocknummer und Schritt im Archiv (`#NNN.S`), in Klammern die Aufgabe. Die Tabelle unten führt von der Blocknummer zum Block.
- `Stand:` ist `offen`, `gesehen TT.MM.JJJJ`, `nicht bestanden: <was>`, `Sonderumgebung: <welche>` oder `durch Test belegt: <Testklasse.Methode>`.
- „Gestrichen“ am Ende jeder Datei nennt jeden Schritt, der nicht übernommen ist, mit Grund: doppelt zu einem Schritt, überholt mit Beleg aus dem Code oder abgeschlossen.
- `Result:` gilt für den ganzen Prüfgang.

## Regeln

- Die prüfende Sitzung trägt nur den Stand je Schritt ein. Die leitende Sitzung setzt `Result: ☑`, sobald kein Schritt mehr `offen` oder `nicht bestanden` ist, und `Result: ☒` mit kurzer Notiz bei einem nicht bestandenen Schritt (Auftraggeber, 30.11.2026). Schritte mit `Sonderumgebung` halten das Häkchen nicht auf; sie stehen gesammelt in [special-setups.md](special-setups.md) oder bleiben am Schritt sichtbar.
- Ein Designfehler aus einem Prüfgang wird in derselben Aufgabe behoben; eine überholte Erwartung wird am Schritt berichtigt.
- Beim Rundenabschluss wandern die Blöcke aus dem Eingang als Schritte in die passende Themendatei, mit der Aufgabe als Quelle.
- Ändert sich eine Maske, ändert dieselbe Aufgabe die betroffenen Schritte.

## Blöcke im Archiv

| Block | Titel im Archiv | Zeile | Thema |
|---|---|---:|---|
| #001 | T-015 – Keine Stempeluhr in „Mein Tag“, Zeiten trägt die Leitung ein | 19 | [team](team.md) |
| #002 | T-017 – Dienstplan: Tag als Popover direkt unter der Zelle | 33 | [team](team.md) |
| #003 | T-018 – „Neu beginnen“ im Kopf der Leiste „KI und Hilfe“ | 48 | [help-and-assistant](help-and-assistant.md) |
| #004 | T-019 – Neue Kundin: Telefon schon beim Verlassen des Feldes formatiert | 61 | [customers](customers.md) |
| #005 | T-020 – Kundenkarte: offene Gutscheine und letzte Käufe | 72 | [customers](customers.md) |
| #006 | T-021 – Lager: „Reicht für“ auch bei gewähltem Lagerort | 84 | [stock](stock.md) |
| #007 | T-022 – Assistent: „schick … den Bogen“ springt zur Anamnese | 96 | [help-and-assistant](help-and-assistant.md) |
| #008 | T-023 – Neue Kundin erkennt eine gleiche Mailadresse | 107 | [customers](customers.md) |
| #009 | T-024 – Kundenkarte bestätigt das Kopieren | 120 | [customers](customers.md) |
| #010 | T-025 – Rezeption sieht Betriebsinfo und Bedarfsprüfung | 131 | [reports](reports.md) |
| #011 | T-026 – Handbuchbilder neu erzeugt | 144 | [help-and-assistant](help-and-assistant.md) |
| #012 | T-027 – Kassa per Tastatur | 157 | [pos](pos.md) |
| #013 | T-028 – Hilfe: „Erste Schritte“ als erste Gruppe der Navigation | 168 | [help-and-assistant](help-and-assistant.md) |
| #014 | T-029 – „Zuletzt gefragt“ um Mitternacht auch bei offener Leiste leer | 181 | [help-and-assistant](help-and-assistant.md) |
| #015 | T-031 – Kundenübersicht bestätigt das Kopieren | 192 | [customers](customers.md) |
| #016 | T-032 – Kassieren von außen öffnet die Kassa auf „Kassieren“ | 205 | [pos](pos.md) |
| #017 | T-037 – Anfangsbestand der Kassa im Tagesstart kommt als Feld | 216 | [pos](pos.md) |
| #018 | T-039 – Dienstplan: Chips im dunklen Farbschema ruhiger | 232 | [team](team.md) |
| #019 | T-038 – Zahlen: Kopf bei schmalem Fenster | 246 | [reports](reports.md) |
| #020 | T-041 – Mehrinstanz: Rolle `Hosting:Role` für Api und Worker | 261 | [special-setups](special-setups.md) |
| #021 | T-042 – Mehrinstanz: Schlüsselring in der Datenbank (`DataProtection:Store`) | 280 | [special-setups](special-setups.md) |
| #022 | T-043 – Mehrinstanz: Migration als eigener Befehl (`migrate`) | 301 | [special-setups](special-setups.md) |
| #023 | T-044 – Mehrinstanz: Forwarded Headers (`Hosting:ForwardedHeaders`) | 320 | [special-setups](special-setups.md) |
| #024 | T-045 – Mehrinstanz: Health-Endpunkte im Betrieb (`Hosting:HealthEndpoints`) | 335 | [special-setups](special-setups.md) |
| #025 | T-046 – Mehrinstanz: SignalR-Backplane (`Live:Backplane`) | 352 | [special-setups](special-setups.md) |
| #026 | T-047 – Mehrinstanz: Compose-Profil mit zwei API-Instanzen, Worker und Redis (`compose.scale.yaml`) | 372 | [special-setups](special-setups.md) |
| #027 | T-048 – Mehrinstanz: Mail-Queue über PostgreSQL mit einem Verarbeiter im Worker | 395 | [special-setups](special-setups.md) |
| #028 | T-052 – Fehler im UI-Thread landen im Protokoll | 416 | [shell](shell.md) |
| #029 | T-053 – Beenden ohne Hänger | 425 | [shell](shell.md) |
| #030 | Rezeptions-Lücken A – Verschieben nicht in die Vergangenheit | 438 | [calendar](calendar.md) |
| #031 | Rezeptions-Lücken B – Einchecken nur am Tag des Termins, Rechnung nur eingecheckt oder erledigt | 451 | [calendar](calendar.md) |
| #032 | Rezeptions-Lücken C – Storno-Dialog mit Frist und Ausfallgebühr | 468 | [calendar](calendar.md) |
| #033 | Rezeptions-Lücken D – Rückfrage vor „krank melden“ | 481 | [calendar](calendar.md) |
| #034 | Rezeptions-Lücken E – Hinweis „Keine Kontaktmöglichkeit“ beim Buchen | 494 | [calendar](calendar.md) |
| #035 | Rezeptions-Lücken F – Toast beim Buchen, Taste V, Automation-Namen | 503 | [calendar](calendar.md) |
| #036 | Rezeptions-Lücken G – Tab „Entnahme“ nur mit Kassenaufsicht | 518 | [pos](pos.md) |
| #037 | Rezeptions-Lücken H – Handbuch an die App angleichen | 527 | [help-and-assistant](help-and-assistant.md) |
| #038 | Befunde Kassa A1 – Rückfrage vor dem Tagesabschluss | 540 | [pos](pos.md) |
| #039 | Befunde Kassa A8 – Kassa ohne Verbindung | 553 | [pos](pos.md) |
| #040 | Befunde Kassa A5 – Artikel in einer Spalte | 566 | [pos](pos.md) |
| #041 | Befunde Kassa B19 – Kassenlade ohne einzelnen Reiter | 577 | [pos](pos.md) |
| #042 | Kalender A2 – Toasts mit kurzem Zeitpunkt | 585 | [calendar](calendar.md) |
| #043 | Kalender A4 – „Neuer Termin“ mit festem Fuß | 596 | [calendar](calendar.md) |
| #044 | Kalender A6 – Texte der Rückfragen | 607 | [calendar](calendar.md) |
| #045 | Kalender – kleine Textbefunde B20, B23, B24 | 616 | [calendar](calendar.md) |
| #046 | Befunde Kunden A3 – E-Mail-Fehler am Feld, Liste ohne hängendes Komma | 626 | [customers](customers.md) |
| #047 | Einwirkzeit-Band im Kalender (flach) | 638 | [calendar](calendar.md) |
| #048 | B8 – Klicks gehen nicht mehr an der Hover-Karte verloren | 648 | [calendar](calendar.md) |
| #049 | Verlauf A – Endpunkt je Standort | 661 | [history-and-requests](history-and-requests.md) |
| #050 | Verlauf B – Seite „Verlauf“ | 678 | [history-and-requests](history-and-requests.md) |
| #051 | Verlauf C – Seitenpanel und Zähler „Storniert n“ | 697 | [history-and-requests](history-and-requests.md) |
| #052 | Verlauf E – Zurücknehmen aus dem Verlauf, auch zu neuer Zeit | 714 | [history-and-requests](history-and-requests.md) |
| #053 | Verlauf D – Hilfe zur Seite „Verlauf“ | 733 | [history-and-requests](history-and-requests.md) |
| #054 | Verlauf F – Verkäufe ohne Termin | 744 | [history-and-requests](history-and-requests.md) |
| #055 | Verlauf H – Anfragen im Verlauf | 755 | [history-and-requests](history-and-requests.md) |
| #056 | Export/Import B – Kunden exportieren und Werbe-Einwilligung am Gast | 764 | [export-and-pdf](export-and-pdf.md) |
| #057 | Export/Import C – Terminliste und Kalenderdateien | 785 | [export-and-pdf](export-and-pdf.md) |
| #058 | Export/Import D – Listen von Kassa, Lager, Personal und Berichten | 804 | [export-and-pdf](export-and-pdf.md) |
| #059 | Export/Import E – Kunden importieren | 825 | [export-and-pdf](export-and-pdf.md) |
| #060 | PDF-Ausgaben A – Grundlage: Personalakte über den Dokument-Dienst | 844 | [export-and-pdf](export-and-pdf.md) |
| #061 | PDF-Ausgaben B – Beleg und Rechnung als PDF, per Mail senden | 856 | [export-and-pdf](export-and-pdf.md) |
| #062 | PDF-Ausgaben C – Terminbestätigung und Datenschutz-Auskunft | 873 | [export-and-pdf](export-and-pdf.md) |
| #063 | PDF-Ausgaben D – Tagesabschluss als PDF | 890 | [export-and-pdf](export-and-pdf.md) |
| #064 | PDF-Ausgaben E – Tagesplan, Gutschein, Stammblatt und Warteliste als PDF | 903 | [export-and-pdf](export-and-pdf.md) |
| #065 | PDF-Ausgaben F – Dienstplan-Aushang, Stundenliste, Inventurliste, Bestellung und Ablaufliste als PDF | 924 | [export-and-pdf](export-and-pdf.md) |
| #066 | PDF-Ausgaben Zusatz – Gutscheinliste | 945 | [export-and-pdf](export-and-pdf.md) |
| #067 | PDF-Ausgaben G – Hilfe | 958 | [export-and-pdf](export-and-pdf.md) |
| #068 | Gutschein-Ablaufdatum je Land | 974 | [pos](pos.md) |
| #069 | Gast anonymisieren | 991 | [customers](customers.md) |
| #070 | Kundenkarte 3 : 2 mit Warnstreifen und Verlauf | 1004 | [customers](customers.md) |
| #071 | Trinkgeld, Schritt 1 – Konto in der Buchhaltung | 1019 | [pos](pos.md) |
| #072 | Trinkgeld, Schritt 2 – Trinkgeld an der Kassa eintragen | 1028 | [pos](pos.md) |
| #073 | Kassa ohne Verbindung – Ersatzbeleg und Nacherfassung | 1045 | [pos](pos.md) |
| #074 | Kassa ohne Verbindung – Hinweis nach 48 Stunden | 1062 | [pos](pos.md) |
| #075 | Kassa ohne Verbindung – Liste der offenen Ersatzbelege | 1071 | [pos](pos.md) |
| #076 | Kassa ohne Verbindung – Eintritt auf dem Ersatzbeleg | 1084 | [pos](pos.md) |
| #077 | Kundenmaske – „Schon vorhanden?“ mit Grund | 1097 | [customers](customers.md) |
| #078 | Datenschutz-Auskunft – Eintritte, Warteliste, Einwilligung und Nachrichten | 1106 | [customers](customers.md) |
| #079 | Trinkgeld, Schritt 3 – je Person im Tagesabschluss | 1115 | [pos](pos.md) |
| #080 | Team – Urlaubskonto auf der Karte der Person | 1126 | [team](team.md) |
| #081 | T-065 – Personenkarte: vier Bereiche, Übersicht und Verlauf als Seitenleiste | 1143 | [team](team.md) |
| #082 | T-061 – Lager: vier Reiter, Ansichten im Bestand und Einrichtung | 1168 | [stock](stock.md) |
| #083 | Verwaltung modernisieren – Behandlung mit vier Bereichen und Verlauf als Seitenleiste | 1189 | [admin](admin.md) |
| #084 | T-063 – Zahlen: Berichte als Abschnitte | 1214 | [reports](reports.md) |
| #085 | T-064 – Betrieb: Schließzeiten und Raumsperren in einer Liste, Formular als Seitenleiste | 1234 | [admin](admin.md) |
| #086 | T-064 – Firmendaten: Verlauf als Seitenleiste; Listen, Erinnerungen und Warnungen | 1257 | [admin](admin.md) |
| #087 | Online-Buchung – Einwilligung in die Erinnerung an die nächste Behandlung | 1276 | [web-apps](web-apps.md) |
| #088 | Kalender – Lücken schließen in der 7-Tage-Ansicht | 1291 | [calendar](calendar.md) |
| #089 | „Mein Tag“ – Einwirkzeit als freie Zeit | 1306 | [web-apps](web-apps.md) |
| #090 | Terminerinnerung – mehrere Termine eines Gastes am selben Tag | 1315 | [web-apps](web-apps.md) |
| #091 | Inventur am Handy – Funkloch beim Zählen | 1326 | [web-apps](web-apps.md) |
| #092 | Lager – Lieferung am Handy mit Lieferschein-Foto | 1339 | [web-apps](web-apps.md) |
| #093 | T-066 – Team: fünf Ansichten, Anträge als Seitenleiste im Wochenplan | 1354 | [team](team.md) |
| #094 | „Mein Tag“ – das eigene Urlaubskonto | 1377 | [web-apps](web-apps.md) |
| #095 | Kundenbereich – „Ich komme später“ durch den Gast | 1386 | [web-apps](web-apps.md) |
| #096 | Anfragen – einen späteren als den nächsten Termin absagen | 1399 | [history-and-requests](history-and-requests.md) |
| #097 | „Mein Tag“ – Hinweis „Anamnese prüfen“ | 1410 | [web-apps](web-apps.md) |
| #098 | Online-Buchung – Wunsch „Therapeutin“ oder „Therapeut“ | 1419 | [web-apps](web-apps.md) |
| #099 | Berichte – KI-Kommentar im Managementbericht | 1430 | [reports](reports.md) |
| #100 | Kunden – Vorschläge für Kennzeichen | 1441 | [customers](customers.md) |
| #101 | Kalender – Lücken schließen mit Kette | 1452 | [calendar](calendar.md) |
| #102 | Behandlungskarte – Gesundheitshinweise mit Protokoll | 1461 | [admin](admin.md) |
| #103 | Berichte – Wochen- und Monatsbericht per Mail | 1472 | [reports](reports.md) |
| #104 | Berichte – Wirkung von Aktionen | 1483 | [reports](reports.md) |
| #105 | Leiste „KI und Hilfe“ – neuen Gast beim Buchen anlegen | 1493 | [help-and-assistant](help-and-assistant.md) |
| #106 | Posteingang – Verschiebungswunsch übernehmen | 1502 | [history-and-requests](history-and-requests.md) |
| #107 | Wiederbuchungs-Hinweis – Abmelden mit einem Klick im Mailprogramm | 1511 | [web-apps](web-apps.md) |
| #108 | Termin-Panel – Karten- und Anzahlungslink per SMS | 1520 | [calendar](calendar.md) |
| #109 | Sauna und Ruheraum – Namen am Eintritt nachtragen | 1531 | [calendar](calendar.md) |
| #110 | Paar und Spa-Tag – Ausfallgebühr für einen Gast ohne Namen | 1540 | [calendar](calendar.md) |
| #111 | Kassa – Online-Zahlungen nachsehen | 1551 | [pos](pos.md) |
| #112 | Paar und Spa-Tag – Sauna für einen Gast ohne Namen | 1560 | [calendar](calendar.md) |
| #113 | Ausfall-Assistent – Ersatz an einem anderen Tag | 1571 | [calendar](calendar.md) |
| #114 | Termin-Panel – Anzahlung per Link anfordern | 1580 | [calendar](calendar.md) |
| #115 | Ausfall-Assistent – Gäste ohne Ersatz benachrichtigen | 1593 | [calendar](calendar.md) |
| #116 | Masken-Durchsicht – Mehr, Sauna-Zeilenmenü und Stand „Bezahlt“ | 1604 | [calendar](calendar.md) |
| #117 | Kunden – Anonymisierter Gast verschwindet aus dem Stand ohne Verbindung | 1615 | [customers](customers.md) |
| #118 | Verwaltung – „Gespeichert“ erscheint als Toast unten in der App | 1624 | [admin](admin.md) |
| #119 | Meldung unten – Toast sitzt über der unteren Leiste jeder Seite | 1639 | [admin](admin.md) |
| #120 | T-086 – „Speichern“ bleibt aktiv und prüft | 1650 | [admin](admin.md) |
| #121 | T-087 – Kalender: Knöpfe zu verdeckten Spalten stehen in der Kopfzeile | 1669 | [calendar](calendar.md) |
| #122 | T-088 – Begriffe: „Kassa“, „Haupt-PC“, „Server“ | 1685 | [shell](shell.md) |
| #123 | T-091 – Veraltete Beispieldaten beim Start neu einspielen | 1703 | [shell](shell.md) |
| #124 | T-099 – Drucken öffnet den Druckdialog von Windows | 1714 | [special-setups](special-setups.md) |
| #125 | T-103 – Dienstplan-Export mit Tagen links | 1731 | [team](team.md) |
| #126 | T-100 – Wochenplan lesbar | 1745 | [team](team.md) |
| #127 | T-092 – Management-Bericht: Zahlen richtigstellen | 1762 | [reports](reports.md) |
| #128 | T-093 – Management-Bericht: Zeitraum, Vergleich, Kacheln | 1780 | [reports](reports.md) |
| #129 | T-101 – Kopfzeile des Wochenplans mit Menü „Ausgabe“ | 1800 | [team](team.md) |
| #130 | T-102 – Besetzung über den Tag im Wochenplan | 1819 | [team](team.md) |
| #131 | T-094 – Management-Bericht: neue Kennzahlen und Verlauf | 1837 | [reports](reports.md) |
| #132 | T-095 – Management-Bericht als Dokument (Excel, PDF, Word) | 1861 | [reports](reports.md) |
| #133 | T-096 – Management-Bericht: KI-Auswertung per Knopf | 1888 | [reports](reports.md) |
| #134 | T-104 – Management-Bericht neu gestaltet | 1913 | [reports](reports.md) |
| #135 | T-097 – Berichte: Hilfe, Bilder, Entscheidungen | 1940 | [reports](reports.md) |
| #136 | T-106 – Netz über System | 1953 | [shell](shell.md) |
| #137 | T-107 – Paar-Block oben | 1967 | [calendar](calendar.md) |
| #138 | T-111 – Claude-Schlüssel in der App | 1976 | [help-and-assistant](help-and-assistant.md) |
| #139 | T-108 – Leere Pillen ausblenden | 1996 | [calendar](calendar.md) |
| #140 | T-112a – Verbrauch von Claude messen | 2008 | [help-and-assistant](help-and-assistant.md) |
| #141 | T-112b – Prompt-Caching, kurze Katalognummern, kleines Modell für das Auslesen | 2023 | [help-and-assistant](help-and-assistant.md) |
| #142 | T-114 – Hilfe: größere Schrift für Kategorien und Navigation | 2038 | [help-and-assistant](help-and-assistant.md) |
| #143 | T-109 – Übersicht immer sichtbar, Namen in Listen fett | 2051 | [customers](customers.md) |
| #144 | T-110 – Berichte zuerst, Server-Funktionen im Einzelplatz ausgeblendet | 2068 | [shell](shell.md) |
| #145 | T-119 – Stichprobe vor dem ersten Betrieb: kleines Modell gegen großes beim Auslesen | 2092 | [help-and-assistant](help-and-assistant.md) |
| #146 | T-132 – Startauswahl auf einem PC ohne Einrichtung | 2109 | [special-setups](special-setups.md) |
| #147 | T-131 – Setup und Updates | 2125 | [special-setups](special-setups.md) |
| #148 | T-133 – „Spa einrichten“ in drei Schritten | 2141 | [special-setups](special-setups.md) |
| #149 | T-135 – Assistent „Betrieb einrichten“ | 2159 | [special-setups](special-setups.md) |
| #150 | T-136 – Abschluss des Assistenten und Probetermin | 2181 | [special-setups](special-setups.md) |
| #151 | T-138 – Übungsbeleg und lange Kassa-ID | 2197 | [pos-setup](pos-setup.md) |
| #152 | T-141 – Kassenverwaltung und Offline-Stand | 2210 | [pos-setup](pos-setup.md) |
| #153 | T-139 – Anbieterzugang und Verbindungsprüfung | 2225 | [pos-setup](pos-setup.md) |
| #154 | T-142 – Kassa-Assistent und eigene Karte | 2236 | [pos-setup](pos-setup.md) |
| #155 | T-140 – Österreichischer Jahresbeleg und erneuter Dezemberabschluss | 2253 | [pos-setup](pos-setup.md) |
| #156 | T-143 – FinanzOnline-Daten, Offlinezustand und Bestätigungen | 2266 | [pos-setup](pos-setup.md) |
| #157 | T-144 – Hilfe aus den Masken und Übungsbeleg auf Papier | 2277 | [pos-setup](pos-setup.md) |
| #158 | T-153 – Rechnung mit Empfänger in der Seitenleiste und UID-Nachweis auf Papier | 2286 | [pos](pos.md) |
| #159 | T-152 – Berichte: Karten im Überblick, Gutscheine, Arbeitszeit und Verlauf | 2312 | [reports](reports.md) |
| #160 | T-154 – Verlauf: Leiste, Zeilen, Termin, Standort und Ausgabe | 2327 | [history-and-requests](history-and-requests.md) |
| #161 | T-155 – Schriftgröße: drei Stufen je Person | 2352 | [shell](shell.md) |
