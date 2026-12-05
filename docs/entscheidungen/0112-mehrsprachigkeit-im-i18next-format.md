# 0112. Mehrsprachigkeit im i18next-Format: eine Struktur für Web und Windows-App

- **Status:** angenommen
- **Datum:** 02.12.2026
- **Entschieden von:** Auftraggeber („Die Webseite bekommt dann die gleiche Struktur“, 02.12.2026), Einzelheiten Claude, autonom nach [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md)

## Kontext

Die Entscheidungsvorlage [Mehrsprachigkeit](../konzepte/mehrsprachigkeit.md) hält seit dem 27.10.2026 den Bestand, drei Wege und eine Schätzung fest. Am 31.10.2026 hat der Auftraggeber den Weg festgelegt: Die Wörterbücher kommen über die API, Deutsch ist in der App eingebaut und bleibt Standard und Rückfall, die Dateien entstehen im Build und werden vor der Auslieferung geprüft (Weg B). Offen blieb, in welcher Schreibweise die Texte stehen und womit die Oberflächen sie lesen. Der bisherige Entwurf in Abschnitt 4.1 der Vorlage sah dafür Platzhalter `{name}`, zwei Mehrzahlformen und je einen kleinen eigenen Formatierer in TypeScript und C# vor, ausdrücklich ohne neues Paket.

