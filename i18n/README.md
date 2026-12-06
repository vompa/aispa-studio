# Texte der Oberfläche (i18n)

Grundlage ist [ADR 0112](../docs/entscheidungen/0112-mehrsprachigkeit-im-i18next-format.md). Umgestellt sind in der Windows-App die Anmeldemaske sowie die Ansichten zu Start und Einrichtung (Startbildschirm, Assistent „Betrieb einrichten“, Sicherung, Netz) mit ihren ViewModels. Dazu gehören die Statusmeldungen aus `MainViewModel`, die Karten zum Wiederherstellen und Verbinden und die Wochentage der Öffnungszeiten. Umgestellt ist außerdem die Programmhülle (Navigation, Banner, Konto-Menü, Meldungen unten, Beispiel-Spa, Köpfe und Reiter der Seitenleisten, Seitenleiste „Meldungen“, Hilfe); der Kalender reicht den Übersetzer an die von ihm erzeugten ViewModels mit Katalogtexten weiter. Im C# umgestellt sind im Kalender die vom Werkzeug ersetzbaren Texte, dazu die Termin-Seitenleiste mit Anamnese, Einwilligung, Anzahlung und Kartengarantie, Buchung, Gruppenbuchung, Posteingang und die Rückfragen zum Zurücknehmen einer Stornierung; Reste (statische Listen, Konstanten, zusammengesetzte Sätze) folgen. Umgestellt sind außerdem die AXAML-Texte aller Masken und Steuerelemente (T-206 Lager, T-207 alle übrigen; bis auf einen Satz mit `{{1}}` bis `{{5}}` in `RemindersView`). Unter `Services` kommen die Funde der Startprüfung und die Meldungen von lokalem Server, Sicherung, Abgleich, Hilfe, Druck und Zugang zur API aus dem Katalog. Die Meldungen, die der gemeinsame Zugang (`AispaStudio.Client`) selbst in ein Ergebnis schreibt, übersetzt die Windows-App; seine Ausnahmetexte gehen nur ins Protokoll und bleiben deutsch. Aus dem Katalog kommen auch der Stand des Terminal-Agenten und der Platzhalter für anonymisierte Gäste im Offline-Bestand. Die Ergebnistexte der Terminal-Protokolle (`Opi`, `Zvt`) bleiben deutsch, weil sie an den Server gehen und mit der Kartenzahlung gespeichert werden.

## Dateien

- `de.json` ist der Katalog und die einzige Quelle: je Schlüssel `text`, `note` (Hinweis für die Übersetzung), `area` und `mandatory` (Pflichttext, wird ohne namentliche Freigabe nicht übersetzt).
- `mandatory` ist `true`, wenn mindestens eines zutrifft ([ADR 0112](../docs/entscheidungen/0112-mehrsprachigkeit-im-i18next-format.md), Nachtrag 05.12.2026):
  - Der Text steht auf einem Dokument, das das Haus verlässt oder aufbewahrt wird (Beleg, Bon, PDF, Export, Mail).
  - Der Text hält eine Erklärung fest oder fragt sie ab (Einwilligung, Anamnese, Bestätigung vor Storno oder Abschluss).
  - Der Text behauptet eine Rechtslage oder sichert sie zu (zum Beispiel „braucht keine Einwilligung“ oder „AISPA hält nie Geld“).
  - Der Text gehört zur Warnliste: Gesundheit, Geld, endgültiges Löschen, Wiederherstellungsschlüssel.
  - Ausnahme: Beim Storno von Termin und Eintritt ist der Dialog nur Pflichttext, wenn das Storno Geld oder Belege betrifft, dann samt Titel und Knopf.
- Pflichttexte haben zwei Klassen (ADR 0112, zweiter Nachtrag vom 05.12.2026): Belegtexte (auch als PDF oder per Mail) und gesetzlich vorgegebener Wortlaut werden nicht mit der Oberflächensprache übersetzt, ihre Sprache richtet sich nach dem Standort; alle übrigen werden übersetzt, aber nur mit namentlicher Freigabe. Im Katalog sind die Klassen noch nicht getrennt.
- `de/{namensraum}.json` sind erzeugte i18next-Dateien. Sie werden committet, in die Windows-App eingebettet und von den Analyzern von `I18Next.Net.Generators` gelesen. Nicht von Hand ändern.

