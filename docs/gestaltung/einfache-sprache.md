# Einfache Sprache in der Hilfe

Gilt für alle Hilfethemen unter `web/src/help/content/`. Ergänzt [texte.md](texte.md); wo diese Seite strenger ist, gilt für Hilfetexte diese Seite. Stand: nach dem Probelauf mit vier Themen und fünf Reviewern (Aufgabe T-164).

Leser sind Erwachsene im Beruf: Rezeption, Therapeut:innen, Leitung, Inhaber. Manche lesen Deutsch als Zweitsprache. Der Text ist einfach, aber nicht kindlich und nicht abgehackt. Er verliert keine Tatsache und keinen Zusammenhang.

## 1. Regeln

**E1. Kurze Sätze.** Ziel: höchstens 12 Wörter. Harte Grenze: 15 Wörter. 13 bis 15 Wörter sind erlaubt, wenn der Satz genau eine Aussage hat oder Bedingung und Folge verbindet. Ein Satz endet bei Punkt, Fragezeichen oder Doppelpunkt. Jeder Satz in einem Listenpunkt zählt einzeln. Ein Listenpunkt ohne Satzzeichen zählt als ein Satz. Als ein Wort zählen: ein Zitat der App in „…“, eine fette Beschriftung, ein Verweis, ein Code-Stück, ein Menüpfad („Verwaltung › Kassa & Geld“), eine Tastenfolge („Alt + Pfeiltasten“). Eine Worterklärung in Klammern zählt nicht mit. Kein Strichpunkt.

**E2. Eine Aussage je Satz.** Kein „und“, das zwei verschiedene Tatsachen verbindet. In einem Satz dürfen stehen: Bedingung und Folge („Ist der Raum belegt, springt der Termin zurück.“), Ort und Inhalt („Der Eintritt steht dort mit Datum, Uhrzeit und Bereich.“), zwei Handgriffe eines Vorgangs („Die Leitung wählt ihren Namen und tippt ihre PIN ein.“). Kurze Sätze nicht weiter zerteilen: Drei Zweiwortsätze hintereinander sind ein Fehler.

**E3. Alltagswörter.** Das kürzere, bekannte Wort gewinnt: „zeigen“ statt „darstellen“, „oder“ statt „bzw.“, „zum Beispiel“ statt „z. B.“, „gültig“ statt „lesbar“ bei Beträgen, „Pixel“ statt „px“. Keine Umgangssprache („nimmt ihn mal“) und kein Amtsdeutsch („abrechenbar“, „hinterlegt“). Begriffe der App bleiben, wie die App sie schreibt (texte.md T6 und T12). Für dieselbe Sache immer dasselbe Wort, auch wenn der alte Text wechselt. Für Teile der Oberfläche gilt die Wortliste in Abschnitt 5.

**E4. Fachbegriffe erklären.** Erklärt wird, was Rezeption und Leitung eines Spas nicht aus dem Beruf kennen: Vorschriften, Technik, eigene Begriffe der App. Nicht erklärt werden Berufswörter wie Beleg, Rechnung, Storno, Warteliste, Einchecken, PDF, Excel, Rolle. Die Erklärung steht beim ersten Vorkommen im Thema und kommt aus dem Glossar unten:
- höchstens sechs Wörter: als Klammer direkt hinter dem Begriff,
- länger: als eigener Satz direkt danach („Das Datenerfassungsprotokoll ist …“),
- nie im ersten Absatz (Kurzantwort), dort folgt sie beim nächsten Vorkommen,
- nie in einem Zitat der App, dann als Satz danach,
- in einem Listenpunkt steht der Erklärsatz am Ende des Punktes,
- eine Erklärung benutzt nur Wörter, die schon erklärt sind (erst Signatur, dann Signatureinrichtung),
- höchstens eine Klammer-Erklärung je Satz.
Die Erklärung muss zur Stelle passen. Passt der Glossartext nicht (anderer Sinn, andere Wortform): nicht einsetzen, im Bericht melden. Fehlt ein Begriff im Glossar: nicht selbst erklären, melden.