Am 02.12.2026 hat der Auftraggeber [I18Next.Net](https://github.com/DarkLiKally/I18Next.Net) zur Prüfung für die Windows-App gegeben. Die Prüfung ergab: Die Bibliothek passt zur Festlegung vom 31.10.2026 (Wörterbücher über HTTP, eingebautes Deutsch als verkettetes Rückfall-Backend, Rückfall je Schlüssel), bringt die CLDR-Mehrzahlregeln, die Zahl-, Datums- und Listenformate des Browsers, eine Pseudosprache für die Bildtests und Prüfungen zur Bauzeit mit. Sie deckt aber nur die C#-Hälfte ab. Darauf hat der Auftraggeber entschieden, dass das Web dieselbe Struktur bekommt.

Heute hat nur der Kundenbereich (`web/src/booking`) eigene Wörterbücher mit 264 Schlüsseln in vier Sprachen. Die Team-Oberfläche im Web, die Windows-App und die Hilfe sind einsprachig Deutsch, fest in TSX, AXAML und C#. Gebaut ist von der Mehrsprachigkeit nichts.

## Optionen

| Option | Bewertung |
| --- | --- |
| Eigenes Format `{name}` mit je einem kleinen Formatierer in TypeScript und C# (Entwurf 4.1 der Vorlage) | Verworfen. Kein neues Paket, aber zwei Umsetzungen desselben Verhaltens, eigene Mehrzahlregeln je Sprache und gemeinsame Testvektoren, damit beide gleich rechnen. Der Aufwand fällt dauerhaft an, nicht einmalig. |
| `.resx` mit `ResourceManager` für die App, eigenes Format fürs Web | Verworfen. Zwei Formate statt einem, Satellitenassemblys, Sprache an der Kultur des Prozesses, Wechsel zur Laufzeit umständlich. Die Wörterbücher ließen sich schlecht über die API nachladen. |
| ICU MessageFormat (`I18Next.Net.ICU`, im Web `intl-messageformat`) | Zurückgestellt. Mächtiger bei verschachtelten Fällen, aber eine fremdere Schreibweise für die Übersetzung und zwei weitere Pakete. Die Interpolatoren sind austauschbar; ein Wechsel bleibt später möglich, ohne die Schlüssel zu ändern. |
| i18next-Format, im Web `i18next`, in der Windows-App `I18Next.Net` | Gewählt. |

## Entscheidung

1. **Ein Format für alles: i18next-JSON.** Platzhalter `{{name}}`, Verschachtelung `$t(schlüssel)`, Mehrzahl im JSON-Format v4 (`_one`, `_other`, dazu `_zero`, `_two`, `_few`, `_many`, wo die Sprache sie kennt), Kontext mit `_` (`friend_male`). Schlüssel sind englisch und klein, nach Bereich gegliedert (`calendar.`, `pos.`, `admin.staff.`), Namensräume trennen die Bereiche (`calendar:keyboard.undo`).
2. **Eine Quelle.** Der Katalog `i18n/de.json` bleibt die einzige Quelle mit Text, Hinweis, Bereich und dem Kennzeichen `mandatory` je Schlüssel. Ein Werkzeug im Build erzeugt daraus je Sprache reine i18next-Dateien `{sprache}/{namensraum}.json`. Beide Oberflächen lesen dieselben erzeugten Dateien; es gibt keine zweite Schreibweise und keinen zweiten Formatierer mehr.
3. **Web: `i18next` mit `react-i18next`.** Die Team-Oberfläche, die Verwaltung und die Hilfe-Oberfläche lesen ihr Wörterbuch über `i18next`; geladen wird nur die gewählte Sprache, damit das Bundle-Budget bleibt. Der Kundenbereich zieht erst nach, wenn sich der Katalog bewährt hat; sein Budget von 100 kB gzip gilt unverändert ([ADR 0041](0041-einzelplatz-standalone-und-zuschaltbare-webmodule.md) bleibt unberührt).
4. **Windows-App: `I18Next.Net`.** Gelesen wird über einen `ChainedBackend`: zuerst die eingebettete deutsche Datei (`FuncBackend.FromStream`), dann die API über `HttpBackend`. Damit startet die App ohne Verbindung auf Deutsch und holt die übrigen Sprachen, sobald die API erreichbar ist.
5. **Die API liefert die Wörterbücher** unter `/api/v1/i18n/{sprache}/{namensraum}.json`, wie am 31.10.2026 festgelegt, auch im Einzelplatz. Das eingebettete Web bekommt die Sprache wie `oberflaeche` und `rolle` als Parameter in der Adresse.
6. **Deutsch bleibt Standard und Rückfall je Schlüssel.** Nie ein leerer Text, nie der Schlüssel selbst. Texte vor der Verbindung (Startbildschirm, Verbindungsfehler) bleiben eingebaut.
7. **Die AXAML-Brücke ist Eigenbau.** `I18Next.Net` kennt kein XAML. Eine Markup-Erweiterung `{loc:T calendar.keyboard.undo}` liefert ein Binding, das auf den Sprachwechsel reagiert, damit die Sprache ohne Neustart wechselt. Sie gehört in die erste Umsetzungs-Slice, zusammen mit der Brücke für die ViewModels.
8. **Prüfungen laufen im Build, nicht erst im Test.** In der Windows-App erzeugt `I18Next.Net.Generators` typisierte Schlüssel; die Regeln I18N001 bis I18N010 (ungültiges JSON, fehlender Schlüssel, abweichende Platzhalter, unbekannter Schlüssel in `T(...)`) sind Warnungen und damit über `TreatWarningsAsErrors` Fehler. Im Web prüft ein Test dieselben Punkte gegen den Katalog. Die Pseudosprache (`PseudoLocalizationPostProcessor`) und `cimode` gehören in die Bildtests von Kalender, Kassa und Tastenleiste.
9. **Pflichttexte bleiben gesperrt.** Kassa, Belege, Steuer, Impressum, Datenschutz, Einwilligungen, Anamnese und die KI-Kennzeichnung tragen `mandatory`; das Werkzeug übersetzt sie nicht, ohne namentliche Freigabe bleiben sie Deutsch. Pflichtzahlen und Belege folgen weiter dem Land des Standorts, nicht der Sprache der Benutzerin; die Formate der Oberfläche (`number`, `currency`, `datetime`, `relativetime`, `list`) folgen der Sprache.
10. **Drei neue Pakete, Versionen nur in `Directory.Packages.props`:** `I18Next.Net` und `I18Next.Net.Generators` (Apache-2.0) für die App, `i18next` mit `react-i18next` (MIT) fürs Web. Bevor die erste Umsetzungs-Slice beginnt, wird entschieden, ob `I18Next.Net` als Fork unter `vompa` gespiegelt wird; der Grund steht unter „Folgen“.
11. **Diese Entscheidung gilt für jede weitere Änderung an Texten.** Neue oder geänderte Oberflächentexte in Web und Windows-App entstehen ab der ersten Umsetzungs-Slice als Katalogschlüssel, nicht als Literal. Bis dahin ändert sich nichts; deutsche Literale bleiben erlaubt, damit laufende Arbeit nicht blockiert.

## Begründung

Die Mischung aus Windows-App und Web war von Anfang an der teure Teil der Mehrsprachigkeit. Zwei Oberflächentechniken mit einem gemeinsamen Format zu bedienen, verlangte bisher zwei selbst gebaute Formatierer, die auf Dauer gleich bleiben müssen. `i18next` ist im Web der verbreitete Weg, und `I18Next.Net` liest dieselben Dateien mit denselben Regeln. Damit löst ein Format das Problem, nicht ein Vertrag zwischen zwei Eigenbauten.

Dazu kommt, was ein Eigenbau sonst noch nachziehen müsste: die Mehrzahlregeln aller Sprachen (CLDR), Zahl-, Datums-, Relativzeit- und Listenformate passend zur Sprache, Rückfallketten je Sprache und Namensraum, eine Pseudosprache für den Test auf abgeschnittenen Text. Das ist in beiden Bibliotheken vorhanden und geprüft.

Gegen ICU spricht nur die Schreibweise: Wer die Texte pflegt oder prüft, liest `{{name}}` leichter als `{count, plural, one {# Termin} other {# Termine}}`. Weil der Interpolator austauschbar ist, kostet ein späterer Wechsel die Texte, nicht die Schlüssel.

## Folgen und Stand

- **Gebaut ist nichts.** Diese Entscheidung legt die Struktur fest, damit die Umsetzungs-Slices der Vorlage darauf aufsetzen. Die fünf offenen Entscheidungen aus Abschnitt 8 der Vorlage (Sprachen, Hilfe und Bilder, Freigabe der Pflichttexte, Sprache je Benutzerin) bleiben offen.
- **Abschnitt 4.1 und 4.2 der Vorlage sind überholt**, soweit sie `{name}`, eigene Formatierer und `.resx` nennen. Die Zahlen und die Slice-Schätzung sind nicht neu gerechnet.
- **Der Aufwand verschiebt sich.** Die Slice für ein eigenes Prüfwerkzeug schrumpft (die Analyzer prüfen Vollständigkeit und Platzhalter zur Bauzeit), dafür kommt die Markup-Erweiterung für die rund 916 Textattribute in 26 AXAML-Dateien dazu. Die 1.365 Literale in C# und die rund 1.572 Textstellen im Web bleiben der große Posten.
- **Risiko bei `I18Next.Net`:** ein Maintainer, 58 Sterne, von 2020 bis 2026 keine Veröffentlichung, Fassung 2.0.0 vom 04.10.2026 mit eigenem `net10.0`-Ziel und ohne Fremdabhängigkeit außer den eigenen Abstraktionen. Entschärft durch Apache-2.0 (Fork erlaubt), austauschbare Schnittstellen (`ITranslationBackend`, `IInterpolator`, `IFormatter`) und dadurch, dass die Texte gewöhnliches JSON im Repository bleiben. Fällt die Pflege aus, kostet ein Wechsel den Übersetzer, nicht die Texte.
- **Nicht Teil:** die Hilfe selbst (189 Themen, rund 99.000 Wörter) und die Handbuchbilder; die Nachrichten an Gäste in der API, die weiter `Customer.Language` folgen; der Kundenbereich, der sein geprüftes Verfahren behält, bis der Katalog steht.

## Nachtrag 02.12.2026: kein Spiegel, erste Umsetzungs-Slice (T-198)

- **Kein Spiegel.** `I18Next.Net` wird nicht als Fork unter `vompa` gespiegelt; die Bibliothek ist nach dem Vergleich bestätigt (der Auftraggeber, 02.12.2026). Damit ist Punkt 10 entschieden. Das Risiko unter „Folgen“ bleibt: Fällt die Pflege aus, ist ein Fork nach Apache-2.0 weiter möglich.
- **Gebaut ist der Kern der Windows-App.** Katalog `i18n/de.json`, erzeugte Datei `i18n/de/login.json` (committet, eingebettet, Eingabe der Analyzer), Erzeugung mit `scripts/i18n-generate.py` (kein Schritt im Build), `ITranslator` mit `I18NextTranslator` (verkettetes Backend, heute nur das eingebettete Deutsch), Markup-Erweiterung `{loc:T …}` mit Sprachwechsel zur Laufzeit und Schlüsselkonstanten aus `I18Next.Net.Generators` (`TextKeys.Keys`). Umgestellt sind `LoginView` und `LoginViewModel`; die deutschen Texte sind zeichengleich. Anleitung: [i18n/README.md](../../i18n/README.md).
- **Nicht gebaut:** HTTP-Backend, Route `/api/v1/i18n/…`, Web, weitere Masken, Sprachauswahl in der Oberfläche.
- **Abweichung von Punkt 8:** I18N010 (unbekannter Schlüssel) greift nur bei direkten Aufrufen von `II18Next.T` mit einem Schlüssel ohne Namensraum. Die App ruft über `ITranslator`; dort sichern die Konstanten aus `TextKeys.Keys` den Schlüssel beim Bauen, Schlüssel in AXAML prüft ein Test. I18N001 (ungültiges JSON) bricht den Bau ab.
- **Ausnahme von „kein statischer Zustand“:** `Translations.Current` hält den Übersetzer der laufenden App, weil Markup-Erweiterungen nichts über den Konstruktor bekommen. ViewModels bekommen den Übersetzer über den Konstruktor.

## Nachtrag 03.12.2026: Sperre gegen neue feste Texte (T-199)

- **Neue Oberflächentexte der Windows-App nur als Katalogschlüssel.** `FixedUiTextTests` vergleicht die festen Texte je Datei mit der committeten Ausgangsliste `tests/AispaStudio.Desktop.Tests/fixed-ui-texts.json`. Stand: 2946 Treffer in 100 AXAML-Dateien, 3308 Treffer in 246 C#-Dateien unter `ViewModels` und `Views`. Die Zahlen darf nur senken, wer Texte umstellt oder entfernt.
- **Grenzen der Erkennung** stehen in [i18n/README.md](../../i18n/README.md). Der Scan liest Text, nicht den Syntaxbaum: Die Zahlen sind ein Maß für den Riegel, keine exakte Zählung der zu übersetzenden Texte.
- **Tooltips aus dem Katalog** prüft `TermsAndTooltipTests` wieder nach T22, soweit AXAML sie mit `{loc:T …}` setzt.

## Nachtrag 03.12.2026: Start und Einrichtung umgestellt (T-203)

- **Umgestellt** sind in der Windows-App zusätzlich die Texte der Ansichten Startbildschirm, Assistent „Betrieb einrichten“, Sicherung und Netz samt ihren ViewModels (Namensräume `startup`, `setup`, `backup`, `network`). ViewModels mit berechneten Texten erben von `LocalizedViewModel`. Mit T-204 sind auch die Meldungen aus `MainViewModel`, die Karten zum Wiederherstellen und Verbinden und die Wochentage umgestellt (Namensräume `startup` und `common`). Mit T-205 ist die Programmhülle umgestellt (Namensräume `shell` und `help`): Die Navigation trennt eine feste Kennung der Seite vom übersetzten Titel. Texte unter `Services` folgen noch.
- **Regeln für Schlüssel und Sätze** nach den [i18next Best Practices](https://www.i18next.com/principles/best-practices) stehen in [i18n/README.md](../../i18n/README.md).
- **Offen zu Punkt 9:** Datum und Uhrzeit dieser Masken formatiert weiter der Code; sie folgen noch nicht der Sprache.

## Nachtrag 03.12.2026: Masken per Skript, Probebereich Lager (T-206)

- **Werkzeug:** `scripts/i18n-migrate-axaml.py` stellt die Texte in AXAML auf Position auf Katalogschlüssel um ([i18n/README.md](../../i18n/README.md)). Die Lagermasken sind damit umgestellt (222 Texte; Stand der Sperre danach: 2581 Treffer in 76 AXAML-Dateien, 3150 in 226 C#-Dateien); ihre Ansichtsbilder sind vor und nach dem Lauf bis auf eine Schwankung des Renderns pixelgleich, die Handbuchbilder deshalb nicht neu erzeugt. Die Texte der Lager-ViewModels folgen noch, ebenso Attribute, die die Sperre nicht kennt (`ActionText`, `Help` und weitere).
- **Tests:** Texte kommen in Tests über den Schlüssel, Quelltextprüfungen lesen AXAML mit eingesetztem deutschem Text (`UiText`).
- **Nicht bindbare Ziele:** Eine `string`-Eigenschaft ohne AvaloniaProperty bricht mit `{loc:T …}` den Bau; eine `object`-Eigenschaft baut durch und zeigt zur Laufzeit den Typnamen der Bindung. Die eigenen Steuerelemente haben heute kein solches Ziel unter den sichtbaren Attributen.

## Nachtrag 03.12.2026: alle Masken umgestellt (T-207)

- **Stand:** Alle AXAML-Masken der Windows-App tragen ihre Texte als Katalogschlüssel (2740 Texte in 82 Dateien, Katalog 3416 Schlüssel in 71 Namensräumen). Die Sperre kennt jetzt auch `ActionText`, `Help`, `DisabledHint.Text`, `DeactivateText`, `DeleteText`, `CloseTip`, `AddText` und `OverflowStrip.Header`; Ausgangsliste danach: 1 Treffer in AXAML (ein Satz mit den Platzhaltern `{{1}}` bis `{{5}}` der Nachrichtenvorlage), 3150 in C#.
- **Offen:** Die festen Texte in C# (ViewModels, Code-behind, eigene Steuerelemente) und `Services`; 36 Masken folgen dem Sprachwechsel deshalb erst zum Teil (Liste `MasksWithTextsInCode` in `LocalizationTests`). Pflichttexte (`mandatory`) nach grober Dateiliste; Lockern später.
- **Tests:** Jede Maske mit Katalogtexten wird geladen und in Deutsch und Pseudosprache auf „⚠“ und auf Bindungen in nicht bindbaren Eigenschaften geprüft.
- **Teilstand Block 1 der C#-Umstellung (T-208):** Lösch-Dialog, Rückfrage bei ungespeicherten Änderungen, Kopier-Bestätigung und neun kleinere ViewModels tragen ihre Texte aus dem Katalog (Katalog 3505 Schlüssel, Ausgangsliste C# von 3150 auf 3066). Der Übersetzer ist überall ein optionaler letzter Konstruktorparameter; Erzeuger ohne Übersetzer zeigen bis zu ihrem Block Deutsch. 254 Fundstellen aus Block 1 sind offen (siehe PR-Protokoll).
- **Werkzeug für C# (T-209):** `tools/I18nMigrateCs` ersetzt die einfachen C#-Texte auf Position (Roslyn, nicht ausgeliefert). Trockenlauf über alle C#-Dateien: 3017 Fundstellen, davon 1 sofort und 843 nach Wechsel der Basisklasse auf `LocalizedViewModel` ersetzbar, 2173 nicht (Gründe im PR-Protokoll). Probelauf Lager: 101 Stellen ersetzt, Katalog 3606 Schlüssel, Ausgangsliste C# 2965.

## Nachtrag 05.12.2026: Regel für Pflichttexte und feste Texte (T-208)

Der Auftraggeber hat am 05.12.2026 entschieden:

- **Regel für `mandatory`** (zu Punkt 9). Ein Text ist Pflichttext, wenn mindestens eines zutrifft:
  - Er steht auf einem Dokument, das das Haus verlässt oder aufbewahrt wird (Beleg, Bon, PDF, Export, Mail).
  - Er hält eine Erklärung fest oder fragt sie ab (Einwilligung, Anamnese, Bestätigung vor Storno oder Abschluss).
  - Er behauptet eine Rechtslage oder sichert sie zu (zum Beispiel „braucht keine Einwilligung“ oder „AISPA hält nie Geld“).
- **Grenzfälle.** `payments.view.textBlock3.text` ist Pflichttext. `customers.view.textBlock30.text` und `rooms.section.textBlock4.toolTip` sind es nicht.
- **Umsortieren später.** Die vorhandenen Pflichtschlüssel werden erst vor der ersten zweiten Sprache nach der Regel umsortiert.
- **Gespeicherte und gesendete Texte bleiben deutsch:** Stornogründe, „Folgetermin“, der Buchungsgrund im Lager und die Ergebnistexte von `Opi` und `Zvt`. Der Umbau auf Kennungen ist eine spätere Aufgabe. Nur die Frage an den Assistenten zu einer Meldung („Was tun bei: …“) geht in der Oberflächensprache. Die Beispielfragen des Assistenten folgen wie „Was tun bei“ der Oberflächensprache (Entscheidung des Auftraggebers, 05.12.2026).
- **Beleg.** „ÜBUNGSKASSA – kein gültiger Beleg“ und die Zeile mit der UID kommen als Pflichttexte aus dem Katalog und bleiben deutsch. „Deutsch“ beschreibt hier und unten bei Beleg und Belegansicht den heutigen Wert; es gilt die Regel „Sprache nach Standort“ aus dem Nachtrag zu den zwei Klassen.
- **„Online“** kommt aus dem Katalog und ist kein Pflichttext (Auftraggeber, 05.12.2026).
- **„(Excel)“ und „(CSV)“** stehen mit dem ganzen Satz im Katalog (Auftraggeber, 05.12.2026).
- **Fest bleiben** der Ersatzname `Export{ext}` und das Kennzeichen „DE“ im Posteingang.
- **Kurze Kennzeichen am Termin** behalten ihr Layout. Die Höchstlänge steht in `note`.

Umsetzung und offen (Stand der Sitzung, [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md)):

- Bis zum Umsortieren gilt die Regel für neue und angefasste Schlüssel.
- Immer deutsch sind die Überschrift in der Belegansicht und auf dem breiten Ersatzbeleg und die UID-Zeile des Unternehmens in der Belegansicht.
- Offen: Der schmale Bon des Ersatzbelegs und weitere Texte der Belegansicht folgen noch der Oberflächensprache.
- „STOP“ und „FEST“ haben in jeder Sprache höchstens 4 Zeichen, „L“ genau 1; ein Test prüft das.

## Nachtrag 05.12.2026: zwei Klassen von Pflichttexten (T-208)

Der Auftraggeber hat am 05.12.2026 entschieden, die Regel für Pflichttexte zu schärfen. Vorausgegangen sind zwei Durchsichten mit vier Prüfrollen (Recht, Übersetzung, Rezeption, Gegenposition). Das war keine Rechtsberatung.

- **Klasse 1, wird nicht mit der Oberflächensprache übersetzt:** Belegtexte, ob am Bondrucker, am PC (Ersatzbeleg, Belegansicht), als PDF oder per Mail, und gesetzlich vorgegebener Wortlaut. Die Sprache richtet sich nach dem Standort, nicht nach der Sprache der Benutzerin.
- **Klasse 2, Pflichtübersetzung mit namentlicher Freigabe:** Einwilligungen, Erklärungen, Rechtsaussagen, die KI-Kennzeichnung und die Warnliste. Eine Sprache erscheint erst, wenn alle Texte der Klasse 2 freigegeben sind.
- **Warnliste, eng und geschlossen:** Warnungen zu Gesundheit, Geld, endgültigem Löschen und zum Wiederherstellungsschlüssel. Sie sind Pflichttexte; andere Warnungen nicht.
- **Storno von Termin und Eintritt:** Pflichttext nur, wenn das Storno Geld oder Belege betrifft. Dann gilt das für den ganzen Dialog samt Titel und Knopf. Für diese Dialoge ersetzt das „Bestätigung vor Storno oder Abschluss“ aus der Regel oben.
- **Anzeige von Dokumenten:** Zeigt die App ein Dokument des Servers nur an, zählt das nicht zu Klasse 1.
- **Eingesetzte Texte:** Ein Text, der in einen Pflichttext eingesetzt wird, hat in dieser Verwendung dessen Klasse. Dafür entsteht jetzt kein Werkzeug.
- **Zweisprachig** wird nicht zur Regel.

Nicht einstimmig waren zwei Punkte (drei zu eins): Die Gegenposition wollte nur den Hinweis an Gäste als KI-Kennzeichnung in Klasse 2 und beim Storno nur den Satz zur Folge statt des ganzen Dialogs.

Der Auftraggeber hat am 05.12.2026 außerdem der Empfehlung der Zweitprüfung zugestimmt: Ein Beleg bleibt Klasse 1, auch als PDF oder per Mail. Jeder andere Pflichttext außerhalb von Klasse 1 (zum Beispiel in einer Mail oder einem Export) gehört in Klasse 2. Die Klasse regelt nur die Übersetzung; die Sprache eines Dokuments richtet sich nach dem Standort.

Vor der ersten zweiten Sprache offen:

- die Pflichtschlüssel und die strittigen Fälle auf die beiden Klassen verteilen (die Markierungen im Katalog bleiben bis dahin),
- Länderfassungen für Steuerbegriffe („UID“, „USt“, in der Schweiz „MWST“),
- ein Glossar (zum Beispiel für „Anzahlung“, das nicht als Angeld übersetzt werden darf),
- den schmalen Bon des Ersatzbelegs und die Texte der Belegansicht von der Oberflächensprache lösen (Klasse 1),
- die Dokumentsprache je Standort und die Freigabe je Sprache.

## Quellen

- [Mehrsprachigkeit: Entscheidungsvorlage mit Aufwand](../konzepte/mehrsprachigkeit.md), besonders die Festlegungen vom 31.10.2026 und 02.12.2026
- [I18Next.Net](https://github.com/DarkLiKally/I18Next.Net) (Apache-2.0, Fassung 2.0.0 vom 04.10.2026), [i18next](https://www.i18next.com/)
- [ADR 0084](0084-alle-masken-nativ-web-fuer-dashboard-und-handy.md) (Masken nativ, Web für Dashboard und Handy), [ADR 0085](0085-api-version-in-den-pfaden.md) (API-Version im Pfad), [ADR 0108](0108-schriftstufen-aus-dem-theme-drei-groessen-je-person.md) (Mehrsprachigkeit im Layout vorbereitet)
