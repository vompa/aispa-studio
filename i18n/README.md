# Texte der Oberfläche (i18n)

Grundlage ist [ADR 0112](../docs/entscheidungen/0112-mehrsprachigkeit-im-i18next-format.md). Umgestellt sind in der Windows-App die Anmeldemaske sowie die Ansichten zu Start und Einrichtung (Startbildschirm, Assistent „Betrieb einrichten“, Sicherung, Netz) mit ihren ViewModels. Dazu gehören die Statusmeldungen aus `MainViewModel`, die Karten zum Wiederherstellen und Verbinden und die Wochentage der Öffnungszeiten. Umgestellt ist außerdem die Programmhülle (Navigation, Banner, Konto-Menü, Meldungen unten, Beispiel-Spa, Köpfe und Reiter der Seitenleisten, Seitenleiste „Meldungen“, Hilfe); die Texte der Seitenleisten folgen dem Sprachwechsel erst, wenn der Kalender den Übersetzer durchreicht. Die Funde der Startprüfung und die Meldungen des lokalen Servers (`Services`) kommen noch nicht aus dem Katalog.

## Dateien

- `de.json` ist der Katalog und die einzige Quelle: je Schlüssel `text`, `note` (Hinweis für die Übersetzung), `area` und `mandatory` (Pflichttext, wird ohne namentliche Freigabe nicht übersetzt).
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

`FixedUiTextTests` zählt je Datei der Windows-App die festen Texte: in AXAML die sichtbaren Attribute (`Text`, `Content`, `Header`, `ToolTip.Tip`, `Label` …), in C# unter `ViewModels` und `Views` Literale mit zwei Wörtern oder mit Umlaut, ohne Logger-Aufrufe und `throw`. Der Bestand steht in `tests/AispaStudio.Desktop.Tests/fixed-ui-texts.json` und darf nur sinken.

- **Mehr Treffer:** den neuen Text als Schlüssel anlegen (unten).
- **Weniger Treffer:** Liste senken und mit committen: den Test einmal mit der Umgebungsvariable `AISPA_UPDATE_TEXT_BASELINE=1` ausführen. Der Lauf hebt keinen Wert an.
- **Datei umbenannt oder geteilt:** die Einträge in der Liste von Hand verschieben; die Summe bleibt gleich oder sinkt.

Nicht erkannt: einzelne Wörter ohne Umlaut in C#, Elementinhalt und `Setter Value` in AXAML, `StringFormat` in Bindungen, C# außerhalb von `ViewModels` und `Views`. Auch dort gehören neue Texte in den Katalog.

## Nicht übersetzt

Eigennamen und Formate bleiben Literale: der Produktname „AISPA Studio“ (in der Navigation „AISPA“), Schrittziffern, Eingabemuster wie `ABCD-EFGH`, Zeichen für verdeckte Eingaben. Bewusste Literale mit Wörtern stehen in `IntendedLiterals` (`ArchitectureScan.Texts.cs`).