**E5. Aktiv, aber ohne erfundenen Handelnden.** Wer handelt, steht vorn: „AISPA Studio merkt die Verschiebung vor.“ statt „Die Verschiebung wird vorgemerkt.“ Kein „lässt sich“, kein „man“. Den Handelnden nur nennen, wenn der alte Text ihn nennt oder er eindeutig ist:
- Was das System tut: „AISPA Studio“ (auch für Rechnen, Prüfen, Speichern, Steuern), „die Kassa“ oder „der Kalender“ nur für das, was die Seite zeigt.
- Was eine Person tut und der alte Text nennt keine Rolle: Infinitiv („Eintritte im Kalender unter „Sauna und Ruheraum“ eintragen.“) oder „Wer … darf, …“. Keine Rolle einsetzen, die der alte Text nicht nennt.
- Der Infinitiv ist besser als eine gekünstelte Umschreibung („Ein Termin kommt durch Ziehen an eine neue Stelle“).
- Die Handlung bleibt genannt: Steht im alten Text „ziehen“, „anklicken“ oder „tippen“, steht das Verb auch im neuen („Einzelne Termine einer gemeinsamen Buchung mit der Maus ziehen wie jeden Termin.“, nicht „… wechseln die Zeit“).
- Eine Klammer steht nur für eine Worterklärung nach E4 oder für die Beschriftung, die die App an einem beschriebenen Knopf zeigt („den Knopf mit der Belegung der Bereiche („Sauna und Ruheraum: Belegung und Eintritte“)“). Ein Nachsatz steht nicht in Klammern.

**E6. Kein Konjunktiv.** Nicht „könnte“, „würde“, „sollte“, „wäre“, „hätte“. Sagen, was ist und was zu tun ist.

**E7. Keine Ironie, keine Bilder.** Keine Metaphern, keine Redewendungen, keine rhetorischen Fragen. Statt „Doch nicht verschieben?“ eine Zeile „Abbrechen: …“. Statt „die Taste erinnert“: „die Taste zeigt einen Hinweis“. Auch nicht: „rollt für sich“, „zieht um“, „dreht mit um“, „der Klick nennt“, „ein Betrag zählt“ (im Sinn von „ist wichtig“). Erlaubt bleibt „zählt“ im Sinn von mitrechnen: „Beide Tage zählen mit.“, „Ein leeres Feld zählt als 0.“, „Offene Anträge zählen noch nicht.“ Ein Ersatz durch „gilt“ ändert dort die Bedeutung.

**E8. Gliedern.** Ab drei Bedingungen, Ausnahmen oder Werten eine Liste. Längere Abschnitte und Listen ab etwa acht Punkten bekommen Zwischenüberschriften (`###` mit neuem, eindeutigem `{#anker}`), in den festen Abschnitten der Themen mit `aufbau: schritte` stattdessen eine sinnvolle Reihenfolge. Ein Listenpunkt hat ein Thema und höchstens drei Sätze. Ein längerer Punkt wird in mehrere Punkte geteilt, jeder Punkt nennt seinen Fall selbst („Im Terminfenster …“). Tasten und ihre Wirkung stehen als Liste, eine Taste je Punkt. Innerhalb eines nummerierten Schritts steht in der Regel keine Liste. Ausnahme: Beschreibt ein Schritt mehr als drei Dinge, die die Seite zeigt, stehen sie als Unterpunkte des Schritts (eine Ebene, nie tiefer). Ein zweiter Weg steht als eigene Zeile „Anderer Weg: …“ im Schritt. Klammern nur für Worterklärungen nach E4, kurze Beispiele und die Beschriftung eines beschriebenen Knopfs (E5), nie für Regeln.

**E9. Nichts weglassen, nichts erfinden, nichts umbauen.** Jede Tatsache des alten Textes steht im neuen: jede Zahl, Frist, Taste, Meldung, Ausnahme, jedes Recht. Nur wörtlich doppelte Sätze entfallen einmal. Reihenfolge und Zuschnitt der Abschnitte bleiben. Einen Listenpunkt oder Absatz zu teilen ist kein Umbau. Widersprüche, Lücken, überflüssige Technik und unklare Stellen im alten Text werden nicht geraten und nicht behoben, sondern im Bericht unter „Inhalt“ gemeldet.