## Neuen Text anlegen

1. Schlüssel in `de.json` eintragen. Der erste Teil ist der Namensraum (`login`), der Rest ist englisch in camelCase, nach Bereich gegliedert: `login.setup.title`. Ein Name ist entweder Text oder Gruppe, nicht beides (`login.password` und `login.password.forgot` gehen nicht zusammen).
2. Platzhalter heißen `{{name}}`. Mehrzahl über zwei Einträge `…_one` und `…_other` und den Wert `count`; `count` nur für die Mehrzahl verwenden.
3. Dateien erzeugen: `python -X utf8 scripts/i18n-generate.py`. Den Katalog und `de/*.json` zusammen committen; `LocalizationTests` prüft, dass beide übereinstimmen.
4. Verwenden (ViewModels mit berechneten Texten erben von `LocalizedViewModel` und nennen dort die Eigenschaften, die dem Sprachwechsel folgen):
   - AXAML: `xmlns:loc="using:AispaStudio.Desktop.Localization"`, dann `Text="{loc:T login.setup.title}"`. Das geht für jede Eigenschaft, die eine Bindung annimmt (`Content`, `ToolTip.Tip`, `AutomationProperties.Name`, `Label` von `FormField` …). Der Text folgt dem Sprachwechsel ohne Neustart.
   - ViewModel: `ITranslator` über den Konstruktor annehmen, Schlüssel als Konstante aus `TextKeys.Keys` (`TextKeys.Keys.Login.Setup.Step`), Werte als anonymes Objekt: `translator.Translate(TextKeys.Keys.Login.Setup.Step, new { step = 1, total = 3 })`. Ein unbekannter Schlüssel ist damit ein Fehler beim Bauen. Berechnete Texte melden beim Sprachwechsel ihre Änderung (Beispiel: `LoginViewModel`).
5. Ungültiges JSON in `de/*.json` bricht den Bau ab (I18N001). Schlüssel in AXAML prüft `LocalizationTests`, nicht der Analyzer.

## Regeln für Schlüssel und Sätze

