# Referenzbilder der Masken (Windows-App, 1920 × 1080)

Stand 13.12.2026, erzeugt von `dev` (`dd4933cd` plus Testkorrektur für Kassenstatus und Leiste des Betriebsassistenten; 59 Bilder zuletzt neu von `dev` `0212c371` nach den Paketen M16b bis M16g2) mit Beispieldaten, 271 Bilder. Die Masken sind seit dem 13.12.2026 eingefroren ([design.md](../../design.md) Abschnitt 14). Sie zeigen jede Maske so groß, wie sie im Alltag läuft: Vollbild auf 1920 × 1080 bei 100 % Skalierung, Schrift „Normal“, helles Schema. Das Fenster misst 1920 × 1009 (ohne Taskleiste und Titelzeile). Die Dateinamen entsprechen denen in `web/src/help/images/app`.

Diese Bilder sind **nicht** die Handbuchbilder und werden von `scripts/help-images.sh` nicht angefasst.

## Fehlende Bilder

Sechs Handbuchbilder haben hier kein Gegenstück: `dokumente-per-mail-senden` (kleines eigenes Fenster), `kalender-hoverkarte-karte` (Ausschnitt), `kassa-einrichten-de` und `verwaltung-mein-tag-1100` (zeigen absichtlich das Mindestfenster), `rechnung-als-pdf` (PDF) und `seite-netz` (kein Bildtest).

## Neu erzeugen

Die View-Tests zeichnen die Fenster in 1440 × 900. Der Schalter `AISPA_SCREENSHOT_SIZE` stellt ein ganzes Fenster (ab 1200 Breite) vor dem Speichern des Bildes auf die genannte Größe; kleinere Fenster und Ausschnitte bleiben, wie sie sind. Ohne den Schalter ändert sich nichts. Für neue Bilder:

1. `AISPA_SCREENSHOT_SIZE=1920x1009` setzen. Die Testdateien bleiben unverändert.
2. `AISPA_SCREENSHOTS=<Ordner> AISPA_SCREENSHOT_SIZE=1920x1009 dotnet test --project tests/AispaStudio.Desktop.Tests -c Release -- --filter-class "*ViewTests"`. Für einzelne Masken statt der Klasse `--filter-method "*<Name>"`.
3. Die Bilder mit 1920 × 1009 hierher kopieren und mit `python scripts/help-images-shrink.py <Dateien>` verkleinern.