**E10. Erster Absatz.** Der erste Absatz nach dem Titel sagt in ein bis zwei Sätzen, worum es geht, als Aussage mit der Sache oder dem System als Subjekt. Geht das nicht ohne Erfinden, im Infinitiv. Er nennt nicht nur den Ort der Einstellung. Die App zeigt ihn als Kurzantwort.

**E11. Bezug sichern.** Ein Satz beginnt nur mit „Das“, „Dort“, „Dann“, „Sie“, „Er“ oder „Dazu“, wenn eindeutig ist, worauf es zeigt. Sonst das Hauptwort wiederholen („Die Leitung tippt ihre PIN ein.“). Ein Folgesatz bleibt bei seiner Bedingung: im selben Listenpunkt, nicht als eigener Punkt. Nennt der alte Text zwei Orte oder Fälle, nennt der neue beide („An beiden Stellen …“). Nach jeder Wortersetzung aus Abschnitt 5 die Pronomen im Umfeld prüfen („die Spalte … klappt sie zu“, nicht „es“).

## 2. Was unverändert bleibt

- Dateiname, Kopfangaben (alles zwischen `---`), Titel (`#`), `stichwoerter`.
- Jeder Anker `{#…}` und der Text jeder `##`-Überschrift der Themen mit `aufbau: schritte`.
- Jeder Verweis `hilfe:…` (Ziel bleibt, Linktext darf einfacher werden) und jeder Bildpfad.
- Fette Beschriftungen und Zitate in „…“: Wortlaut wie in der App.
- Bei `aufbau: schritte`: Zahl, Reihenfolge und Nummern der Schritte `### N. Titel`, ein Bild je Schritt.
- Regeln aus texte.md: unpersönlich (kein „Sie“, kein „du“), kein „bitte“, keine Richtungspaare („oben links“; ein einzelnes „oben“ oder „rechts“ ist erlaubt), kein Ausrufezeichen, „Kassa“, „Gast“, „Mitarbeitende“.
- Bildunterschriften (Alternativtext) werden nach E1 bis E7 geschrieben, mindestens 8 Zeichen. Sie sagen, was zu sehen ist.

## 3. Vorher und nachher

Vorher (36 Wörter in zwei Sätzen):

> Eintritte in Bereiche wie Sauna oder Ruheraum werden im Kalender unter „Sauna und Ruheraum“ eingetragen und an der Kassa abgerechnet. Den Preis bestimmt der Kassa-Artikel, der am Bereich hinterlegt ist, mal der Zahl der Personen.

Nachher:

> Eintritte gelten für Bereiche wie Sauna oder Ruheraum. Eintritte im Kalender unter „Sauna und Ruheraum“ eintragen und an der Kassa abrechnen. Der Preis ist der Preis des Kassa-Artikels am Bereich mal der Zahl der Personen.

Vorher (ein Schritt, zwei Wege, 33 Wörter):

> Im Kalender oben den Knopf mit der Belegung der Bereiche anklicken („Sauna und Ruheraum: Belegung und Eintritte“), oder im Pfeil-Menü neben dem Knopf für neue Termine **Sauna-Eintritt** wählen (Taste **S**).

Nachher:

> 1. Im Kalender oben den Knopf „Sauna und Ruheraum: Belegung und Eintritte“ anklicken.
>    Anderer Weg: Im Pfeil-Menü neben dem Knopf für neue Termine **Sauna-Eintritt** wählen oder die Taste **S** drücken.

Zerhackt (falsch) und verbunden (richtig):

> Falsch: Dort wählt die Leitung ihren Namen. Dann tippt sie ihre PIN ein. Niemand meldet sich dafür ab oder an.
>
> Richtig: Die Leitung wählt dort ihren Namen und tippt ihre PIN ein. Dafür meldet sich niemand ab oder an.

## 4. Glossar (feste Erklärungen)

