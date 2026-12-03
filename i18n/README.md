# Texte der Oberfläche (i18n)

Grundlage ist [ADR 0112](../docs/entscheidungen/0112-mehrsprachigkeit-im-i18next-format.md). Umgestellt ist bisher die Anmeldemaske der Windows-App (`LoginView`, `LoginViewModel`).

## Dateien

- `de.json` ist der Katalog und die einzige Quelle: je Schlüssel `text`, `note` (Hinweis für die Übersetzung), `area` und `mandatory` (Pflichttext, wird ohne namentliche Freigabe nicht übersetzt).
- `de/{namensraum}.json` sind erzeugte i18next-Dateien. Sie werden committet, in die Windows-App eingebettet und von den Analyzern von `I18Next.Net.Generators` gelesen. Nicht von Hand ändern.

## Neuen Text anlegen

1. Schlüssel in `de.json` eintragen. Der erste Teil ist der Namensraum (`login`), der Rest ist englisch in camelCase, nach Bereich gegliedert: `login.setup.title`. Ein Name ist entweder Text oder Gruppe, nicht beides (`login.password` und `login.password.forgot` gehen nicht zusammen).
2. Platzhalter heißen `{{name}}`. Mehrzahl über zwei Einträge `…_one` und `…_other` und den Wert `count`; `count` nur für die Mehrzahl verwenden.
3. Dateien erzeugen: `python -X utf8 scripts/i18n-generate.py`. Den Katalog und `de/*.json` zusammen committen; `LocalizationTests` prüft, dass beide übereinstimmen.
4. Verwenden:
   - AXAML: `xmlns:loc="using:AispaStudio.Desktop.Localization"`, dann `Text="{loc:T login.setup.title}"`. Das geht für jede Eigenschaft, die eine Bindung annimmt (`Content`, `ToolTip.Tip`, `AutomationProperties.Name`, `Label` von `FormField` …). Der Text folgt dem Sprachwechsel ohne Neustart.
   - ViewModel: `ITranslator` über den Konstruktor annehmen, Schlüssel als Konstante aus `TextKeys.Keys` (`TextKeys.Keys.Login.Setup.Step`), Werte als anonymes Objekt: `translator.Translate(TextKeys.Keys.Login.Setup.Step, new { step = 1, total = 3 })`. Ein unbekannter Schlüssel ist damit ein Fehler beim Bauen. Berechnete Texte melden beim Sprachwechsel ihre Änderung (Beispiel: `LoginViewModel`).
5. Ungültiges JSON in `de/*.json` bricht den Bau ab (I18N001). Schlüssel in AXAML prüft `LocalizationTests`, nicht der Analyzer.

## Sperre gegen feste Texte

`FixedUiTextTests` zählt je Datei der Windows-App die festen Texte: in AXAML die sichtbaren Attribute (`Text`, `Content`, `Header`, `ToolTip.Tip`, `Label` …), in C# unter `ViewModels` und `Views` Literale mit zwei Wörtern oder mit Umlaut, ohne Logger-Aufrufe und `throw`. Der Bestand steht in `tests/AispaStudio.Desktop.Tests/fixed-ui-texts.json` und darf nur sinken.

- **Mehr Treffer:** den neuen Text als Schlüssel anlegen (unten).
- **Weniger Treffer:** Liste senken und mit committen: den Test einmal mit der Umgebungsvariable `AISPA_UPDATE_TEXT_BASELINE=1` ausführen. Der Lauf hebt keinen Wert an.
- **Datei umbenannt oder geteilt:** die Einträge in der Liste von Hand verschieben; die Summe bleibt gleich oder sinkt.

Nicht erkannt: einzelne Wörter ohne Umlaut in C#, Elementinhalt und `Setter Value` in AXAML, `StringFormat` in Bindungen, C# außerhalb von `ViewModels` und `Views`. Auch dort gehören neue Texte in den Katalog.

## Nicht übersetzt

Eigennamen und Formate bleiben Literale: der Produktname „AISPA Studio“, Schrittziffern, Eingabemuster wie `ABCD-EFGH`, Zeichen für verdeckte Eingaben. Bewusste Literale mit Wörtern stehen in `IntendedLiterals` (`ArchitectureScan.Texts.cs`).
