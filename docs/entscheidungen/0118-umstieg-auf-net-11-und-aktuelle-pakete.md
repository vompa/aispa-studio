# 0118. Umstieg auf .NET 11 und durchgängig aktuelle Pakete

- **Status:** angenommen
- **Datum:** 10.12.2026
- **Entschieden von:** Auftraggeber (Auftrag „Sicherheitslücken beheben“, „Update auf alle NuGets durchführen“, „auch die .NET-Version auf 11 anheben“ vom 10.12.2026), Umsetzung Claude

## Kontext

Der Anstoß war eine gemeldete Sicherheitslücke: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` und `Microsoft.Extensions.Identity.Core` in 10.0.15 tragen GHSA-47j5-f64q-w7xc (mittel). Weil `NU1902` im Repository als Fehler gilt, scheiterte schon die Wiederherstellung der Pakete.

Beim Beheben zeigte sich, dass der gesamte Paketstand hinterherhinkt und die Laufzeit .NET 10 inzwischen eine Generation zurückliegt. Das SDK 11.0.100 und die Laufzeiten `Microsoft.NETCore.App 11.0.0` und `Microsoft.AspNetCore.App 11.0.0` sind lokal vorhanden, alle tragenden Pakete (ASP.NET Core, EF Core, Npgsql, Aspire, Avalonia, Wolverine) gibt es stabil auf der 11er- bzw. passenden Linie. Ein Umstieg jetzt ist deutlich billiger als später: Die Oberfläche ist noch im Aufbau, es gibt keine ausgelieferte Version und keine Kundendaten.

Der Wechsel der Laufzeit ist eine grundsätzliche Entscheidung nach [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md) und braucht deshalb einen eigenen ADR.

## Optionen

| Option | Bewertung |
| --- | --- |
| Nur die beiden verwundbaren Pakete auf 10.0.16 heben | Verworfen. Behebt die Meldung, lässt aber rund 30 veraltete Pakete und eine Laufzeit zurück, deren Unterstützung vor der ersten Auslieferung endet. Die gleiche Arbeit fiele in wenigen Monaten erneut an, dann mit mehr Oberfläche und mehr Tests im Weg. |
| Pakete aktualisieren, aber auf .NET 10 bleiben | Verworfen. Die neuen Hauptversionen von EF Core, ASP.NET Core und Aspire sind auf .NET 11 ausgelegt; auf 10 bliebe man auf Zwischenständen stehen und bekäme erneut gemischte Abhängigkeitsbäume. Der Großteil des Aufwands (Analysator-Wellen, Prüfkette) fiele trotzdem an. |
| Auf .NET 11 heben und zugleich alle Pakete auf den neuesten stabilen Stand bringen | **Gewählt.** Ein einziger Durchlauf durch Bauen, Tests und Prüfkette statt zweier. Sicherheitslücken, veraltete Schnittstellen und Laufzeitwechsel werden gemeinsam erledigt, solange der Umfang klein ist. |
| Zusätzlich auf Vorschauversionen setzen (etwa Wolverine 7) | Verworfen. Wolverine 7 entfernt Verhalten, das hier noch genutzt wird; ein Vorschaustand brächte Risiko ohne Nutzen. Nur stabile Versionen. |

## Entscheidung

1. `global.json` fordert das SDK **11.0.100**, `Directory.Build.props` setzt **`net11.0`** für alle Projekte der Projektmappe. Die beiden Live-Test-Projekte außerhalb der Projektmappe gehen auf **`net11.0-windows`**.
2. Alle fest verdrahteten Pfade mit Zielframework werden mitgezogen: `scripts/live-tests.ps1` (drei Stellen) und `tests/AispaStudio.LiveTests.Launcher/MainViewModel.cs`.
3. Das API-Abbild baut auf `mcr.microsoft.com/dotnet/sdk:11.0` und läuft auf **`11.0-resolute-chiseled-extra`**. Mit .NET 11 löst *resolute* (Ubuntu 26.04) das bisherige *noble* ab; die Wahl „chiseled-extra“ bleibt unverändert, weil `InvariantGlobalization=false` ICU und Zeitzonen braucht.
4. Alle Paketversionen in `Directory.Packages.props` gehen auf den neuesten stabilen Stand ihrer Linie. Ausdrücklich eingefroren bleiben **PDFsharp 6.2.4** ([ADR 0092](0092-pdfsharp-bleibt-auf-6-2-4.md)), **DocumentFormat.OpenXml 3.1.1** (muss zu ClosedXML passen) und **Velopack 1.2.161** ([ADR 0104](0104-velopack-im-gleichschritt-mit-dem-werkzeug.md)).
5. Die Roslyn-Pakete sind **nicht mehr auf 5.0.0 eingefroren**, sondern einheitlich auf **5.9.0** gesetzt. Der frühere Kommentar in `Directory.Packages.props` nannte einen Grund, den es nicht gibt; `dotnet nuget why` zeigt, dass 5.0.0 nur eine Untergrenze aus `WolverineFx.RuntimeCompilation → JasperFx.RuntimeCompiler` ist, keine feste Bindung. EF Core Design 11 verlangt genau 5.9.0, deshalb 5.9.0 und nicht höher.
6. `Microsoft.Bcl.Cryptography` wird auf **11.0.1** festgelegt, um GHSA-jhxf-6qff-p2jg aus dem transitiven Baum zu entfernen.
7. Die von .NET 11 neu gemeldeten Verstöße werden behoben, nicht unterdrückt: `ExecuteSqlInterpolatedAsync` → `ExecuteSqlAsync` (gleiche Aufrufform, Parametrisierung bleibt), `JsonDocument.Parse(…).RootElement` → `JsonElement.Parse` (CA2026), überflüssige `using`-Zeilen für `System.Net.Http.Json` (jetzt implizit) entfernt.
8. Die Abbruchbehandlung in `src/AispaStudio.Client/HttpApiClient.cs` wird um einen zweiten `catch`-Block ergänzt, der Abbrüche ohne aufgezeichneten Ursprung dem Aufrufer zuordnet. Das ist nötig, weil .NET 11 den Abbruch auch erst beim Puffern der Antwort auslösen kann, also nach der Handler-Kette.
9. Die Arbeitsabläufe in `.github/workflows/` bleiben unverändert: `actions/setup-dotnet@v6` wird ohne `dotnet-version` aufgerufen und folgt damit `global.json`.
10. .NET 11 wandelt `double` mit dem exakten Binärwert in `decimal` um, nicht mehr auf 15 Stellen gerundet. Wo ein so umgewandelter Wert verglichen wird, wird zuerst ganzzahlig gerechnet (Stundengrenze im Dienstplan: erst Minuten addieren, dann teilen).

## Begründung

Der Umstieg ist jetzt am billigsten. Es gibt keine ausgelieferte Version, keine Kundendaten und keine Migrationen, die eine alte Laufzeit festhalten. Jeder Monat Wartezeit vergrößert nur die Menge an Code, die den Analysator-Wellen standhalten muss.

Die Analysator-Meldungen wurden behoben statt abgeschaltet, weil sie echte Punkte treffen: `ExecuteSqlInterpolatedAsync` ist abgekündigt, `JsonDocument.Parse(…).RootElement` hält ein Dokument offen, das niemand freigibt. Beim Umbau auf `ExecuteSqlAsync` wurde bewusst **nicht** auf `ExecuteSqlRawAsync` gewechselt: Das würde die Platzhalter der Zeichenkette in eingesetzten Text verwandeln und damit SQL-Einschleusung ermöglichen.

Die Roslyn-Sperre aufzulösen war der einzige Weg aus 15 `NU1608`-Fehlern. Statt der Vermutung im alten Kommentar zu folgen, wurde die Abhängigkeitskette mit `dotnet nuget why` und den `.nuspec`-Dateien nachgesehen. Ergebnis: eine Untergrenze, kein Zwang. Alle elf Pakete der Familie werden im Gleichschritt gesetzt, damit kein gemischter Stand entsteht.

Das OpenAPI-Dokument bleibt bei Version 3.1 ([ADR 0085](0085-api-version-in-den-pfaden.md)), obwohl 3.2 jetzt die Vorgabe wäre; das ist beim Erzeugen im Build und zur Laufzeit eingestellt. Pfade und Typen sind unverändert. Neu dokumentiert .NET 11 bei 22 Aufrufen die Antwort 401, und zwei Aufzählungen führen `null` nicht mehr als Wert. Die 200-Antwort der beiden Passkey-Aufrufe ging dabei verloren und ist ausdrücklich ergänzt. Der große Rest des Diffs ist die Reihenfolge des neuen Erzeugers.

Die Ergänzung im `HttpApiClient` greift nur, wenn gar kein Ursprung aufgezeichnet wurde. Wurde einer aufgezeichnet und passt er nicht, bleibt das Verhalten wie bisher. Damit bleibt die Zusage erhalten, dass fremde Abbrüche gemeldet werden, während eigene still bleiben.

## Folgen und Stand

- Entwicklungsrechner und Bauumgebung brauchen das .NET SDK 11; die Abläufe ziehen das über `global.json` automatisch nach.
- Wiederherstellung ohne Fehler, Prüfung auf Sicherheitslücken ohne Befund für alle neun Projekte, Bau in Release mit 0 Fehlern und 0 Warnungen, Formatprüfung ohne Änderung, Web-Kette grün.
- Voller Testlauf: 7733 Tests, 27 rot. Vier Ursachen lagen in .NET 11 (Umwandlung `double` zu `decimal`, `UriBuilder` meldet einen unlesbaren Rechnernamen als `ArgumentException`, OpenAPI-Vorgabe 3.2, Metadaten von `ShortCircuit`), eine im Testserver der Anmelde-Tests (ungelesener Anfragerumpf); 15 API-Tests mit abgebrochenen Verbindungen liefen allein grün. Nach den Korrekturen sind die betroffenen Klassen grün; ein zweiter voller Lauf fand nicht statt.
- `THIRD-PARTY-NOTICES.md` wurde neu erzeugt (193 Bausteine, 26 Lizenztexte).
- Beide Live-Test-Projekte bauen auf `net11.0-windows` fehlerfrei. Dass sie dort auch **laufen**, ist damit noch nicht gezeigt.
- `WolverineFx` liefert keine Abhängigkeitsgruppe für `net11.0` und löst über seine `net10.0`-Gruppe auf. Das ist zulässig und funktioniert, sollte aber beim nächsten Wolverine-Sprung erneut geprüft werden.
- `Microsoft.CodeAnalysis.Analyzers` löst auf eine Vorschauversion auf. Das Paket wird nur beim Bauen verwendet und nicht ausgeliefert, deshalb bleibt es ungebunden.

**Nicht Teil:** Der Sprung auf Wolverine 7. Wolverine 6 meldet beim Start, dass `MultipleHandlerBehavior.ClassicCombineIntoOneLogicalHandler` in Version 7 entfällt. Die Umstellung gehört zum Wolverine-Sprung, nicht zum Laufzeitwechsel.

**Nicht Teil:** Eine Überprüfung, ob die Live-Tests mit Avalonia 12.2.1 und FlaUI 5.0.0 auf .NET 11 tatsächlich durchlaufen. Sie laufen nur auf Abruf und nicht in der CI.

**Offen:** Der offene Dependabot-Pull-Request #122 kann sich mit diesen Paketständen überschneiden. Er ließ sich nicht einsehen, weil `gh` in dieser Umgebung nicht angemeldet ist; nach dem Zusammenführen prüfen und gegebenenfalls schließen.

**Offen:** Ob der volle Aspire-Wirt in 17.0.1 auf .NET 11 vollständig trägt, ist nur für den Npgsql-Baustein belegt.

## Quellen

- [ADR 0019](0019-autonomes-arbeiten-bis-zum-prototyp.md): autonomes Arbeiten bis zum Prototyp
- [ADR 0092](0092-pdfsharp-bleibt-auf-6-2-4.md): PDFsharp bleibt auf 6.2.4
- [ADR 0104](0104-velopack-im-gleichschritt-mit-dem-werkzeug.md): Velopack im Gleichschritt mit dem Werkzeug
- [ADR 0111](0111-windows-code-kennzeichnen-und-kapseln.md): Windows-Code kennzeichnen und kapseln
- [PR-Protokoll](../umsetzung/pr-protokoll.md)
- GHSA-47j5-f64q-w7xc (ASP.NET Core Identity), GHSA-jhxf-6qff-p2jg (`Microsoft.Bcl.Cryptography`)
- `Directory.Packages.props`, `Directory.Build.props`, `global.json`, `docker/api.Dockerfile`, `src/AispaStudio.Client/HttpApiClient.cs`