| Begriff | Erklärung beim ersten Vorkommen | Form |
| --- | --- | --- |
| RKSV | Die RKSV ist die Vorschrift für Registrierkassen in Österreich. | Satz |
| TSE | Die TSE ist das Pflichtgerät für Kassen in Deutschland. | Satz |
| Signatur | (der vorgeschriebene Prüfcode auf jedem Beleg), als Satz: Die Signatur ist der vorgeschriebene Prüfcode auf jedem Beleg. | Klammer oder Satz |
| Signatureinrichtung | Die Signatureinrichtung erzeugt die Signatur für jeden Beleg. | Satz |
| DEP, Datenerfassungsprotokoll | Das Datenerfassungsprotokoll (DEP) ist die vorgeschriebene Liste aller Belege der Kassa. | Satz |
| Stornobeleg, Storno-Beleg | Ein Stornobeleg ist ein Gegenbeleg, der einen Beleg aufhebt. Die Schreibung folgt dem Thema und der App. | Satz |
| CSV | (Textdatei mit einer Tabelle) | Klammer |
| Stammdaten | (die festen Angaben des Betriebs), nach einem Zitat: „Stammdaten“ sind die festen Angaben des Betriebs. | Klammer oder Satz |
| Haupt-PC | (der PC im Spa mit den Daten) | Klammer |
| Vorbereitung, Nachbereitung | Vorbereitung und Nachbereitung sind die Zeit vor und nach der Behandlung. In dieser Zeit sind Person und Raum gebunden. | Satz |
| Puffer | (zusätzliche Zeit nach der Nachbereitung), ist die Nachbereitung im Thema noch nicht erklärt: (zusätzliche Zeit nach dem Termin) | Klammer |
| Position | (eine Zeile der Rechnung) | Klammer |
| Belegtag | Der Belegtag ist der Tag, den der Reiter **Belege** zeigt. | Satz |
| Anamnese | Die Anamnese ist der Gesundheitsfragebogen des Gastes. | Satz |
| Vollmacht | Eine Vollmacht erlaubt einer Person eine bestimmte Aufgabe für eine bestimmte Zeit. | Satz |
| Passkey | (Anmeldung mit Fingerabdruck, Gesicht oder Geräte-PIN statt Passwort) | Klammer |
| Einzelplatz | (AISPA Studio läuft nur auf einem PC, ohne Server) | Klammer |
| Kassenaufsicht | „Kassenaufsicht“ heißt: jeden Beleg stornieren und Bargeld aus der Lade entnehmen. | Satz |
| Startbeleg, Jahresbeleg | Der Startbeleg ist der erste Beleg einer neuen Kassa. Der Jahresbeleg ist der letzte Beleg eines Jahres zur Prüfung. | Satz |
| USt | (Umsatzsteuer) | Klammer |
| BU-Schlüssel | (Buchungsschlüssel für die Steuer im Programm der Steuerberatung) | Klammer |
| BMF | (Bundesministerium für Finanzen) | Klammer |
| BAO | (Bundesabgabenordnung, das Steuergesetz in Österreich) | Klammer |
| TLS | (Verschlüsselung der Verbindung) | Klammer |
| EPC | (die Überweisungsdaten als Text) | Klammer |
| Netzordner | (ein Ordner auf einem anderen Gerät im Netz) | Klammer |
| EAN | (europäische Artikelnummer) | Klammer |
| Prüfziffer | (eine Ziffer zur Kontrolle der Zahl) | Klammer |
| Rückruf | (der Hersteller holt Ware zurück) | Klammer |
| Gleitender Durchschnitt | Der gleitende Durchschnitt mittelt den alten und den neuen Preis nach Menge. | Satz |
| Charge | (Lieferpartie mit eigener Nummer) | Klammer |
| Automatikkonto | Ein Automatikkonto rechnet die Steuer selbst. | Satz |
| Schwund | (Ware, die ohne Buchung fehlt) | Klammer |
| Vollkosten | (alle Kosten einer Behandlung); als Satz: Die Vollkosten sind alle Kosten einer Behandlung. | Klammer oder Satz |
| Gemeinkosten | (Kosten des ganzen Betriebs); als Satz: Gemeinkosten sind Kosten des ganzen Betriebs, zum Beispiel Energie und Versicherung. | Klammer oder Satz |
| Deckungsbeitrag | Der Deckungsbeitrag ist, was nach den Vollkosten vom Nettopreis übrig bleibt. | Satz |
| IP-Adresse | (die Adresse eines Geräts im Netz) | Klammer |
| ZVT, OPI | ZVT und OPI sind Sprachen, in denen die Kassa mit dem Terminal spricht. | Satz |
| UID, UID-Nummer | (Umsatzsteuer-Identifikationsnummer); nach einem Zitat oder einer Beschriftung: Die UID-Nummer ist die Umsatzsteuer-Identifikationsnummer. | Klammer oder Satz |
| DSFinV-K | Die DSFinV-K ist das Dateiformat für eine Kassenprüfung in Deutschland. | Satz |
| Leerlaufzeit | (Zeit ohne Eingabe bis zum Abmelden) | Klammer |
| Treatwell | (Buchungsportal im Internet) | Klammer |
| Belegkette | (die Reihe aller Belege der Kassa) | Klammer |
| Sachverhalt | (was genau passiert ist) | Klammer |
| Sonderregelung | Eine Sonderregelung ist eine Regel zur Arbeitszeit einer Person, zum Beispiel feste freie Wochentage. | Satz |
| Fokus | Der Fokus ist die Stelle, auf der die Tastatur gerade wirkt. | Satz |
| Tooltip | (Hinweis, wenn die Maus darauf steht) | Klammer |
| DSGVO | (Datenschutz-Grundverordnung der EU) | Klammer |
| API-Schlüssel | (der Zugangscode für Claude) | Klammer |
| Ansprüche (3 Jahre) | Nach 3 Jahren verjähren Forderungen. | Satz |

