# 0111. Windows-Code kennzeichnen und kapseln

- **Status:** vorgeschlagen
- **Datum:** 02.12.2026
- **Entschieden von:** Auftraggeber (Auftrag vom 30.11.2026), Vorgehen von der Leitung der Aufgabe T-157 festgelegt, Umsetzung Claude

## Kontext

Der Auftraggeber verlangt am 30.11.2026: „alle Windows-spezifischen Codeteile mit Systemflags versehen, damit eine spätere Plattformunabhängigkeit gegeben ist“. Zum Start wird nur die Windows-App ausgeliefert ([ADR 0059](0059-zum-start-nur-die-windows-app.md)). Der Einzelplatz soll aber nicht an Windows gebunden werden.

Die Windows-App (`src/AispaStudio.Desktop`) baut auf `net10.0` ohne Plattform-Zusatz. Erst beim Veröffentlichen legt die Projektdatei `RuntimeIdentifier` `win-x64` fest. Windows-Code steckt an drei Arten von Stellen:

- **Native Funktionen:** sechs `DllImport` in vier Dateien (user32, winspool, kernel32).
- **Registry:** zwei Zugriffe (Textgröße, WebView2-Runtime).
- **WebView2:** COM-Aufrufe für Ordnerzuordnung, Zoom und den Druckdialog von Windows. Dazu kommen Typprüfungen der Ereignisargumente.

DPAPI (`ProtectedData`) für Anmeldung, Offline-Daten und Zugangsdaten war schon gekennzeichnet. Das galt auch für die beiden Registry-Zugriffe.

Der Analyzer CA1416 ist in .NET von Haus aus eingeschaltet. Durch `TreatWarningsAsErrors` ist er schon ein Fehler. Er meldet aber nur Aufrufe von APIs, die selbst `[SupportedOSPlatform]` tragen. Das gilt für Registry und `ProtectedData`, aber nicht für eigene `DllImport` und nicht für die WebView2-Typen von Avalonia. Diese Stellen waren für den Analyzer unsichtbar.

## Optionen

| Option | Bewertung |
| --- | --- |
| Compiler-Schalter (`#if WINDOWS`) je Plattform | Verworfen. Gebaut und getestet würde nur eine Fassung; die andere fällt erst beim ersten Bau auf der anderen Plattform auf. |
| Zweites Ziel `net10.0-windows` neben `net10.0` | Verworfen. Doppelte Builds und Testläufe ohne Nutzen, solange nur Windows ausgeliefert wird. |
| `RuntimeIdentifier` ändern oder entfernen | Verworfen. Er gilt nur beim Veröffentlichen und betrifft das Windows-Paket ([ADR 0078](0078-windows-paket-win-x64.md)); er bleibt. |
| Kennzeichnen mit `[SupportedOSPlatform("windows")]`, Weiche mit `OperatingSystem.IsWindows()`, Riegel-Test | Gewählt. |

## Entscheidung

1. **Kennzeichnen:** Jede Stelle, die Windows braucht, trägt `[SupportedOSPlatform("windows")]`: jede `DllImport`- und `LibraryImport`-Deklaration, jede Methode mit Registry-Zugriff, jede Methode mit WebView2-COM-Aufruf. Ist ein ganzer Typ Windows-Code, trägt der Typ das Attribut.
2. **Kapseln nach dem Muster `ISystemTextScale`:** Die öffentliche Methode bleibt plattformneutral und prüft `OperatingSystem.IsWindows()`. Der Windows-Teil steht in einer gekennzeichneten privaten Methode. Die Ausweichumsetzung ist der neutrale Wert dieser Methode (1,0, `false`, keine Wirkung). Interfaces gibt es dort, wo sie schon bestanden oder Tests die Quelle tauschen (`ISystemTextScale`, `ISystemFacts`, `ISessionStore`, `IOfflineStore`, `ISecretProtector`, `IDocumentPrinter`, `IFolderOpener`, `IBackupScheduler`); `ReducedMotion` hat dafür den Haken `SystemSource`. Die statischen Klassen `ReducedMotion`, `EmbeddedBrowser`, `ToolTipBehavior` und `WebView2PrintDialog` bekommen kein neues Interface: Kein Verwender erreicht ihren Windows-Teil ohne Prüfung, ein Interface wäre auf Vorrat.
3. **Keine plattformbezogenen Compiler-Schalter.** `#if DEBUG` in `Program.cs` bleibt; es betrifft keine Plattform.
4. **CA1416 als Fehler** steht ausdrücklich in `.editorconfig` (`dotnet_diagnostic.CA1416.severity = error`). Damit hängt die Regel nicht mehr nur an `TreatWarningsAsErrors`.
5. **Riegel-Test:** `PlatformMarkingTests` durchsucht den Quelltext von `src/AispaStudio.Desktop` nach `DllImport`, `LibraryImport`, `Registry`, `RegistryKey`, `IWindowsWebView2PlatformHandle` und `WindowsWebView2EnvironmentRequestedEventArgs`. Jeder Treffer muss am Mitglied oder am Typ gekennzeichnet sein. Ausnahmen stehen mit Begründung in einer Liste im Test. Eine Ausnahme, die nicht mehr zutrifft, macht den Test ebenfalls rot.

## Begründung

Erst die Kennzeichnung macht die eigenen Windows-Aufrufe für CA1416 sichtbar. Ab dann meldet der Build jeden neuen Verwender, der ohne `OperatingSystem.IsWindows()` aufruft. Das gilt auch im Testprojekt. Der Riegel-Test sorgt dafür, dass eine neue native Funktion nicht ungekennzeichnet hereinkommt, denn ohne Kennzeichnung schweigt der Analyzer. Ein einziger Build bleibt für alle Plattformen gültig, und die Tests laufen gegen genau den Code, der ausgeliefert wird.

## Folgen und Stand

- Umgesetzt in T-157 (02.12.2026). Die Bestandsaufnahme als Tabelle steht im [PR-Protokoll](../umsetzung/pr-protokoll.md), Abschnitt „Windows-Code gekennzeichnet“.
- Unter Windows ändert sich kein Verhalten.
- **Nicht Teil:** Ersatz für WebView2 (Hilfe, Drucken) auf anderen Systemen. Dort öffnet sich die Hilfe nicht, und der Druck meldet „Kein Drucker eingerichtet“.
- **Offen:**
  - Außerhalb von Windows speichert die App Zugangsdaten ohne Schutz (`PlainProtector`) und Anmeldung und Offline-Daten nur im Speicher. Die Ausweichumsetzungen sind für Tests gebaut, nicht für den Betrieb auf einem anderen System.
  - Gestartete Windows-Programme (`explorer.exe` in `ExplorerFolderOpener`, `schtasks` in `WindowsBackupScheduler`) sieht CA1416 nicht. Sie liegen hinter Interfaces und fangen das Fehlen des Programms ab bzw. werden nur unter Windows erzeugt. Gekennzeichnet sind sie nicht, weil ViewModels und Tests sie ohne Prüfung anlegen.

## Quellen

- [Analyzer CA1416](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1416)
- `src/AispaStudio.Desktop/Services/SystemTextScale.cs` (Muster)
- `tests/AispaStudio.Desktop.Tests/PlatformMarkingTests.cs`, `ArchitectureScan.Platform.cs`