Nach den [i18next Best Practices](https://www.i18next.com/principles/best-practices):

- Ein ganzer Satz ist ein Schlüssel. Platzhalter stehen nur für Werte, die erst zur Laufzeit bekannt sind, nie für Wortbausteine. Vorab bekannte Varianten sind eigene Sätze oder bekommen ein Context-Suffix (`key_creditCard`).
- Mehrzahl nur über `count` (`_one`, `_other`), kein `if (count == 1)` im Code.
- Schlüssel nach der Bedeutung benennen, nicht nach dem Wortlaut. Je Bedeutung ein Schlüssel: dasselbe Wort mit anderer Bedeutung (Überschrift, Knopf, Zustand) bekommt einen eigenen.
- Zahlen und Daten nicht selbst zu Text bauen, wenn ein Format im Platzhalter geht. Würde sich dadurch der deutsche Text ändern, bleibt das Format im Code. Pflichtzahlen und Belege folgen dem Land des Standorts, nicht der Sprache (ADR 0112, Punkt 9).
- Keine neuen festen Breiten, die auf die Länge des deutschen Texts abgestimmt sind.

## Sperre gegen feste Texte

`FixedUiTextTests` zählt je Datei der Windows-App die festen Texte: in AXAML die sichtbaren Attribute (`Text`, `Content`, `Header`, `ToolTip.Tip`, `Label`, `ActionText`, `Help`, `ui:DisabledHint.Text` …), in C# unter `ViewModels` und `Views` Literale mit zwei Wörtern, mit Umlaut oder mit einem Wort (mindestens drei Buchstaben, darunter ein Kleinbuchstabe), das durch Leerzeichen von einem Platzhalter getrennt ist (`$"{name} entfernen"`), ohne Logger-Aufrufe, `throw` und Adressen (ohne Leerraum außerhalb der Platzhalter: Beginn `api/` oder `/api/`, `://` oder ein Query-Teil wie `?from=`). Der Bestand steht in `tests/AispaStudio.Desktop.Tests/fixed-ui-texts.json` und darf nur sinken.

- **Mehr Treffer:** den neuen Text als Schlüssel anlegen (unten).
- **Weniger Treffer:** Liste senken und mit committen: den Test einmal mit der Umgebungsvariable `AISPA_UPDATE_TEXT_BASELINE=1` ausführen. Der Lauf hebt keinen Wert an.
- **Datei umbenannt oder geteilt:** die Einträge in der Liste von Hand verschieben; die Summe bleibt gleich oder sinkt.

Nicht erkannt: einzelne Wörter ohne Umlaut in C# ohne Platzhalter daneben (auch mit Bindestrich wie „PDF-Datei“), Elementinhalt und `Setter Value` in AXAML, `StringFormat` in Bindungen, C# außerhalb von `ViewModels` und `Views`. Auch dort gehören neue Texte in den Katalog.

## Masken per Skript umstellen

`scripts/i18n-migrate-axaml.py` ersetzt die festen Texte in AXAML auf Position durch `{loc:T …}` und legt je Fundstelle einen Schlüssel `bereich.maske.element.attribut` an (`x:Name`, sonst Elementtyp, mit Zähler). Gleicher Text wird nicht zusammengelegt. Es erkennt genau das, was die Sperre zählt.

1. Trockenlauf: `python -X utf8 scripts/i18n-migrate-axaml.py "Views/Stock*.axaml" --report .test-logs/i18n.txt`. Der Bericht nennt ersetzte und übersprungene Stellen, Pflichttexte zur Durchsicht und die Tests mit ersetztem Wortlaut.
2. Mit `--apply` schreiben, dann `python -X utf8 scripts/i18n-generate.py` und die Ausgangsliste senken (oben).
3. Für `mandatory` macht das Skript nur einen Vorschlag nach dem Dateinamen (Kassa, Register, Beleg, Buchhaltung, Compliance, Anamnese, Rechnungsempfänger, KI-Fußzeile und KI-Seiten). Es gilt die Regel unter „Dateien“: jeden neuen Schlüssel daran prüfen, nicht nur die Liste „zur Durchsicht“. Die vorhandenen Pflichtschlüssel werden erst vor der ersten zweiten Sprache nach der Regel umsortiert.
4. Übersprungen werden Texte mit `{{` oder `$t(` und Elemente, die kein Steuerelement sind. Eine `string`-Eigenschaft ohne AvaloniaProperty bricht den Bau (AVLN3000); eine `object`-Eigenschaft ohne AvaloniaProperty baut durch und zeigt zur Laufzeit den Typnamen der Bindung, solche Ziele gehören in die Ausschlussliste `UNBINDABLE`.

## C#-Texte per Werkzeug umstellen

`tools/I18nMigrateCs` (Roslyn, nicht in der Solution, nicht ausgeliefert) ersetzt deutsche Literale in C# unter `ViewModels` und `Views` auf Position durch `T(TextKeys.Keys.…)` und legt je Fundstelle einen Schlüssel `bereich.klasse.zweck` an (Zweck aus dem Zielnamen, sonst Zähler). Es erkennt dieselben Literale wie die Sperre, ausgenommen ein einzelnes Wort neben einem Platzhalter; solche Stellen gehören von Hand in den Katalog.

1. Trockenlauf aus dem Hauptordner: `dotnet run --project tools/I18nMigrateCs -- "ViewModels/Stock*.cs" --report .test-logs/i18n-cs.txt`. Ohne Muster prüft es alle Dateien. Der Bericht zählt je Datei: ersetzbar, ersetzbar nach Basiswechsel, nicht ersetzbar mit Grund, daneben die Zahl der Sperre.
2. Ersetzt wird nur in Klassen, die von `LocalizedViewModel` erben. Klassen mit `ViewModelBase` vorher von Hand umstellen (`ITranslator? translator = null` als letzter Parameter, Teile bekommen den Übersetzer des Besitzers).
3. Mit `--apply` schreiben, dann `python -X utf8 scripts/i18n-generate.py` und die Ausgangsliste senken. Die Eigenschaften mit Ausdruckskörper, die der Bericht nennt, in die `translated`-Liste des Basisaufrufs eintragen.
4. Sichere Orte: `return`, Ausdruckskörper, Zuweisung an eine string-Eigenschaft, rechte Seite von `??`, Argument einer Fehler- oder Statusmeldung, Argument eines Aufrufs oder Konstruktors, dessen im Quelltext aufgelöster Zielparameter Anzeigetext ist (`title`, `text`, `message`, `label`, `hint`, `tip`, `description`, `heading`, auch als letztes Wort wie `actionText`; nie `Add`, `*Async` oder `*Request`/`*Dto`/`*Command`). `$"…"` nur mit Bezeichnern und Memberzugriffen als Platzhalter (`{{number}}` für `Order.Number`). Alles andere bleibt mit Grund stehen: static, const, Initialisierer, Attribute, Formatangaben, `count`, Ausdrücke, Vergleiche, Verkettung und alle übrigen Methodenargumente. API-Pfade, URLs und Query-Teile zählen gar nicht.
5. Satzbausteine, die über einen Rückgabewert in einen Platzhalter fließen, erkennt das Werkzeug nicht; sie bleiben zeichengleich und gehören von Hand als ganze Sätze neu geschnitten.
6. Tests des Werkzeugs: `dotnet test --project tools/I18nMigrateCs.Tests -c Release`.

## Tests

- Tests, die einen Text der Oberfläche suchen oder vergleichen, holen ihn über den Schlüssel: `UiText.T("stock.suppliers.newSupplierButton.content")`, mit Werten `UiText.T(key, new { count = 2 })`. Neue Tests prüfen keine fest geschriebenen deutschen Oberflächentexte mehr.
- Quelltextprüfungen lesen AXAML mit `UiText.Axaml(pfad)`, also mit dem deutschen Katalogtext an der Stelle jedes `{loc:T …}`. Ohne das prüfen sie nach der Umstellung nichts mehr.
- Ausnahme: wenige benannte Wortlaut-Tests für Pflichttexte (`mandatory`) und die Zeichengleichheit bei der Umstellung. Namen der Testmethoden bleiben deutsch.
- `LocalizationTests` zeigt jede Maske mit Katalogtexten in der Pseudosprache (aufgelöst über `x:Class`); ein Text, der gleich bleibt, ist noch fest. Eine Ausnahmeliste je Maske gibt es nicht mehr; benannt bleiben nur die Texte der Steuerelemente (`ControlTexts`) und Wortlaut, der in jeder Sprache gleich ist (`UntranslatedLiterals`). Ein weiterer Test lädt jede dieser Masken und prüft auf „⚠“ und auf Bindungen, die in einer nicht bindbaren Eigenschaft als Typname landen.

## Nicht übersetzt

Eigennamen und Formate bleiben Literale: der Produktname „AISPA Studio“ (in der Navigation „AISPA“), Schrittziffern, Eingabemuster wie `ABCD-EFGH`, Zeichen für verdeckte Eingaben. Bewusste Literale mit Wörtern stehen in `IntendedLiterals` (`ArchitectureScan.Texts.cs`).

Ebenfalls fest bleiben:

- Texte, die gespeichert oder an den Server gesendet werden: Stornogründe, „Folgetermin“, der Buchungsgrund im Lager und die Ergebnistexte von `Opi` und `Zvt`. Sie bleiben deutsch, bis eine eigene Aufgabe sie auf Kennungen umbaut.
- Der Ersatzname `Export{ext}`, wenn der Server keinen Dateinamen nennt (`ExportViewModel`).
- Vorgeschlagene Dateinamen wie `lohn-{format}-{monat}.csv` (`PayrollViewModel`): Dateien für Steuerberatung und Ablage heißen in jeder Sprache gleich.
- Das Kennzeichen „DE“ im Posteingang.

Zwei Texte auf dem Beleg kommen aus dem Katalog, aber immer aus dem deutschen Übersetzer (`Translations.German`): die Überschrift „ÜBUNGSKASSA – kein gültiger Beleg“ in der Belegansicht und auf dem breiten Ersatzbeleg und die Zeile mit der UID des Unternehmens in der Belegansicht. Die übrigen Belegtexte, auch der schmale Bon des Ersatzbelegs, folgen noch der Oberflächensprache; das ist vor der ersten zweiten Sprache offen.