Das Glossar wächst mit den Paketen. Neue Einträge legt nur die leitende Sitzung an.

## 5. Wortliste für die Oberfläche

| Statt | Schreiben |
| --- | --- |
| Schaltfläche, Button | Knopf |
| Maske | Seite (ganze Ansicht), Fenster oder Seitenfenster (eigenes Fenster), Eingabefelder (nur ein Teil einer Seite) |
| Panel | der Name, den die App zeigt; sonst „Seitenfenster“ |
| Hover-Karte | Infokarte; beim ersten Vorkommen: „Die Infokarte erscheint, wenn die Maus auf … steht.“ |
| rollt, scrollt für sich | hat eine eigene Bildlaufleiste |
| scrollen, scrollt (die Ansicht bewegen) | bleibt: „scrollt waagrecht“, „ohne Scrollen“. Nicht durch „Bildlaufleiste“ ersetzen, wenn der alte Text keine Leiste nennt. |
| px | Pixel |
| hinterlegt | gewählt, eingetragen. Begriffe der App bleiben: „Karte hinterlegen“, „hinterlegte Karten“ |
| optional | „Nach Wunsch“ oder „kein Pflichtfeld“ |
| bzw. | oder |
| Nachlass | Rabatt |
| No-Show (im Fließtext) | „nicht erschienen“; Beschriftungen der App wie **No-Show-Quote** bleiben |
| Management (als Rolle) | Manager; der Abschnitt **Management** der Berichte bleibt |
| Inhaberin und Geschäftsführung (als Rollenangabe) | Inhaber und Manager |
| Tab (Taste), Cursor, Reiter, Spalte, Leiste, Kasten | bleiben |

Rollen heißen wie in der Rollenauswahl der App: Inhaber, Manager, Standortleitung, Rezeption, Therapeut:in, Backoffice. Der Manager hat alle Rechte des Inhabers; eine Aufzählung berechtigter Rollen nennt ihn. Ausnahmen prüft der Code über die Rolle, nicht über ein Recht: Inhaber- und Manager-Zugänge verwaltet nur der Inhaber, die Gesundheitshinweise in „Mein Tag“ sehen Inhaber und Manager nicht. Themen für die Person, die Server oder Netz betreibt (`server`, `abgleich`, `sicherung`, Einrichten in `ki`), dürfen IT-Wörter ohne Erklärung nennen. Sie sagen am Anfang, dass die Aufgabe zur IT-Betreuung gehört. „AISPA Studio“, „die Windows-App“ und „die App“ bleiben, wo der alte Text sie nennt.
