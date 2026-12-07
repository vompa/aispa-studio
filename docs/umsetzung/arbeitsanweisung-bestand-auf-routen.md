# Arbeitsanweisung: Bestand der schreibenden Aufrufe auf typisierte Routen (ADR 0114, Nachtrag)

**Für:** einen Claude-Agenten im Repository `aispa-studio`, Hauptordner `/home/user/aispa-studio`
**Stand:** 07.12.2026, Analyse auf `claude/festive-faraday-rb4qxk` @ `5800cfe`. Alle Zeilennummern beziehen sich auf diesen Stand.
**Fassung:** geprüft von Gegenprobe (07.12.2026; Paket 0, Werkzeuge, Werkzeugprobe, Welle 1 und Tabelle T im Wegwerfklon nachgebaut; Änderungen in der Liste am Ende)
**Ablauf:** ein Agent, ein Branch, 21 Commits nacheinander, ein Push am Ende. Abweichend von [Arbeitsweise](../arbeitsweise.md) Abschnitt 2, 4 und 9 gibt es keinen PR, keinen Worktree und keinen Squash. Das ist eine Vorgabe des Auftraggebers.

---

## 1. Ziel

Die Windows-App ruft heute 262 schreibende Endpunkte mit einem Pfad als Text auf; danach sind es noch 42 in 19 Dateien, alle anderen nutzen eine Route aus `ApiRoutes` ([ADR 0114](../entscheidungen/0114-typisierte-routen-fuer-schreibende-aufrufe.md)). 208 Aufrufe stellt ein Werkzeug um, 12 werden von Hand umgestellt. Die Sperrklinke im Pfad-Test zählt danach je Datei mit Grund und nicht mehr mit einer einzigen Zahl.

**Erfolg ist erreicht, wenn:**

1. `git log --oneline $B..HEAD` genau die 21 Commits aus Abschnitt 5 in dieser Reihenfolge zeigt und alle gepusht sind.
2. Der Nachweis am Ende genau 42 schreibende Text-Aufrufe und 274 Aufrufe mit Route meldet, verteilt auf 19 Dateien.
3. Auf der Leitung geht bis auf eine Stelle Byte für Byte dasselbe wie vorher. Die Ausnahme ist „Standort wieder öffnen“, das keinen Rumpf `{}` mehr sendet. Belegt ist das durch den Gleichheitsnachweis in Welle 1 und die Soll-Tabelle in Welle 2.
4. Release-Build ohne Warnung, `dotnet format` sauber, Pfad-Tests grün. Die API-Suite hat keine roten Tests außer denen aus `API-Basis`, die Desktop-Tests keine Befunde nach 4.3.
5. ADR-Nachtrag, `development.md`, `arbeitsweise.md`, Statusdokument, PR-Protokoll und `handtests.md` sind nachgezogen.

## 2. Feste Vorgaben

### 2.1 Git
- Gearbeitet wird nur im Hauptordner auf `claude/festive-faraday-rb4qxk`. Kein weiterer Branch, kein Worktree. Einzige Ausnahme ist der **Prüfklon** (3.4). Er dient nur zum Testen, dort wird nie committet.
- Kein PR, kein Squash, kein Rebase, kein `reset` und kein `--amend` nach einem Commit, kein Force-Push.
- Jeder Commit aus Abschnitt 5 ist genau ein Commit, in der dort genannten Reihenfolge. Committet wird erst, wenn alle Prüfschritte des Commits grün sind.
- Commit-Text: Deutsch, Betreff wörtlich aus Abschnitt 5, im Rumpf das Warum mit den gemessenen Zahlen (Text-Aufrufe vorher und nachher, Routen-Aufrufe, `Total` des Pfad-Tests). Am Ende stehen die zwei Attributionszeilen, die deine Sitzung vorgibt (`Co-Authored-By: …` und `Claude-Session: …`, wörtlich aus deiner Systemvorgabe). Erfinde nichts Eigenes ([Arbeitsweise](../arbeitsweise.md) Abschnitt 4). Gibt die Sitzung keine Zeilen vor, schreibst du keine; dann entfällt Prüfung 7.2, und du vermerkst das im Bericht. Committet wird mit `git commit -F $L/msg-<c>.txt`.
- Gepusht wird nur einmal, am Ende (Abschnitt 7).

### 2.2 Grundstand `$B`
Ausgangspunkt ist `5800cfe`, oder ein Nachfolger davon, der nur diese Anweisung hinzufügt (`docs/umsetzung/arbeitsanweisung-bestand-auf-routen.md`). Den tatsächlichen Start-Commit nennt diese Anweisung `$B` (3.1). Ein solcher Nachfolger muss schon gepusht sein, sonst schlägt die Prüfung `origin` = `HEAD` in 3.1 an (A1). Alle Bereiche (`$B..HEAD`) und Vergleiche laufen gegen `$B`. Die Zeilennummern gelten weiter, denn unter `src/` und `tests/` unterscheiden sich `$B` und `5800cfe` nicht.

### 2.3 Tabu-Dateien
Wer eine dieser Dateien ändern müsste, bricht ab (A2):

`src/AispaStudio.Desktop/Services/Offline.cs`, `src/AispaStudio.Desktop/Services/ApiClient.cs`, `src/AispaStudio.Desktop/Services/IWorkstationApi.cs`, `src/AispaStudio.Client/IAispaApi.cs`, `src/AispaStudio.Client/HttpApiClient.cs`, `src/AispaStudio.Client/ApiRoute.cs`, `src/AispaStudio.Client/ApiRoutes.g.cs`, `tests/AispaStudio.Api.Tests/ApiRoutesTests*.cs`, `tests/AispaStudio.Api.Tests/DesktopApiPathTests.Stubs.cs`, `tests/AispaStudio.Desktop.Tests/**` (alle bestehenden Desktop-Tests, auch `StubApi.cs`), `web/**` (auch `web/openapi/aispa-api.json`), `src/AispaStudio.Contracts/**`, `src/AispaStudio.Api/**`, `scripts/**`, `Directory.*.props`, `.github/**`, `AispaStudio.slnx`, `docs/entscheidungen/README.md` und diese Anweisung.

### 2.4 Zeilennummern
Der Umschreiber zieht mehrzeilige Aufrufe auf eine Zeile. Nach Welle 1 haben sich deshalb Zeilen verschoben: `InboxViewModel.cs:817` steht zum Beispiel danach auf 816. Ab W1 findest du Stellen mit `grep -n` über ihren Inhalt, nicht über die Nummer.

## 3. Vorbereitung (kein Commit)

### 3.1 Vorspann und Ausgangslage
Die Shell-Umgebung bleibt zwischen zwei Bash-Aufrufen nicht erhalten. Setze deshalb diesen Vorspann an den Anfang **jedes** Bash-Aufrufs. `$S` ist dein Scratchpad-Verzeichnis aus der Umgebung und liegt nie im Repo.
```bash
R=/home/user/aispa-studio; S=<dein Scratchpad>; L=$S/logs; PG=/var/tmp/aispa-pg
B=$(cat $S/basis.sha 2>/dev/null)
export AISPA_TEST_POSTGRES="Host=localhost;Port=55432;Username=postgres;Password=x"
U="dotnet $S/werkzeug/umschreiber/bin/Release/net10.0/umschreiber.dll"
N="dotnet $S/werkzeug/nachweis/bin/Release/net10.0/nachweis.dll"
V="python3 $S/werkzeug/nachweis/vergleich.py"
```
Einmalig:
```bash
mkdir -p $L && cd $R
git status --porcelain                                   # leer
git branch --show-current                                # claude/festive-faraday-rb4qxk
git merge-base --is-ancestor 5800cfe HEAD && echo ok     # ok
git diff --name-only 5800cfe HEAD                        # leer oder nur docs/umsetzung/arbeitsanweisung-bestand-auf-routen.md
git fetch origin && test "$(git rev-parse origin/claude/festive-faraday-rb4qxk)" = "$(git rev-parse HEAD)" && echo gleich
git rev-parse HEAD > $S/basis.sha
```
Weicht eine Zeile ab, gilt A1.

### 3.2 PostgreSQL ohne Docker
Docker läuft in der Umgebung nicht, PostgreSQL 16 ist installiert. Das Datenverzeichnis kommt nach `/var/tmp`. Unter dem Scratchpad hat der Benutzer `postgres` kein Recht.
```bash
[ -d $PG/data ] || { install -d -o postgres -g postgres $PG && su postgres -c "/usr/lib/postgresql/16/bin/initdb -D $PG/data -A trust -U postgres > $PG/initdb.log 2>&1"; }
su postgres -c "/usr/lib/postgresql/16/bin/pg_ctl -D $PG/data status" >/dev/null || \
  su postgres -c "/usr/lib/postgresql/16/bin/pg_ctl -D $PG/data -l $PG/pg.log -o '-p 55432 -c max_connections=300 -k $PG' -w start"
```
Beim `dotnet build` erscheint „An error occurred using the connection to database 'openapi' on server 'tcp://localhost:5432'“. Die Meldung ist harmlos. Prüfen musst du nur, dass `web/openapi/aispa-api.json` unverändert bleibt (P2).

### 3.3 Werkzeuge
Alle drei Werkzeuge sind Einmalwerkzeuge. Sie liegen nur unter `$S/werkzeug` und kommen nie ins Repo. Lege sie mit den Blöcken aus **Anhang B** an, jeden Block wörtlich und mit dem Begrenzer in Anführungszeichen. Danach bauen:
```bash
cd $S/werkzeug/umschreiber && dotnet build -c Release > $L/wz-u.log 2>&1; echo $?     # 0
cd $S/werkzeug/nachweis && dotnet build -c Release > $L/wz-n.log 2>&1; echo $?         # 0
```
Das Paket `Microsoft.CodeAnalysis.CSharp` 5.0.0 kommt von nuget.org. Die Ordner liegen außerhalb des Repos, deshalb greift `Directory.Build.props` dort nicht.

| Werkzeug | Aufruf | Ausgabe |
|---|---|---|
| Umschreiber, nur zählen | `$U $R $L/inv-x.tsv` | `Schreibende Text-Aufrufe: X; Routen-Aufrufe: Y; …` |
| Umschreiber, umschreiben | `$U $R $L/inv-w<n>.tsv rewrite $S/werkzeug/commit-<n>.txt [$S/werkzeug/ausschluss.txt]` | zusätzlich `Umgeschrieben: N Aufrufe in M Dateien` und `Ausgeschlossen: K (…)`. Exitcode 3, wenn ein Ausschluss in den gelisteten Dateien keine Fundstelle hat |
| Nachweis | `$N $R $L/nw-<c>.tsv` | `Text-Aufrufe schreibend: X; Routen-Aufrufe: Y; zusammen Z; Routen gelesen 317` |
| Vergleich | `$V $L/nw-<alt>.tsv $L/nw-<neu>.tsv [$S/werkzeug/erlaubt-commit-10.tsv]` | Exitcode 0 nur bei `GLEICH (bis auf erlaubte) 0`, sonst Zeilen `- |` (nur alt) und `+ |` (nur neu) |

Der Umschreiber liest die TSV-Spalten in dieser Reihenfolge: 1 Datei, 8 Art, 11 RumpfArt, 13 Route, 14 RouteBody (P7). Er wurde an `5800cfe` gemessen. Ob deine Abschrift stimmt, prüft die Werkzeugprobe in 3.5.

### 3.4 Prüfklon für die Desktop-Tests
Im Hauptordner scheitern bei jedem Desktop-Lauf 15 bis 19 Tests (`OfflineTests`, `ConnectionReleaseTests`), in frischen Klonen nur 1 bis 2 ([PR-Protokoll](pr-protokoll.md), Abschnitt „ADR 0114“). Deshalb laufen die Desktop-Tests nur im Klon.
```bash
git clone -q $R $S/pruefklon
```
**Klon auf einen Stand bringen** (`<sha>` ist ein Commit; „mit Änderung“ heißt, der noch nicht committete Stand des Hauptordners kommt als Patch dazu):
```bash
git -C $S/pruefklon checkout -q . && git -C $S/pruefklon clean -fdq
git -C $S/pruefklon fetch -q origin
git -C $S/pruefklon checkout -q --detach <sha>
git -C $R diff HEAD | git -C $S/pruefklon apply            # nur „mit Änderung“
cd $S/pruefklon && dotnet build AispaStudio.slnx -c Release > $L/klon-build-<c>.log 2>&1; echo $?
```
**Desktop-Lauf ohne `ViewTests`** (rund 1 bis 8 Minuten, Gegenprobe: 1 min 8 s; im Hintergrund mit Log, den Exitcode aus der Datei lesen):
```bash
cd $S/pruefklon && dotnet test --project tests/AispaStudio.Desktop.Tests -c Release --no-build -- --filter-not-class "AispaStudio.Desktop.Tests.ViewTests" > $L/desktop-<c>.log 2>&1; echo $? > $L/desktop-<c>.exit
```
Starte nie einen Build oder eine Suite im Klon, während im Hauptordner eine läuft. Die Maschine hat 4 Kerne. Setze nie eine Pipe vor `echo $?`.

### 3.5 Ausgangsläufe (Pflicht, vor K1)
| Nr | Lauf | Erwartet |
|---|---|---|
| 1 | `cd $R && dotnet build AispaStudio.slnx -c Release > $L/build-0.log 2>&1; echo $?`, danach `git status --porcelain` | Exitcode 0, `0 Warning(s)`, `0 Error(s)`; Status leer |
| 1a | `dotnet format AispaStudio.slnx --verify-no-changes > $L/format-0.log 2>&1; echo $?` | Exitcode 0 |
| 2 | P3 (4.1) mit `<c>` = `0` | Exitcode 0, `Failed: 0`, `Total: 126` |
| 3 | `$N $R $L/nw-0.tsv` | `Text-Aufrufe schreibend: 262; Routen-Aufrufe: 39; zusammen 301; Routen gelesen 317`. Diese Datei ist die Basis aller Vergleiche in Welle 1 |
| 4 | `$U $R $L/inv-0.tsv` | `Schreibende Text-Aufrufe: 262; Routen-Aufrufe: 39; lesende Text-Aufrufe (inkl. StartPost): 321` |
| 5 | **Werkzeugprobe** im Prüfklon (Klon auf `$B`, ohne Änderung, ohne Build): für n = 1 bis 8 `$U $S/pruefklon $L/probe-$n.tsv rewrite $S/werkzeug/commit-$n.txt $S/werkzeug/ausschluss.txt`, dann für n = 9 und 10 dasselbe ohne Ausschlussdatei, dann `$N $S/pruefklon $L/probe-nw.tsv` und `$V $L/nw-0.tsv $L/probe-nw.tsv` | „Umgeschrieben“ je n: 36/12, 50/18, 20/7, 19/11, 29/8, 19/9, 19/9, 10/5, 5/1, 1/1 (Aufrufe/Dateien). Bei 1 bis 8 jeweils `Ausgeschlossen: 6 (…)`, bei 9 und 10 `Ausgeschlossen: 0 ()`. Nachweis `54; … 247; zusammen 301`. Vergleich `GLEICH (bis auf erlaubte) 0`. Danach den Klon zurücksetzen (`checkout -q . && clean -fdq`) |
| 6 | Volle API-Suite auf `$B` gegen PostgreSQL 16, siehe unten | Die roten Tests sind die Menge `API-Basis`. Sie gelten als Umgebung und zählen später nicht |
| 7 | Prüfklon auf `$B` bauen, ein Desktop-Lauf | Die roten Tests sind die Menge `Desktop-Basis`, erwartet 1 bis 2; die Namen wechseln von Lauf zu Lauf (bisher `StartupWaitTests`, `StartChoiceTests`; in der Gegenprobe `SettingsTransactionTests` und `SessionBoundaryTests`, beide einzeln zweimal grün). Weicht nur der Name ab, ist das kein Abbruch |

Volle API-Suite (je Gruppe 12 bis 16 Minuten, im Hintergrund):
```bash
cd $R && mkdir -p .test-logs && mkdir .test-logs/full-suite.lock || { echo "Sperre belegt, warten"; exit 1; }
scripts/api-tests.sh 0 > $L/api0-<c>.log 2>&1; echo $? > $L/api0-<c>.exit
scripts/api-tests.sh 1 > $L/api1-<c>.log 2>&1; echo $? > $L/api1-<c>.exit
rmdir .test-logs/full-suite.lock
```
Stimmt in Nr. 1 bis 5 ein Exitcode oder eine Zahl nicht: Abbruch A1. Bei Nr. 5 liegt der Fehler fast immer in der Abschrift der Werkzeuge. Vergleiche dann die Abschrift mit Anhang B. Ändere nie die Werkzeuge, um eine Zahl zu treffen.

## 4. Prüfschritte

### 4.1 Je Commit, vor dem Commit
| Nr | Schritt | Gilt für | Erwartet |
|---|---|---|---|
| P1 | `cd $R && dotnet build AispaStudio.slnx -c Release > $L/build-<c>.log 2>&1; echo $?` | alle außer K1 | Exitcode 0, `0 Warning(s)`, `0 Error(s)` |
| P2 | `git status --porcelain`; `git diff --name-only` | alle | nur die Dateien des Commits aus Abschnitt 5; `git diff --exit-code -- web/ src/AispaStudio.Client/ApiRoutes.g.cs` ist 0 |
| P3 | Pfad-Test, Befehl unten | alle außer K1 | Exitcode 0, in der Zeile `Total:` steht `Failed: 0`; `Total` notieren |
| P4 | `dotnet format AispaStudio.slnx --verify-no-changes > $L/format-<c>.log 2>&1; echo $?` | alle außer K1 | Exitcode 0 |
| P5 | `$N $R $L/nw-<c>.tsv` | alle außer K1 | Text und Route laut Tabelle 5 |
| P6 | Welle 1 und K2 bis K4: `$V $L/nw-0.tsv $L/nw-<c>.tsv` (in W10 zusätzlich `$S/werkzeug/erlaubt-commit-10.tsv`). Ab T: gegen den Nachweis des vorigen Commits | K2 bis W10, T, A | `GLEICH (bis auf erlaubte) 0`, Exitcode 0. In W10 genau eine Zeile `erlaubt | … LocationsViewModel.cs | ReopenAsync | POST | api/locations/{}/reopen | id | new { }` |
| P6' | Welle 2: `$V $L/nw-<vorher>.tsv $L/nw-<c>.tsv`. Exitcode 1 ist hier **erwartet** | Z1 bis Z5 | Zahl der `-`/`+`-Zeilen genau laut 5.5. Jede `+`-Zeile trifft eine Soll-Zeile aus 5.5 in HTTP, Schablone und Löchern. Jede `-`-Zeile ist ein Text-Aufruf der Datei des Commits. Zusätzlich `git diff`: Jeder Rumpf-Ausdruck steht nachher Zeichen für Zeichen gleich da (5.5, Regel 1) |
| P7 | `null`-Rümpfe, Befehl unten | W1 bis W8 | Spalte null der Tabelle 5 |
| P8 | Prüfklon auf `HEAD` **mit Änderung** bauen, Desktop-Lauf (3.4), Bewertung nach 4.3 | W1 bis W10, Z1 bis Z5 | keine Befunde |

Reihenfolge: P1, P2, P3, P5, P6/P6', P7, P4, P8, dann der Commit. Fällt ein Schritt durch, setzt du den Stand mit `git restore --staged --worktree .` zurück und wendest Abschnitt 6 an.

**P3, Pfad-Test** (zwei Klassen, rund 35 Sekunden; nach P1, denn er nutzt die gebaute Datei):
```bash
cd $R && tests/AispaStudio.Api.Tests/bin/Release/net10.0/AispaStudio.Api.Tests \
  -class AispaStudio.Api.Tests.DesktopApiPathTests -class AispaStudio.Api.Tests.ApiRoutesTests \
  > $L/pfad-<c>.log 2>&1; echo $? > $L/pfad-<c>.exit
```
P3 braucht das laufende PostgreSQL aus 3.2 und `AISPA_TEST_POSTGRES` aus dem Vorspann. Fehlt eins davon, scheitern 28 von 126 Tests mit einem Stapel aus `Docker.DotNet` (gemessen). Das ist kein Abbruch: Block 3.2 erneut ausführen (er ist wiederholbar, auch nach einem Neustart der Umgebung) und P3 wiederholen.

**P7, `null`-Rümpfe auf `NoBody`-Routen** (aus der TSV, die der Umschreiber vor dem Umschreiben schreibt):
```bash
grep -v '^#' $S/werkzeug/commit-<n>.txt > $L/liste.txt
awk -F'\t' 'NR==FNR{f[$1]=1;next} ($1 in f) && $8=="Literal" && $13!~/:/ && $13!="KEINE-ROUTE" && $11=="null" && $14=="NoBody"' $L/liste.txt $L/inv-w<n>.tsv | wc -l
```

### 4.2 Je Paket
- Nach K4: volle API-Suite (3.5) mit `<c>` = `k4`. Rot dürfen nur Tests aus `API-Basis` sein.
- Nach W10: `git diff --name-only <sha K4>..HEAD` enthält nur Dateien unter `src/AispaStudio.Desktop/ViewModels/`, dazu `src/AispaStudio.Desktop/Services/TerminalAgent.cs` und `tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs`.
- Nach A: volle API-Suite mit `<c>` = `a`, ein Desktop-Lauf im Prüfklon auf `HEAD` und einmal `ViewTests` (4.4).

### 4.3 Rote Desktop-Tests
1. Die roten Tests aus `$L/desktop-<c>.log` lesen (Zeilen `failed …`).
2. Steht ein Test in `Desktop-Basis`, zählt er nicht.
3. Sonst lässt du seine Klasse im Prüfklon zweimal einzeln laufen: `dotnet test --project tests/AispaStudio.Desktop.Tests -c Release --no-build -- --filter-class "<Namensraum.Klasse>"`.
   - Ist sie auch nur einmal einzeln rot, ist das ein **Befund**: Abbruch A4.
   - Ist sie beide Male grün und gilt mindestens eines davon, ist das **Rauschen** und wird notiert: Der Stapel enthält `VerifyAccess`. Oder die Klasse ist `OfflineTests`, `ConnectionReleaseTests`, `StartupWaitTests`, `StartChoiceTests`, `SettingsTransactionTests` oder `SessionBoundaryTests`. Oder der Test ist `PosTests.Rechnung_Belegwechsel_mit_getippten_Eingaben_fragt_nach_und_bleibt_bei_Weiter_bearbeiten_beim_Beleg`.
   - Ist sie beide Male grün und gilt keins davon, ist das ein **leichter Befund**. Notieren und weiterarbeiten. Mehr als 3 leichte Befunde in einer Welle (verschiedene Tests; derselbe Test in mehreren Läufen zählt einmal): Abbruch A4.
4. Fällt in W1 ein Test aus `PosTests`, lässt du die Klasse 5-mal einzeln laufen. Sind alle Läufe grün, ist es Rauschen. Ist einer rot: Abbruch A4.

### 4.4 `ViewTests` und was nicht prüfbar ist
Nach A läuft `ViewTests` einmal im Prüfklon auf `HEAD`, im Hintergrund, mit einer Grenze von 60 Minuten:
`cd $S/pruefklon && timeout 3600 dotnet test --project tests/AispaStudio.Desktop.Tests -c Release --no-build -- --filter-class "AispaStudio.Desktop.Tests.ViewTests" > $L/viewtests.log 2>&1; echo $? > $L/viewtests.exit`.
Jeden roten Test prüfst du im Klon auf `$B` mit `--filter-method "<voller Name>"` nach. Ist er nur auf dem Branch rot: A4. Läuft die Klasse unter Linux gar nicht (Absturz oder Grenze erreicht), gilt sie als „nicht prüfbar“. Das ist kein Abbruch.

Nicht prüfbar sind in dieser Umgebung die Windows-Jobs der CI (`desktop` mit `dotnet publish` und `LocalServerPackageTests`, `desktop-views` über `pwsh`), `avalonia-lint` (ohne externen Checkout; die Änderungen berühren keine AXAML-Datei) und die API-Tests gegen PostgreSQL 17. Die CI läuft nicht, weil es keinen PR gibt. Starte keinen `workflow_dispatch`.

## 5. Commits

### 5.1 Übersicht

**Text** = schreibende Text-Aufrufe, **Route** = Aufrufe mit Route, beide aus P5. **Umg.** = Ausgabe „Umgeschrieben“ (Aufrufe/Dateien). **null** = Ergebnis von P7.

| Nr | Betreff | Dateien | Umg. | Text | Route | null |
|---|---|---|---|---:|---:|---:|
| K1 | ADR 0114: Nachtrag zum Bestand der schreibenden Aufrufe | `docs/entscheidungen/0114-typisierte-routen-fuer-schreibende-aufrufe.md` | | 262 | 39 | |
| K2 | Pfad-Test: Schwellen zählen Routen mit und nur lesende zusammengesetzte Pfade | `tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs` | | 262 | 39 | |
| K3 | Pfad-Test: Route auf eine Operation mit Query ist ein Fehler | `DesktopApiPathTests.cs`, `DesktopApiPathTests.Sources.cs`, `docs/development.md` | | 262 | 39 | |
| K4 | Pfad-Test: Schreibaufrufe mit Pfad zählen bei jedem Empfänger | `DesktopApiPathTests.Sources.cs`, `DesktopApiPathTests.cs` | | 262 | 39 | |
| W1 | Kassa: schreibende Aufrufe über Routen | `commit-1.txt` + `DesktopApiPathTests.cs` | 36/12 | 226 | 75 | 7 |
| W2 | Stammdaten: schreibende Aufrufe über Routen | `commit-2.txt` + Test | 50/18 | 176 | 125 | 8 |
| W3 | Lager: schreibende Aufrufe über Routen | `commit-3.txt` + Test | 20/7 | 156 | 145 | 8 |
| W4 | Kunden: schreibende Aufrufe über Routen | `commit-4.txt` + Test | 19/11 | 137 | 164 | 2 |
| W5 | Terminannahme: schreibende Aufrufe über Routen | `commit-5.txt` + Test | 29/8 | 108 | 193 | 8 |
| W6 | Termin-Nachzug und Tagesbetrieb: schreibende Aufrufe über Routen | `commit-6.txt` + Test | 19/9 | 89 | 212 | 1 |
| W7 | Team und Personal: schreibende Aufrufe über Routen | `commit-7.txt` + Test | 19/9 | 70 | 231 | 0 |
| W8 | System und Berichte: schreibende Aufrufe über Routen | `commit-8.txt` + Test | 10/5 | 60 | 241 | 3 |
| W9 | Behandlungsmaske: Teil-Listen über Routen speichern | `TreatmentEditorViewModel.cs` + Test | 5/1 | 55 | 246 | |
| W10 | Standort wieder öffnen ohne leeren Rumpf | `LocationsViewModel.cs` + Test | 1/1 | 54 | 247 | |
| T | Sperrklinke je Datei mit Grund statt einer Zahl | `DesktopApiPathTests.cs`, `docs/development.md`, `docs/arbeitsweise.md` | | 54 | 247 | |
| Z1 | Abwesenheiten und Schließzeit-Nachrichten: Aktion als zwei Routen | `AbsenceRequestsViewModel.cs`, `ClosuresViewModel.cs`, `DesktopApiPathTests.cs` | | 52 | 251 | |
| Z2 | Tagesplan: Häkchen über Routen speichern | `DayPlanReportViewModel.cs`, `DesktopApiPathTests.cs` | | 51 | 253 | |
| Z3 | Wer darf was: Eintragen und Entfernen über Routen | `RightsTableViewModel.cs`, `DesktopApiPathTests.cs` | | 49 | 257 | |
| Z4 | Zuständigkeiten und Zertifikate über Routen | `PersonDutiesViewModel.cs`, `DesktopApiPathTests.cs` | | 45 | 265 | |
| Z5 | Hinweise, Sonderregeln und Vollmachten über Routen | `PersonRegulationsViewModel.cs`, `DesktopApiPathTests.cs` | | 42 | 274 | |
| A | Abschluss Bestand ADR 0114: Untergrenze Routen, Doku | `DesktopApiPathTests.cs`, `docs/development.md`, `docs/stand-und-offene-punkte.md`, `docs/umsetzung/pr-protokoll.md`, `docs/umsetzung/handtests.md`, ADR 0114 | | 42 | 274 | |

Mit „Test“ und `DesktopApiPathTests.cs` ist immer `tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs` gemeint. Die ViewModels liegen unter `src/AispaStudio.Desktop/ViewModels/`, `TerminalAgent.cs` (W1) unter `src/AispaStudio.Desktop/Services/`. Die Dateilisten `commit-1.txt` bis `commit-10.txt` stehen in Anhang B.

### 5.2 Paket 0 (K1 bis K4): keine Datei unter `src/`

**K1: ADR-Nachtrag.** Füge den Text aus Anhang A wörtlich als letzten Spiegelstrich von „## Folgen und Stand“ ein, direkt vor „## Quellen“. Kopf und Status des ADR bleiben, ebenso `docs/entscheidungen/README.md`. Es entsteht kein neuer ADR. Das Datum bleibt 07.12.2026, der Tag der Entscheidung. Prüfung: nur P2.

**K2: Schwellen.**
- `DesktopApiPathTests.cs:147`: `report.CheckedCalls > 500` wird `report.CheckedCalls + report.RouteCalls > 500`. Die Meldung nennt die Summe: `$"Nur {report.CheckedCalls + report.RouteCalls} Aufrufe geprüft; …"`.
- `:271`: `else if (call.Composed)` wird `else if (call.Composed && Methods[call.Name] == "get")`, darüber der Kommentar `// zählt nur lesende, damit das Umstellen schreibender Aufrufe die Schwelle nicht berührt`.
- `:149`: `>= 95` wird `>= 48`. Die Meldung lautet `"Nur {report.ResolvedComposed} zusammengesetzte lesende Pfade aufgelöst; erwartet mindestens 48"`.
- **Messläufe, nicht committen:** (a) Setze `> 500` vorübergehend auf `> 9999`, dann P1 und P3. Die Meldung muss „Nur 613 Aufrufe geprüft“ zeigen. (b) Setze den Wert auf 500 zurück und `>= 48` vorübergehend auf `>= 999`, dann P1 und P3. Die Meldung muss „Nur 51 …“ zeigen. Danach 48 zurück. `git diff` zeigt am Ende nur die drei Änderungen oben. Zeigt ein Messlauf eine andere Zahl: A1.
- P3: `Total` 126.

**K3: Route auf eine Operation mit Query.**
- In `Sources` (`DesktopApiPathTests.Sources.cs`) kommt eine Methode `ApiRoutesOf()` dazu (Rückgabe `Dictionary<string, (string Method, string Path)>`). Der Name `Routes()` ist vergeben: `Sources.Routes()` liest in `DesktopApiPathTests.Stubs.cs` (Tabu-Datei) die Stub-Routen, ein zweites `Routes()` ergibt CS0111. Sie sucht in allen Bäumen die Klasse `ApiRoutes` und liest je Methode einer geschachtelten Klasse den Schlüssel `Gruppe.Methode`. Aus `new(HttpMethod.X, "…")` bzw. `$"…"` liest sie die HTTP-Methode (klein geschrieben) und den Pfad. Ist das Literal interpoliert, wird der Pfad mit dem vorhandenen `Template(…)` gebildet (gleiches Lochzeichen).
- In `CheckCalls`, Zweig `call.IsRoute` (`DesktopApiPathTests.cs:242`): Lies aus `call.Argument` den Schlüssel `Gruppe.Methode`. Ein Präfix `AispaStudio.Client.` und `ApiRoutes.` fallen weg, ebenso der Klammerteil. Ist der Schlüssel unbekannt, ist das kein Fehler, der Aufruf bleibt nur unzugeordnet. Ist er bekannt, wird die Operation mit `operations.Where(o => Strict(o.Segments, Segments(pfad)) && o.Methods.ContainsKey(methode))` gesucht; passen mehrere, gilt die mit den wenigsten Pfadparametern (`.OrderBy(o => o.Segments.Count(s => s.Contains('{'))).FirstOrDefault()`, wie im Text-Zweig darunter). Die Routen liest `CheckCalls` einmal vorab mit `sources.ApiRoutesOf()`. Wird sie gefunden, zählt `mappedRoutes++`. Hat sie `Query.Count > 0`, gibt es diese Meldung: `$"{where}: Route {schlüssel} trifft {METHODE} {Shown(pfad)}, eine Operation mit Query-Parametern ({Listed(op.Query)}); die Route sendet keine Query. Text-Aufruf mit Query verwenden (ADR 0114, Nachtrag Punkt 2)"`. `routeCalls++` und `continue` bleiben.
- `CallReport` bekommt das Feld `MappedRoutes`. In `Jeder_Aufruf_der_Windows_App_trifft_Pfad_und_Methode` kommt dazu: `Assert.True(report.RouteCalls == report.MappedRoutes, "Route keiner Operation zugeordnet; liest der Test ApiRoutes.g.cs?")`.
- Kommentar `:244` wird zu `// Pfad und Typen der Route prüft ApiRoutesTests; hier nur, dass die Operation keine Query hat (ADR 0114, Nachtrag Punkt 2).`
- Gegenproben (neue Theorie bzw. Fakten). `SmallDocument` und die vier Fälle von `Nimmt_Aufrufe_mit_Route_als_geprueft_und_zaehlt_sie` bleiben unverändert und grün.
  1. Eigenes Mini-Dokument `QueryDocument` mit `/api/v1/things`: `delete` mit dem Query-Parameter `force`, `post` ohne. Dazu eigene `Sources` aus zwei Dateien. Die erste ist `ApiRoutes.g.cs` mit `public static class ApiRoutes { public static class Things { public static ApiRoute<NoBody, object> Reset() => new(HttpMethod.Delete, "api/things"); public static ApiRoute<ThingInput, object> Create() => new(HttpMethod.Post, "api/things"); } }`, die zweite `A.cs` mit dem Aufruf. Erwartet: `_api.SendAsync(ApiRoutes.Things.Reset())` ergibt genau ein Problem mit „Query“. `_api.SendAsync(ApiRoutes.Things.Create(), body)` ergibt kein Problem und `MappedRoutes == 1`. `_api.SendAsync(ApiRoutes.Other.X())` ergibt kein Problem, `RouteCalls == 1` und `MappedRoutes == 0`.
  2. Am echten Dokument: `Sources` aus der echten `src/AispaStudio.Client/ApiRoutes.g.cs` (über `RepositoryRoot()`) und `A.cs` mit `_api.SendAsync(ApiRoutes.Accounting.ResetAccountingSettings())`, geprüft gegen `App.Value.Operations`. Erwartet ist genau ein Problem, das „Query“ enthält.
- `docs/development.md:112`: Nach „nie einen Pfad als Text“ fügst du ein: „, außer bei Operationen mit Query-Parametern: Die Route kennt keine Query, deshalb meldet der Pfad-Test einen Aufruf mit Route auf eine solche Operation als Fehler; diese Aufrufe bleiben Text (ADR 0114, Nachtrag Punkt 2)“. Sonst bleibt der Satz gleich.
- Erwartet: P3 grün (im Nachbau `Total` 130: vier neue Testfälle, drei `InlineData` und ein Fakt). Am heutigen Stand meldet die Regel 0 Aufrufe, alle 39 Routen sind zugeordnet (nachgebaut). Gemessen am Dokument: Keine der Routen, die nach W10 und Z5 genutzt werden, trifft eine der 7 Operationen der Team-API mit Query. Die Regel bleibt also bis zum Ende ohne Meldung. Meldet sie in einem späteren Commit doch etwas, ist das A5.

**K4: Schreibaufrufe bei jedem Empfänger.**
- `Sources.ApiMethod` (`DesktopApiPathTests.Sources.cs:156-176`): Passt der Empfänger nicht auf die heutige Regel (Name `api` ohne `_`, Groß- und Kleinschreibung egal), zählt der Aufruf trotzdem. Dafür müssen alle drei Bedingungen gelten:
  - (a) Der Name steht in `TextWriteCalls` oder ist `SendAsync` bzw. `SendFileAsync`. `StartPost` gehört nicht dazu.
  - (b) Der Empfänger ist ein beliebiger Ausdruck außer `this` und `base`. Damit sind `x.`, `x!.`, Aufrufergebnisse und `x?.` erfasst. `x?.` ist eine `ConditionalAccessExpression` mit `MemberBindingExpression` und braucht einen eigenen `case`.
  - (c) Das erste Argument ist ein Literal oder eine interpolierte Zeichenkette, deren Text mit `api/` oder `/api/` beginnt, oder ein Ausdruck `ApiRoutes.…` (`IsRoute`).
  
  Hilfsmethoden, die über `this` oder ohne Empfänger aufgerufen werden, bleiben unberührt, sonst würden sie doppelt gezählt.
- Neue `InlineData` in `Zaehlt_schreibende_Aufrufe_mit_Pfad_als_Text`: `client.PostAsync<object>(\"api/items\", null)` → 1; `_api!.DeleteAsync<object>($\"api/items/{id}\")` → 1; `_context.Api?.PutAsync<X>(\"api/items\", b)` → 1; `client.PostAsync<X>(path, b)` → 0; `this.DeleteAsync(\"api/items\")` → 0.
- Erwartet: Text 262, Route 39, P3 grün (im Nachbau `Total` 135; die Sperrklinke bleibt bei 262, die neue Regel findet am heutigen Stand keinen weiteren Aufruf). Danach kommt die volle API-Suite (4.2).

### 5.3 Welle 1 (W1 bis W10): mechanisch

**W1 bis W8**, je Commit `n`:
```bash
cd $R && $U $R $L/inv-w$n.tsv rewrite $S/werkzeug/commit-$n.txt $S/werkzeug/ausschluss.txt; echo $?
sed -i "s/private const int WritingTextCalls = [0-9]*;/private const int WritingTextCalls = <Text>;/" tests/AispaStudio.Api.Tests/DesktopApiPathTests.cs
```
Die Ausgabe muss genau `Umgeschrieben: <Umg.>` laut Tabelle 5.1 und `Ausgeschlossen: 6 (…TreatmentEditorViewModel.cs:665, …:676, …:687, …:698, …:709, …LocationsViewModel.cs:464)` zeigen, Exitcode 0. Die Ausschlussdatei wirkt nur in W2, wo die Dateien gelistet sind. Gemeldet wird sie trotzdem in jedem Lauf. Danach folgen P1 bis P8. In W1 bis W8 ist jeder Compilerfehler ein Abbruch (A3). Von Hand wird nichts verbessert.

Was der Umschreiber tut (zur Kontrolle des Diffs, nicht zum Nachbauen):
- Er stellt nur Literale `"api/…"` und `$"api/…"` ohne `?` um, die genau eine Route mit gleicher HTTP-Methode treffen. Aktionslöcher (ein Loch auf einem festen Segment, darunter `InboxViewModel.cs:817`, `AbsenceRequestsViewModel.cs:173`, `ClosuresViewModel.cs:431`), Query-Literale und zusammengesetzte Pfade bleiben stehen.
- Aus `X.PostAsync<T>($"api/a/{id}/b", body, …)` wird `X.SendAsync(ApiRoutes.Gruppe.Name(id), body, …)`, aus `PostFileAsync` wird `SendFileAsync`. Die Löcher kommen in der Reihenfolge des Pfads. Diese Reihenfolge ist bei allen 317 Routen gleich der Parameterreihenfolge.
- Bei einer Route mit `NoBody` fällt nur ein Rumpf weg, der das Literal `null` ist.
- Er fügt kein `using`, kein `!`, keinen Cast und keinen Wächter ein.

**W9, Behandlungsmaske:** `$U $R $L/inv-w9.tsv rewrite $S/werkzeug/commit-9.txt` ohne Ausschlussdatei ergibt `Umgeschrieben: 5 Aufrufe in 1 Dateien`. Danach änderst du von Hand genau diese fünf Stellen in `TreatmentEditorViewModel.cs` (vorher Zeilen 671, 682, 693, 704, 715):
- `ApplyLists(rules, null, null, null)` → `ApplyLists([.. rules], null, null, null)`
- `ApplyLists(null, steps, null, null)` → `ApplyLists(null, [.. steps], null, null)`
- `ApplyLists(null, null, lines, null)` → `ApplyLists(null, null, [.. lines], null)`
- `ApplyLists(null, null, null, extras)` → `ApplyLists(null, null, null, [.. extras])`
- `ApplyRecommended(recommended)` → `ApplyRecommended([.. recommended])`, nur an dieser einen Stelle in `SaveListsAsync`

Grund: Die Routen liefern `IReadOnlyList`, die beiden Methoden erwarten `List`. Signaturen und Felder bleiben unverändert (`:93-97`, `:887`, `:922`). Braucht der Build mehr als diese fünf Änderungen: A3.

**W10, Standort wieder öffnen:** `$U $R $L/inv-w10.tsv rewrite $S/werkzeug/commit-10.txt` ohne Ausschlussdatei ergibt `SendAsync(ApiRoutes.Locations.ReopenLocation(id), new { })`. Von Hand streichst du `, new { }`. Das ist die einzige Stelle, an der sich die Bytes auf der Leitung ändern: Statt `{}` wird kein Rumpf mehr gesendet. Der Endpunkt hat keinen Rumpfparameter (`src/AispaStudio.Api/Scheduling/LocationClosing.cs:50-51`), und die API-Tests senden schon heute ohne Rumpf (`tests/AispaStudio.Api.Tests/LocationClosingTests.cs:49`, `:136`). Schreibe das in den Rumpf des Commits. P6 läuft mit `erlaubt-commit-10.tsv`.

### 5.4 T: Sperrklinke je Datei
- In `DesktopApiPathTests.cs` werden `private const int WritingTextCalls` und der Inhalt des Fakts `Schreibende_Aufrufe_mit_Pfad_als_Text_werden_nicht_mehr` ersetzt. An ihre Stelle treten `private static readonly Dictionary<string, (int Count, string Reason)> TextWritesPerFile = new(StringComparer.Ordinal)` (Schlüssel ist der relative Pfad mit `/` wie `ApiCall.File`) und eine Prüffunktion `TextWriteProblems(Sources sources, IReadOnlyDictionary<string, (int Count, string Reason)> allowed)`, die `List<string>` liefert. Sie meldet je Datei:
  - mehr als erlaubt: `"{datei}: {n} schreibende Aufrufe mit Pfad als Text, erlaubt {m}: {datei}:{zeile}, …; neue schreibende Aufrufe nutzen eine Route aus ApiRoutes, außer bei einer Operation mit Query (ADR 0114, Nachtrag Punkt 2)"`;
  - weniger als erlaubt: `"{datei}: nur noch {n} schreibende Aufrufe mit Pfad als Text; Eintrag in TextWritesPerFile auf {n} senken"`, bei 0 `"…; Eintrag aus TextWritesPerFile entfernen"`;
  - eine Datei außerhalb der Tabelle hat 0 erlaubt.
- Der Fakt behält seinen Namen, weil der ADR ihn wörtlich nennt. Er verlangt jetzt `Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems))` mit `problems = TextWriteProblems(App.Value.Sources, TextWritesPerFile)`. `TextWrites()` und die Theorie `Zaehlt_schreibende_Aufrufe_mit_Pfad_als_Text` bleiben.
- Gegenproben als Theorie mit kleinen `Sources` (Datei `A.cs`): über dem Soll gibt es eine Meldung mit `A.cs:1`, unter dem Soll eine mit „senken“, bei Gleichstand keine Meldung, und eine Datei, die nicht in der Tabelle steht und 1 Aufruf hat, ergibt eine Meldung.
- `MinimumRouteCalls` wird 247.
- Einträge (54 in 24 Dateien, Gründe wörtlich; Schlüssel `src/AispaStudio.Desktop/` + Spalte 1):

| Pfad unter `src/AispaStudio.Desktop/` | Zahl | Grund |
|---|---:|---|
| `ViewModels/RegisterFiscalViewModel.cs` | 6 | 2 Query über suffix (bleibt); 4 auf geschützten Pfaden, nicht ohne Anlass |
| `ViewModels/PersonDutiesViewModel.cs` | 4 | Hilfsmethoden mit Pfad als Parameter (Welle 2) |
| `ViewModels/AppointmentViewModel.Anamnesis.cs` | 3 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/ClosuresViewModel.cs` | 3 | 2 Präfix-Pfad, einfach, bei Gelegenheit; 1 Aktion im Pfad (Welle 2) |
| `ViewModels/PersonHrFileViewModel.cs` | 3 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/PersonRegulationsViewModel.cs` | 3 | Hilfsmethoden mit Pfad als Parameter (Welle 2) |
| `ViewModels/StoragePlacesViewModel.cs` | 3 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/AccountingViewModel.cs` | 2 | Query (bleibt) |
| `Services/ApiClient.cs` | 2 | Weiterreichung beim Vormerken (bleibt) |
| `ViewModels/AppointmentViewModel.CardGuarantee.cs` | 2 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/AppointmentViewModel.Consent.cs` | 2 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/CalendarViewModel.Closures.cs` | 2 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/DocumentActionsViewModel.cs` | 2 | Pfad aus DocumentSource.PrintedPath (bleibt); Query im SendPath (bleibt) |
| `ViewModels/DutyOverviewViewModel.cs` | 2 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/InboxViewModel.cs` | 2 | Guid? im Pfad, nur über CanExecute geprüft (bleibt, Nachtrag Punkt 4); Query (bleibt) |
| `ViewModels/RightsTableViewModel.cs` | 2 | Hilfsmethoden mit Pfad als Parameter (Welle 2) |
| `ViewModels/RosterDayEditorViewModel.cs` | 2 | 1 Präfix-Pfad, einfach, bei Gelegenheit; 1 Query (bleibt) |
| `ViewModels/ScanReviewDialogViewModel.cs` | 2 | braucht customerId im Konstruktor, nicht ohne Anlass |
| `ViewModels/TimeDayEditorViewModel.cs` | 2 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/AbsenceRequestsViewModel.cs` | 1 | Aktion im Pfad (Welle 2) |
| `ViewModels/DayPlanReportViewModel.cs` | 1 | Hilfsmethode mit Pfad als Parameter (Welle 2) |
| `ViewModels/InsightThresholdsViewModel.cs` | 1 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/ManagementAnalysisViewModel.cs` | 1 | Präfix-Pfad, einfach, bei Gelegenheit |
| `ViewModels/StockSuppliersViewModel.cs` | 1 | Präfix-Pfad, einfach, bei Gelegenheit |

- `docs/development.md:112`: „ein Test zählt die verbliebenen Text-Aufrufe, die Zahl darf nur sinken“ wird zu „ein Test zählt die verbliebenen Text-Aufrufe je Datei (Tabelle mit Grund in `DesktopApiPathTests`); jede Zahl darf nur sinken, eine neue oder höhere Zahl braucht eine Entscheidung des Auftraggebers, außer bei einer Operation mit Query (ADR 0114, Nachtrag)“.
- `docs/arbeitsweise.md:91`: „zählt die Text-Aufrufe und lässt die Zahl nur sinken“ wird zu „zählt die Text-Aufrufe je Datei und lässt jede Zahl nur sinken“.
- Erwartet: P3 grün, P5 54/247, P6 gegen `nw-w10` gleich.

### 5.5 Welle 2 (Z1 bis Z5): von Hand

**Regeln (fest):**
1. **Der Rumpf bleibt unverändert:** Sein Ausdruck bleibt Zeichen für Zeichen gleich. Er darf in eine lokale Variable `input` wandern, wenn sie im selben Ablauf vor dem Senden gebildet wird und in beiden Delegaten (Anlegen und Ändern) dieselbe Variable ist. Er darf auch in den Sende-Delegaten wandern. Nicht erlaubt sind eine neue Bedingung, ein neuer Cast, ein neuer Wächter, ein neues `return` und jedes neue `!` außer `h.EntryId!.Value` in Z3.
2. Der Sende-Delegat steht im Aufrufer: `() => _context.Api.SendAsync(ApiRoutes.…(…), body)`. Die Hilfsmethode bekommt `Func<Task<ApiResult<TDto>>>`. Für Anlegen und Ändern bekommt sie `Func<Guid, Task<ApiResult<TDto>>> update, Func<Task<ApiResult<TDto>>> create`, der Lambda-Parameter heißt `id`.
3. Pfadtexte, die auch lesende Aufrufe brauchen (`_dutiesPath`, `_certificatesPath`, `scanPath`, `_basePath`), bleiben unverändert stehen.
4. Die Gruppe jeder Route liest du in `src/AispaStudio.Client/ApiRoutes.g.cs` nach. Über jeder Route steht `/// <summary>POST /api/v1/…</summary>`.
5. Es werden keine neuen Tests geschrieben. Welche Aufrufer kein bestehender Desktop-Test abdeckt, steht in der Spalte „Stub“. Für sie ist die Soll-Tabelle die Prüfung (P6'), und sie gehören ins PR-Protokoll unter „Nicht geprüft“.
6. In jedem Z-Commit sinkt oder verschwindet der Tabelleneintrag der Datei in `TextWritesPerFile`, so wie unten angegeben.
7. Braucht ein Commit etwas außerhalb dieser Regeln, setzt du ihn mit `git restore --staged --worktree .` zurück und brichst ab (A6). Lass nichts aus, um weiterzumachen, denn der Nachtrag (K1) nennt die Endzahlen fest.

**Soll.** Jede Zeile ergibt im Nachweis genau eine `+`-Zeile `SendAsync` mit dieser HTTP-Methode, Schablone und diesen Löchern. Die Zeilennummern beziehen sich auf `5800cfe`; nach Welle 1 suchst du die Stellen mit `grep -n`.

| Commit | Aufrufer | Route | HTTP und Schablone | Löcher | Stub |
|---|---|---|---|---|---|
| Z1 | `AbsenceRequestsViewModel` `DecideAsync` (genehmigen) | `AbsenceRequests.ApproveAbsenceRequest` | POST `api/absence-requests/{}/approve` | `row.Request.Id` | ja |
| Z1 | dito (ablehnen) | `AbsenceRequests.RejectAbsenceRequest` | POST `api/absence-requests/{}/reject` | `row.Request.Id` | ja |
| Z1 | `ClosuresViewModel` `ChangeNoticeAsync` (jetzt senden) | `Locations.SendClosureNoticeNow` | POST `api/locations/{}/closures/{}/notices/{}/send-now` | `locationId \| closure.Id \| row.Notice.Id` | ja |
| Z1 | dito (nicht senden) | `Locations.WithdrawClosureNotice` | POST `…/notices/{}/cancel` | dito | ja |
| Z2 | `DayPlanReportViewModel:387` | `Reports.CheckPreparationStep` | PUT `api/reports/appointments/{}/preparation/{}` | `AppointmentId \| row.Id` | ja |
| Z2 | `:389` | `Reports.CheckEquipmentPrepared` | PUT `api/reports/appointments/{}/equipment-prepared` | `AppointmentId` | ja |
| Z3 | `RightsTableViewModel:200` | `Employees.DeleteStaffPower` | DELETE `api/employees/{}/regulations/powers/{}` | `h.EmployeeId \| h.EntryId!.Value` | ja |
| Z3 | `:202` | `Employees.CreateStaffPower` | POST `api/employees/{}/regulations/powers` | `e.Id` | ja |
| Z3 | `:215` | `Employees.DeleteStaffDuty` | DELETE `api/employees/{}/duties/{}` | `h.EmployeeId \| h.DutyId` | ja |
| Z3 | `:217` | `Employees.CreateStaffDuty` | POST `api/employees/{}/duties` | `e.Id` | ja |
| Z4 | `PersonDutiesViewModel:442` Ändern / Anlegen | `Employees.UpdateStaffDuty` / `CreateStaffDuty` | PUT `api/employees/{}/duties/{}` / POST `api/employees/{}/duties` | `_employeeId \| id` / `_employeeId` | Anlegen ja, Ändern nein |
| Z4 | `:443` Ändern / Anlegen | `Employees.UpdateStaffCertificate` / `CreateStaffCertificate` | PUT `…/certificates/{}` / POST `…/certificates` | `_employeeId \| id` / `_employeeId` | Anlegen ja, Ändern nein |
| Z4 | `:327` `AddScanAsync` | `Employees.UploadStaffCertificateScan` | PUT `…/certificates/{}/scan` | `_employeeId \| certificate.Id` | ja |
| Z4 | `:287` Löschen | `Employees.DeleteStaffDuty` | DELETE `…/duties/{}` | `_employeeId \| duty.Id` | nein |
| Z4 | `:323` Löschen | `Employees.DeleteStaffCertificate` | DELETE `…/certificates/{}` | `_employeeId \| certificate.Id` | nein |
| Z4 | `:329` Löschen | `Employees.DeleteStaffCertificateScan` | DELETE `…/certificates/{}/scan` | `_employeeId \| certificate.Id` | nein |
| Z5 | `PersonRegulationsViewModel:456` Ändern / Anlegen | `Employees.UpdateStaffNote` / `CreateStaffNote` | PUT `api/employees/{}/regulations/notes/{}` / POST `…/regulations/notes` | `_employeeId \| id` / `_employeeId` | nein |
| Z5 | `:457` Ändern / Anlegen | `Employees.UpdateStaffRule` / `CreateStaffRule` | PUT/POST `…/regulations/rules…` | dito | Anlegen ja, Ändern nein |
| Z5 | `:460` Ändern / Anlegen | `Employees.UpdateStaffPower` / `CreateStaffPower` | PUT/POST `…/regulations/powers…` | dito | nein |
| Z5 | `:302` Hinweis löschen | `Employees.DeleteStaffNote` | DELETE `…/regulations/notes/{}` | `_employeeId \| note.Id` | nein |
| Z5 | `:312` Sonderregel löschen | `Employees.DeleteStaffRule` | DELETE `…/regulations/rules/{}` | `_employeeId \| rule.Id` | nein |
| Z5 | `:317` Vollmacht löschen | `Employees.DeleteStaffPower` | DELETE `…/regulations/powers/{}` | `_employeeId \| power.Id` | nein |

**Erwartete Zeilen in P6'** (`-` = Text-Aufruf weg, `+` = Route neu): Z1 −2/+4, Z2 −1/+2, Z3 −2/+4, Z4 −4/+8, Z5 −3/+9. In der Spalte Rumpf des Nachweises steht nachher der Name der Variablen oder des Parameters (`input`, `body`). Ob der Rumpf gleich geblieben ist, prüfst du deshalb im `git diff` (Regel 1).

**Einzelheiten:**
- **Z1:** `DecideAsync(AbsenceRequestRow row, bool approve, string done)`. Der Aufrufer an `:154` übergibt `true`, der an `:166` übergibt `false`. Gesendet wird `approve ? await _context.Api.SendAsync(ApiRoutes.AbsenceRequests.ApproveAbsenceRequest(row.Request.Id)).ConfigureAwait(true) : await _context.Api.SendAsync(ApiRoutes.AbsenceRequests.RejectAbsenceRequest(row.Request.Id)).ConfigureAwait(true)`. Bei `ClosureNoticeRow` (`ClosuresViewModel.cs:18`) wird der Konstruktorparameter zu `Func<ClosureNoticeRow, bool, Task> change`: `change(this, true)` heißt jetzt senden, `change(this, false)` nicht senden. Entsprechend wird `ChangeNoticeAsync(ClosureNoticeRow row, bool sendNow)` mit den beiden Routen gebaut. `ClosureNoticeRow` wird nur in `ClosuresViewModel.cs` gebaut, kein Test baut sie. Im selben Commit fällt der Eintrag `ClosuresViewModel.cs: PostAsync($"api/locations/…/{change}")` aus `CallExceptions` weg (`DesktopApiPathTests.cs:44-45`). Tabelle: `AbsenceRequestsViewModel.cs` entfernen. `ClosuresViewModel.cs` sinkt von 3 auf 2, Grund „Präfix-Pfad, einfach, bei Gelegenheit“.
- **Z2:** `SaveCheckAsync(ReportCheckRow row, Func<PreparationCheck, Task<ApiResult<object>>> send)`. Der Rumpf `new PreparationCheck(row.Done)` bleibt in `SaveCheckAsync` und wird an `send` übergeben. Die Aufrufer übergeben `body => _api.SendAsync(ApiRoutes.Reports.CheckPreparationStep(AppointmentId, row.Id), body)` bzw. `body => _api.SendAsync(ApiRoutes.Reports.CheckEquipmentPrepared(AppointmentId), body)`. Nimm denselben Empfänger, den die Datei heute nutzt. Tabelle: Eintrag entfernen.
- **Z3:** `AddAsync<TDto>(Func<Task<ApiResult<TDto>>> send)` mit `() => _context.Api.SendAsync(ApiRoutes.Employees.CreateStaffPower(e.Id), new StaffPowerInput(row.Kind, Today))` bzw. `CreateStaffDuty(e.Id), new StaffDutyInput(row.DutyTypeId, Today)`. Dazu `RemoveAsync(string subject, string person, Func<Task<ApiResult<object>>> delete, bool canRemove)`. Die Reihenfolge bleibt: erst die Prüfung `canRemove`, dann die Rückfrage, erst danach `delete()`. `h.EntryId!.Value` steht nur im Delegaten. Tabelle: Eintrag entfernen.
- **Z4:** `_employeeId` gibt es schon (`:70`, `:83`). Neu ist `private async Task<string?> SaveAsync<TDto>(Func<Guid, Task<ApiResult<TDto>>> update, Func<Task<ApiResult<TDto>>> create) => (_editingId is { } id ? await update(id).ConfigureAwait(true) : await create().ConfigureAwait(true)).Error;`. Im Aufrufer (`:441-444`) wird aus dem Ausdruck `_form == FormKind.Duty ? … : …` ein `if`/`else`; aus `var failed = …` wird davor `string? failed;`. In jedem Zweig bildest du zuerst `var input = <unveränderter Rumpf>;`, dann folgt `failed = await SaveAsync<…>(id => _context.Api.SendAsync(ApiRoutes.Employees.Update…(_employeeId, id), input), () => _context.Api.SendAsync(ApiRoutes.Employees.Create…(_employeeId), input)).ConfigureAwait(true);`. Weiter: `DeleteAsync(string kind, string title, Func<Task<ApiResult<object>>> delete)`, und `AddScanAsync(StaffCertificateDto certificate)` sendet die Route direkt, der Parameter `path` entfällt. `SaveScanAsync` und `scanPath` bleiben für das Lesen. Tabelle: Eintrag entfernen.
- **Z5:** Neu ist das Feld `private readonly Guid _employeeId;`, im Konstruktor neben `_basePath` gesetzt (`_basePath` bleibt für das Lesen an `:241`). `SaveAsync` wie in Z4. Der Ausdruck `_form switch { … }` (`:454-461`) wird zu einer `switch`-Anweisung mit `string? failed;`. Je Fall steht dort `var input = <unveränderter Rumpf>; failed = await SaveAsync<…>(…).ConfigureAwait(true); break;`, der Fall `_` wird `default`. `NewRow(…, Func<Task<ApiResult<object>>> delete)` reicht an `DeleteAsync(string kind, string title, Func<Task<ApiResult<object>>> delete)` weiter. Tabelle: Eintrag entfernen.

Neue `SendAsync` je Commit: Z1 4, Z2 2, Z3 4, Z4 8, Z5 9, zusammen 27.

### 5.6 A: Abschluss
- `MinimumRouteCalls` wird auf den gemessenen Wert aus P5 gesetzt, erwartet genau 274. Weicht er ab: A6.
- `docs/development.md`: Direkt unter dem Punkt aus Zeile 112 kommt dieser eingerückte Unterpunkt dazu:
  ```markdown
    - Muster: `await _api.SendAsync(ApiRoutes.Gruppe.Name(id), body)`, ohne Rumpf `SendAsync(ApiRoutes.Gruppe.Name(id))`. Braucht eine Hilfsmethode den Aufruf (Anlegen und Ändern, Löschen mit Rückfrage), steht die Route im Aufrufer und die Hilfsmethode bekommt einen Sende-Delegaten `Func<Task<ApiResult<T>>>`. Die Route zu einem Pfad findet man in `ApiRoutes.g.cs` über den Kommentar `/// <summary>POST /api/v1/…</summary>` über jeder Route.
  ```
- ADR 0114: Direkt unter dem Nachtrag kommt ein eigener Spiegelstrich auf oberster Ebene, wie das vorhandene „Umgesetzt (06.12.2026)“: `- **Bestand umgesetzt (TT.MM.2026):** 220 Aufrufe umgestellt, 42 schreibende Text-Aufrufe in 19 Dateien, 274 Aufrufe mit Route; Einzelheiten im PR-Protokoll.` TT.MM ist der Tag des Commits, die Zahlen sind die gemessenen.
- `docs/stand-und-offene-punkte.md`, Block „Typisierte Routen der Windows-App“ (ab Zeile 428):
  - In „Fertig:“ ersetzt du „, Sperrklinke bei 262“ (mit dem Komma davor) durch „, Bestand umgestellt (220 Aufrufe, Nachtrag zu ADR 0114 vom 07.12.2026), Sperrklinke je Datei bei 42 in 19 Dateien“. Das folgende „, Regel in …“ bleibt.
  - Den Punkt „Bestand umstellen, je Modul …“ ersetzen durch „31 schreibende Text-Aufrufe bei Gelegenheit umstellen (25 einfach, 6 nicht ohne Anlass); 11 bleiben Text. Tabelle mit Grund je Datei in `DesktopApiPathTests`.“
  - Im Punkt „Bleiben nach dem ADR Text: …“ ersetzt du den Anfang bis einschließlich „sie kommen mit dem Bestand)“ durch: „Bleiben nach dem ADR Text: die 7 schreibenden Aufrufe mit Query (`AccountingViewModel` und `RegisterFiscalViewModel` je zweimal, `InboxViewModel`, `RosterDayEditorViewModel` und `DocumentActionsViewModel` je einmal), die 2 Weiterreichungen in `ApiClient.cs`, der gedruckte Pfad in `DocumentActionsViewModel` und das Halten in `InboxViewModel` (`Guid?` im Pfad)“. Der Rest des Satzes ab „ sowie Datei-Antworten“ bleibt.
  - Im Punkt „Wiedervorlage“ wird „und die vollständige Umstellung“ zu „und die Umstellung der 31 Aufrufe ‚bei Gelegenheit‘“.
- `docs/umsetzung/handtests.md`, Zeile 17 „Ohne Block“: Am Ende, vor dem Punkt, kommt dazu: „, Bestand ADR 0114 (schreibende Aufrufe der Windows-App über Routen, nichts Sichtbares; durch Pfad-Test und Desktop-Tests gedeckt)“.
- `docs/umsetzung/pr-protokoll.md`: Am Dateiende, nach dem Abschnitt „ADR 0114: Pfad-Test A+ …“, kommt ein neuer Abschnitt:

```markdown
## Bestand auf typisierte Routen (ADR 0114, Nachtrag, TT.MM.2026)

- **Auftrag:** Variante B der Ausarbeitung zum Bestand (Auftraggeber, 07.12.2026): Paket 0, 208 Aufrufe mechanisch, 12 von Hand; `InboxViewModel` „Halten“ bleibt Text; „Standort wieder öffnen“ ohne leeren Rumpf.
- **Was:** Die Windows-App sendet 220 weitere schreibende Aufrufe über Routen aus `ApiRoutes`; 42 Text-Aufrufe in 19 Dateien bleiben, je Datei mit Grund im Pfad-Test. Für die Nutzerin ändert sich nichts.
- **Detailentscheidungen:**
  - **21 Einzelcommits, kein Squash, kein PR:** Vorgabe des Auftraggebers, damit Module einzeln zurückgenommen werden können; bewusste Abweichung von Arbeitsweise Abschnitt 2, 4 und 9. Die CI ist deshalb nicht gelaufen.
  - **Mechanisch mit Werkzeug:** Umschreiber und Gleichheitsnachweis (Roslyn, Einmalwerkzeuge außerhalb des Repos, Algorithmus in der Arbeitsanweisung). Der Nachweis vergleicht je Aufruf Methode, Pfadschablone, Löcher in Reihenfolge mit Formatangabe, Rumpf und übrige Argumente: vorher und nachher 301 Aufrufe, gleich bis auf „Standort wieder öffnen“.
  - **Einzige Byte-Änderung:** `POST api/locations/{id}/reopen` ohne Rumpf statt `{}`; der Endpunkt hat keinen Rumpfparameter.
  - **Pfad-Test:** Schwellen zählen Routen mit (`CheckedCalls + RouteCalls`) und nur lesende zusammengesetzte Pfade (Schwelle 48, gemessen 51); eine Route auf eine Operation mit Query ist ein Fehler; Schreibaufrufe mit Pfad zählen bei jedem Empfänger außer `this`/`base`; Sperrklinke je Datei.
  - **Welle 2 mit Sende-Delegaten:** die Route steht im Aufrufer, Hilfsmethoden bekommen `Func<Task<ApiResult<T>>>`; der Rumpf blieb Zeichen für Zeichen gleich.
  - **Commit-Trailer:** <Modell aus der Co-Authored-By-Zeile>.
- **Geprüft:** je Commit Release-Build ohne Warnung, `dotnet format --verify-no-changes`, `DesktopApiPathTests` und `ApiRoutesTests` (<Total je Commit>), Nachweis; Desktop-Tests ohne `ViewTests` im frischen Klon je Commit in Welle 1 und 2 (<rote, Bewertung>); volle API-Suite gegen PostgreSQL 16 auf dem Ausgangsstand, nach Paket 0 und am Ende (<Zahlen>, rot nur <API-Basis>); `ViewTests` einmal am Ende (<Ergebnis oder „nicht prüfbar“>).
- **Nicht geprüft:** Windows-Jobs der CI (Desktop-Tests unter Windows, `dotnet publish`, `LocalServerPackageTests`, `desktop-views`), `avalonia-lint`, API-Tests gegen PostgreSQL 17. Ohne Desktop-Test, nur über die Soll-Tabelle gegen den Nachweis geprüft: Zuständigkeit ändern und löschen, Zertifikat ändern und löschen, Scan löschen (`PersonDutiesViewModel`); Hinweis anlegen, ändern und löschen, Sonderregel ändern und löschen, Vollmacht anlegen, ändern und löschen (`PersonRegulationsViewModel`).
- **Beim Schreiben festgestellt:** <Auffälligkeiten, Rauschen der Desktop-Tests mit Klassen, leichte Befunde; sonst „nichts“>.
```

  Ersetze die Platzhalter `<…>` und `TT.MM.2026` durch die gemessenen Werte. Sonst wird nichts geändert.
- P1 bis P6 wie bei T. Danach die Läufe aus 4.2 (nach A) und 4.4.

## 6. Abbruch und Rücknahme

„Anhalten“ heißt: nichts weiter committen, **nicht pushen**, Stand und Grund berichten (Abschnitt 8). Was schon committet ist, bleibt lokal liegen.

| Nr | Auslöser | Folge |
|---|---|---|
| A1 | Die Ausgangslage weicht ab (3.1), `origin` hat sich vor dem Push bewegt, `aispa-api.json` oder `ApiRoutes.g.cs` sind geändert, oder eine Zahl aus 3.5 oder K2 stimmt nicht (262/39/301/321, Werkzeugprobe, 613, 51) | anhalten |
| A2 | Eine Tabu-Datei oder ein bestehender Desktop-Test müsste geändert werden | anhalten |
| A3 | In Welle 1 weicht „Umgeschrieben“ oder „Ausgeschlossen“ ab, der Exitcode ist 3, nach W1 bis W8 gibt es einen Compilerfehler, W9 oder W10 brauchen mehr als die beschriebene Handänderung, P6 zeigt eine Differenz außer `reopen`, oder P7 weicht ab | `git restore --staged --worktree .`, anhalten |
| A4 | Ein Desktop-Befund nach 4.3, `ViewTests` ist nur auf dem Branch rot, oder die API-Suite hat neue rote Tests gegenüber `API-Basis` | Vor dem Commit: `git restore …`, anhalten. Bemerkst du es erst nach dem Commit (API-Suite nach K4 oder A): nichts zurücknehmen, anhalten, den vermuteten Commit nennen. Gepusht ist noch nichts; über die Rücknahme entscheidet der Auftraggeber (siehe unten) |
| A5 | Eine Schwelle des Pfad-Tests müsste angefasst werden, die K2 nicht vorbereitet hat, oder eine Zahl lässt sich nur halten, wenn ein Tabelleneintrag erhöht wird | anhalten |
| A6 | Ein Commit in Welle 2 braucht etwas außerhalb von 5.5, P6' trifft das Soll nicht, oder die Routenzahl ist am Ende ≠ 274 | `git restore …`, anhalten. Paket 0 und Welle 1 bleiben lokal committet, über den Push entscheidet der Auftraggeber |
| A7 | Ein Fehler zeigt sich, der aus dem Durchreichen der Route kommt (anderer Pfadtext, anderer Rumpf, anderes Verhalten) | Vor dem Commit: `git restore …`. Dann alles nach K4 in einem Commit zurücknehmen: `git revert --no-commit <sha K4>..HEAD` (nimmt in umgekehrter Reihenfolge Welle 1 und alles zurück, was darauf aufbaut: T, Welle 2, A; geprüft konfliktfrei, Stand danach gleich K4), P1 und P3 grün, `git commit -F …` mit Betreff „Rücknahme: Welle 1 und Folgecommits (A7)“, Grund im Rumpf, Attributionszeilen. Nicht pushen, anhalten |
| A8 | Ein anderer Prüfschritt aus 4.1 ist rot (P1 bis P6, auch ein Compilerfehler in K2 bis K4, T oder A) und keine Regel oben passt. Ausnahme: der PostgreSQL-Fall unter P3 | `git restore --staged --worktree .`, anhalten |

Rücknahme einzelner Commits: Nicht selbst ausführen (außer A7). Jeder Commit aus Welle 1 ändert dieselbe Zeile `WritingTextCalls`, T ersetzt sie; ein `git revert` eines einzelnen Commits mitten aus der Reihe läuft deshalb in einen Konflikt (in der Gegenprobe für W2 nachgewiesen). Über eine solche Rücknahme entscheidet der Auftraggeber; berichte den Commit und den Grund. `reset` gibt es nie.

## 7. Abschlussprüfung, Push, Aufräumen

1. `git log --oneline $B..HEAD` zeigt genau 21 Commits mit den Betreffen aus 5.1, in dieser Reihenfolge.
2. `git log --format=%B $B..HEAD | grep -c "^Co-Authored-By: "` ergibt 21 (entfällt, wenn die Sitzung keine Attributionszeilen vorgibt, 2.1).
3. `git diff --name-only $B..HEAD` enthält keine Tabu-Datei aus 2.3. `git diff --exit-code $B -- web/ src/AispaStudio.Client/ApiRoutes.g.cs` ergibt 0.
4. `git status --porcelain` ist leer, der letzte Nachweis zeigt 42/274/316, die volle API-Suite nach A hat keine neuen roten Tests, der Desktop-Lauf nach A hat keine Befunde.
5. `git fetch origin`, dann muss `git rev-parse origin/claude/festive-faraday-rb4qxk` gleich `$B` sein. Sonst A1.
6. `git push origin claude/festive-faraday-rb4qxk` ohne `-f`. Danach zeigt `git status` „up to date“.
7. PostgreSQL stoppen und löschen: `su postgres -c "/usr/lib/postgresql/16/bin/pg_ctl -D $PG/data -m fast stop" && rm -rf $PG`. Den Prüfklon `$S/pruefklon` löschen. Die Werkzeuge und Logs unter `$S` bleiben.

## 8. Bericht an den Auftraggeber

Auf Deutsch und kurz, in dieser Reihenfolge:
1. Ergebnis: gepusht ja/nein, Spitzen-SHA, Zahl der Commits. Bei einem Abbruch: Regel (A1 bis A8), Commit, Grund, letzter grüner Stand.
2. Je Commit: Text, Route und `Total` des Pfad-Tests.
3. API-Suiten (Ausgangsstand, nach K4, nach A): Zahlen je Gruppe und die roten Tests gegenüber `API-Basis`.
4. Desktop-Läufe: rote Tests je Commit mit Bewertung (Rauschen, leichter Befund), dazu das Ergebnis von `ViewTests`.
5. Was nicht prüfbar war: Windows-Jobs der CI und `desktop-views`, `avalonia-lint`, PostgreSQL 17, `ViewTests`, falls nicht gelaufen. Dazu die Aufrufer aus Welle 2 ohne Desktop-Test (Liste aus dem PR-Protokoll).
6. Hinweis: Wer die Windows-CI sehen will, kann `workflow_dispatch` auf dem Branch von Hand anstoßen. Das ist optional.

---

## Anhang A: Wortlaut des ADR-Nachtrags (K1)

Er wird wörtlich als letzter Spiegelstrich von „## Folgen und Stand“ eingefügt, vor der Leerzeile vor „## Quellen“.

```markdown
- **Nachtrag vom 07.12.2026 zu den Punkten 2, 4, 7 und 8 (Bestand).** Entschieden von: Auftraggeber (Variante B der Ausarbeitung zum Bestand; `InboxViewModel.cs:817` bleibt Text), Ausarbeitung Claude nach zwei Reviews.
  1. **Berichtigung der Messung (Kontext).** Die App hat **7** schreibende Aufrufe mit Query, nicht 4: zusätzlich `RegisterFiscalViewModel.cs:272` und `:282` (Query über `suffix`) und `DocumentActionsViewModel.cs:144` (Query im `SendPath` des Management-Berichts). Seit dem Pilot löst der Pfad-Test 98 von 106 zusammengesetzten Pfaden auf; die zwei Weiterreichungen in `ApiClient.cs` stehen in `CallExceptions`. Das Dokument hat 355 schreibende Operationen; „9 von 359“ in der Begründung heißt richtig 9 von 355.
  2. **Neu gefundene Lücke, geschlossen (zu Punkt 2).** `ApiRoutes.g.cs` enthält auch für die 7 Operationen der Team-API mit Query-Parametern eine Route, aber ohne Query (zum Beispiel `ResetAccountingSettings()` ohne den Pflichtparameter `country`). Der Pfad-Test meldet jetzt jeden Aufruf mit einer Route auf eine Operation mit Query-Parametern als Fehler. Solche Operationen werden mit Text aufgerufen. Für sie gilt der Satz „Neue schreibende Aufrufe nutzen Routen“ aus Punkt 4 nicht; ein solcher Text-Aufruf darf ohne Entscheidung in die Tabelle (Punkt 5 dieses Nachtrags) eingetragen werden, Grund „Query“.
  3. **Punkt 7 ist für die Aufrufe mit Pfad am Aufruf aufgehoben.** Die 208 schreibenden Aufrufe mit Pfad-Literal und genau einer passenden Route werden in einem Zug mit einem Werkzeug umgestellt, in Commits je Modul. Die Schätzung „2 bis 3 Tage je Modul“ gilt für sie nicht. Eine Stelle ändert die Bytes auf der Leitung: „Standort wieder öffnen“ (`LocationsViewModel.cs`) sendet keinen leeren Rumpf `{}` mehr; der Endpunkt hat keinen Rumpfparameter.
  4. **Die übrigen 54.** Umgestellt werden auch die 10 Aufrufe über Hilfsmethoden (der Aufrufer reicht das Senden mit der Route herein) und 2 der 3 Aufrufe mit einer Aktion als letztem Segment. Danach bleiben 42 schreibende Text-Aufrufe in 19 Dateien:
     - **fest Text (11):** die 7 mit Query, die 2 Weiterreichungen in `ApiClient.cs`, `DocumentActionsViewModel.cs:85` (Pfad aus `DocumentSource.PrintedPath`) und `InboxViewModel.cs:817` (Pfadparameter `Guid?`, nur über `CanExecute` geprüft; eine Umstellung bräuchte einen neuen Wächter oder `!.Value`);
     - **bei Gelegenheit (31):** 25 einfache, 6 nicht ohne Anlass. Für sie gilt Punkt 7 weiter: Wer die Datei ohnehin ändert, stellt um und senkt die Zahl.
  5. **Sperrklinke je Datei (zu Punkt 4).** Die eine Zahl wird durch eine Tabelle im Pfad-Test ersetzt: je Datei die erlaubte Zahl schreibender Text-Aufrufe und der Grund. Jede Zahl darf nur sinken; eine Datei, die nicht in der Tabelle steht, hat 0. Die Summe am Abschluss (42) ist die Obergrenze. Ein neuer oder erhöhter Eintrag braucht eine Entscheidung des Auftraggebers, außer mit Grund „Query“ (Punkt 2).
  6. **Verhältnis zu Punkt 8.** Die Schwelle „mehr als 10 Einträge“ gilt für die Ausnahmelisten des Pfad-Tests (`Exceptions`, `CallExceptions`, Stub-Ausnahmen), nicht für diese Tabelle. Die Wiedervorlage „vollständige Umstellung des Bestands“ betrifft nach diesem Nachtrag nur noch die 31 Aufrufe „bei Gelegenheit“; die Wiedervorlage für Routen lesender Aufrufe bleibt unverändert.
  7. **Nicht geändert** werden `ApiRoute.cs`, der Erzeuger, die Überladungen (`IAispaApi`, `IWorkstationApi`, `HttpApiClient`), `Offline.cs`, `ApiClient.cs`, `StubApi` und die bestehenden Desktop-Tests.
```

## Anhang B: Werkzeuge

Lege jeden Block mit einem eigenen Bash-Aufruf an. Der Vorspann aus 3.1 setzt `$S`. Die Begrenzer stehen in Anführungszeichen, damit die Shell nichts ersetzt. Die Werkzeugprobe in 3.5 zeigt, ob die Abschrift stimmt. Alle drei Werkzeuge lesen nur. Schreiben tut allein der Umschreiber mit `rewrite`, und auch er nur in den Dateien der übergebenen Liste.

### `umschreiber/umschreiber.csproj`

```bash
mkdir -p $S/werkzeug/umschreiber && cat > $S/werkzeug/umschreiber/umschreiber.csproj <<'ENDE'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="5.0.0" />
  </ItemGroup>
</Project>
ENDE
```

### `umschreiber/Program.cs`

```bash
mkdir -p $S/werkzeug/umschreiber && cat > $S/werkzeug/umschreiber/Program.cs <<'ENDE'
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Inventur der schreibenden Text-Aufrufe, gezählt wie DesktopApiPathTests.TextWrites (nur lesend).
var root = args[0];
var outFile = args[1];
string[] methods = ["GetAsync", "GetBytesAsync", "GetFileAsync", "GetListAsync", "PostAsync", "PostFileAsync", "PostOrQueueAsync", "StartPost", "PutAsync", "PatchAsync", "DeleteAsync", "SendAsync", "SendFileAsync"];
string[] writes = ["PostAsync", "PutAsync", "PatchAsync", "DeleteAsync", "PostFileAsync", "PostOrQueueAsync"];
const char Hole = '\0';

var files = new[] { "AispaStudio.Desktop", "AispaStudio.Client" }
    .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root, "src", p), "*.cs", SearchOption.AllDirectories))
    .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")).ToList();
var trees = files.Select(f => (File: Path.GetRelativePath(root, f), Tree: CSharpSyntaxTree.ParseText(File.ReadAllText(f), path: f))).ToList();
var types = new Dictionary<string, List<TypeDeclarationSyntax>>();
foreach (var (_, tree) in trees)
    foreach (var t in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
    {
        if (!types.TryGetValue(t.Identifier.ValueText, out var l)) types[t.Identifier.ValueText] = l = [];
        l.Add(t);
    }

// Routen aus ApiRoutes.g.cs
var routes = new List<(string Group, string Name, string Method, string Path, string Body, string Result, string Params)>();
{
    var text = File.ReadAllText(Path.Combine(root, "src/AispaStudio.Client/ApiRoutes.g.cs"));
    string group = "";
    var lines = text.Split('\n');
    for (var i = 0; i < lines.Length; i++)
    {
        var g = Regex.Match(lines[i], @"^    public static class (\w+)");
        if (g.Success) { group = g.Groups[1].Value; continue; }
        var m = Regex.Match(lines[i], @"public static ApiRoute<(.+)> (\w+)\((.*)\) =>");
        if (!m.Success) continue;
        var n = Regex.Match(lines[i + 1], @"new\(HttpMethod\.(\w+), \$?""([^""]+)""\)");
        var ta = m.Groups[1].Value; var depth = 0; var split = -1;
        for (var k = 0; k < ta.Length; k++) { if (ta[k] == '<') depth++; else if (ta[k] == '>') depth--; else if (ta[k] == ',' && depth == 0) { split = k; break; } }
        routes.Add((group, m.Groups[2].Value, n.Groups[1].Value.ToUpperInvariant(), n.Groups[2].Value, ta[..split].Trim(), ta[(split + 1)..].Trim(), m.Groups[3].Value));
    }
}
Console.WriteLine($"Routen gelesen: {routes.Count}");

string? ApiMethod(InvocationExpressionSyntax inv)
{
    switch (inv.Expression)
    {
        case MemberAccessExpressionSyntax member when methods.Contains(member.Name.Identifier.ValueText):
            var receiver = member.Expression switch
            {
                IdentifierNameSyntax id => id.Identifier.ValueText,
                MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText,
                _ => null,
            };
            return receiver is not null && string.Equals(receiver.TrimStart('_'), "api", StringComparison.OrdinalIgnoreCase) ? member.Name.Identifier.ValueText : null;
        case SimpleNameSyntax simple when methods.Contains(simple.Identifier.ValueText) && simple.Identifier.ValueText is not ("SendAsync" or "SendFileAsync"):
            var type = inv.FirstAncestorOrSelf<TypeDeclarationSyntax>();
            return type is not null && !(types.TryGetValue(type.Identifier.ValueText, out var parts) ? parts : [type]).SelectMany(t => t.Members).OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == simple.Identifier.ValueText)
                ? simple.Identifier.ValueText : null;
        default: return null;
    }
}
bool IsRoute(ExpressionSyntax a)
{
    ExpressionSyntax cur = a is InvocationExpressionSyntax i ? i.Expression : a;
    while (cur is MemberAccessExpressionSyntax m) cur = m.Expression;
    return !ReferenceEquals(cur, a) && cur is IdentifierNameSyntax { Identifier.ValueText: "ApiRoutes" };
}
string Template(InterpolatedStringExpressionSyntax s)
{
    var sb = new StringBuilder();
    foreach (var c in s.Contents) sb.Append(c is InterpolatedStringTextSyntax t ? t.TextToken.ValueText : Hole.ToString());
    return sb.ToString();
}
string Clean(string s) => Regex.Replace(s, @"\s+", " ").Replace("\t", " ");

var rewrite = args.Length > 2 && args[2] == "rewrite";
// args[3]: Datei mit relativen Pfaden (eine Zeile je Datei, z. B. src/AispaStudio.Desktop/ViewModels/PosViewModel.cs) oder "-" für alle.
// args[4]: Datei mit Ausschlüssen "relativer/Pfad.cs:Zeile" (Zeile im Stand vor dem Umschreiben); fehlt sie, wird nichts ausgeschlossen.
HashSet<string>? only = args.Length > 3 && args[3] != "-" ? File.ReadAllLines(args[3]).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToHashSet() : null;
var skip = args.Length > 4 ? File.ReadAllLines(args[4]).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToHashSet() : [];
var skipped = new List<string>();
var edits = new Dictionary<string, List<(int Start, int End, string Text)>>();
var rows = new List<string[]>();
int total = 0, routeCalls = 0, readText = 0;
foreach (var (file, tree) in trees)
    foreach (var inv in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
    {
        if (ApiMethod(inv) is not { } name || inv.ArgumentList.Arguments.Count == 0) continue;
        var arg = inv.ArgumentList.Arguments[0].Expression;
        if (IsRoute(arg)) { routeCalls++; continue; }
        if (!writes.Contains(name)) { readText++; continue; }
        total++;
        var line = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        var literal = arg switch
        {
            LiteralExpressionSyntax t when t.Token.Value is string => t.Token.ValueText,
            InterpolatedStringExpressionSyntax s => Template(s),
            _ => null,
        };
        if (literal is not null && literal.StartsWith("/api/")) literal = literal[1..];
        var isLit = literal is not null && literal.StartsWith("api/");
        var holes = arg is InterpolatedStringExpressionSyntax ii ? string.Join(" | ", ii.Contents.OfType<InterpolationSyntax>().Select(x => Clean(x.ToString()))) : "";
        var typeArg = ((inv.Expression as MemberAccessExpressionSyntax)?.Name ?? inv.Expression as SimpleNameSyntax) is GenericNameSyntax gn ? gn.TypeArgumentList.Arguments.ToString() : "";
        var bodyExpr = inv.ArgumentList.Arguments.Count > 1 ? inv.ArgumentList.Arguments[1].Expression : null;
        var bodyKind = bodyExpr switch
        {
            null => "fehlt",
            LiteralExpressionSyntax l when l.IsKind(SyntaxKind.NullLiteralExpression) => "null",
            ObjectCreationExpressionSyntax o => "new " + o.Type,
            ImplicitObjectCreationExpressionSyntax => "new()",
            AnonymousObjectCreationExpressionSyntax => "anonym",
            IdentifierNameSyntax => "Variable",
            _ => bodyExpr.Kind().ToString().Replace("Expression", ""),
        };
        var kind = "zusammengesetzt"; var query = false; var routeHit = ""; var rBody = ""; var rResult = ""; var note = "";
        var http = name switch { "PutAsync" => "PUT", "PatchAsync" => "PATCH", "DeleteAsync" => "DELETE", _ => "POST" };
        if (isLit)
        {
            query = literal!.Contains('?');
            var p = literal.Split('?')[0];
            kind = query ? "Query" : "Literal";
            var sent = p.Split('/');
            var hits = routes.Where(r => r.Method == http).Where(r =>
            {
                var doc = r.Path.Split('/');
                return doc.Length == sent.Length && doc.Zip(sent).All(z => z.First.Contains('{') ? true : z.Second == z.First || z.Second.Contains(Hole));
            }).ToList();
            var strict = hits.Where(r => { var doc = r.Path.Split('/'); return doc.Zip(sent).All(z => z.First.Contains('{') || z.Second == z.First); }).ToList();
            // feste Segmente gehen vor Parameter
            if (strict.Count > 1) { var exact = strict.Where(r => r.Path.Split('/').Zip(sent).All(z => z.First.Contains('{') == z.Second.Contains(Hole))).ToList(); if (exact.Count >= 1) strict = exact; }
            if (strict.Count == 1) { var r = strict[0]; routeHit = $"{r.Group}.{r.Name}"; rBody = r.Body; rResult = r.Result;
                var doc = r.Path.Split('/');
                if (doc.Zip(sent).Any(z => z.First.Contains('{') && !z.Second.Contains(Hole))) note += "festes Segment auf Parameter; ";
                if (doc.Zip(sent).Any(z => z.First.Contains('{') && z.Second.Contains(Hole) && z.Second != Hole.ToString())) note += "Teilsegment; ";
            }
            else if (strict.Count > 1) { routeHit = "MEHRDEUTIG:" + string.Join(",", strict.Select(r => r.Group + "." + r.Name)); }
            else if (hits.Count >= 1) { routeHit = "LOCH-AUF-FEST:" + string.Join(",", hits.Select(r => r.Group + "." + r.Name)); rBody = string.Join("/", hits.Select(h => h.Body).Distinct()); rResult = string.Join("/", hits.Select(h => h.Result).Distinct()); }
            else routeHit = "KEINE-ROUTE";
        }
        else
        {
            kind = name is "PostFileAsync" ? "zusammengesetzt" : "zusammengesetzt";
            note = arg.Kind().ToString().Replace("Expression", "");
        }
        if (rewrite && skip.Contains($"{file}:{line}")) skipped.Add($"{file}:{line}");
        else if (rewrite && (only is null || only.Contains(file)) && isLit && !query && routeHit.Length > 0 && !routeHit.Contains(':') && routeHit != "KEINE-ROUTE")
        {
            var holeExprs = arg is InterpolatedStringExpressionSyntax i2 ? i2.Contents.OfType<InterpolationSyntax>().Select(x => x.Expression.ToString()).ToList() : [];
            var rest = inv.ArgumentList.Arguments.Skip(1).Select(a => a.ToString()).ToList();
            if (rBody == "NoBody" && bodyKind == "null") rest.RemoveAt(0);
            var target = name == "PostFileAsync" ? "SendFileAsync" : "SendAsync";
            var prefix = inv.Expression is MemberAccessExpressionSyntax ma ? ma.Expression.ToString() + "." : "";
            var text = $"{prefix}{target}(ApiRoutes.{routeHit}({string.Join(", ", holeExprs)}){string.Concat(rest.Select(a => ", " + a))})";
            var full = Path.Combine(root, file);
            if (!edits.TryGetValue(full, out var le)) edits[full] = le = [];
            le.Add((inv.SpanStart, inv.Span.End, text));
        }
        var cls = inv.FirstAncestorOrSelf<TypeDeclarationSyntax>()?.Identifier.ValueText ?? "";
        var meth = inv.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText ?? "";
        rows.Add([file, line.ToString(), cls, meth, name, http, typeArg, kind, Clean(arg.ToString()).Replace(Hole, '§'), holes, bodyKind, bodyExpr is null ? "" : Clean(bodyExpr.ToString()), routeHit, rBody, rResult, note]);
    }
Console.WriteLine($"Schreibende Text-Aufrufe: {total}; Routen-Aufrufe: {routeCalls}; lesende Text-Aufrufe (inkl. StartPost): {readText}");
File.WriteAllLines(outFile, new[] { "Datei\tZeile\tKlasse\tMethodeImCode\tAufruf\tHTTP\tT\tArt\tArgument\tLoecher\tRumpfArt\tRumpf\tRoute\tRouteBody\tRouteResult\tNotiz" }.Concat(rows.Select(r => string.Join("\t", r))));

if (rewrite)
{
    var n = 0;
    foreach (var (f, list) in edits)
    {
        var t = File.ReadAllText(f);
        foreach (var e in list.OrderByDescending(e => e.Start)) { t = t[..e.Start] + e.Text + t[e.End..]; n++; }
        File.WriteAllText(f, t);
    }
    Console.WriteLine($"Umgeschrieben: {n} Aufrufe in {edits.Count} Dateien");
    Console.WriteLine($"Ausgeschlossen: {skipped.Count} ({string.Join(", ", skipped)})");
    var unknown = skip.Except(skipped).Where(s => only is null || only.Contains(s[..s.LastIndexOf(':')])).ToList();
    if (unknown.Count > 0) { Console.WriteLine($"FEHLER: Ausschluss ohne Fundstelle: {string.Join(", ", unknown)}"); Environment.ExitCode = 3; }
}
ENDE
```

### `nachweis/nachweis.csproj`

```bash
mkdir -p $S/werkzeug/nachweis && cat > $S/werkzeug/nachweis/nachweis.csproj <<'ENDE'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="5.0.0" />
  </ItemGroup>
</Project>
ENDE
```

### `nachweis/Program.cs`

```bash
mkdir -p $S/werkzeug/nachweis && cat > $S/werkzeug/nachweis/Program.cs <<'ENDE'
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Gleichheitsnachweis Welle 1 (Einmalwerkzeug, nur lesend). Aufruf: nachweis <repo> <ausgabe.tsv>
// Je schreibendem Aufruf (Text oder Route): Datei, umgebende Methode, HTTP-Methode, Pfadschablone ({} je Loch),
// Loch-Ausdrücke in Pfadreihenfolge (mit Formatangabe), Rumpfausdruck ("" bei fehlend oder null), übrige Argumente.
var root = args[0];
string[] all = ["GetAsync", "GetBytesAsync", "GetFileAsync", "GetListAsync", "PostAsync", "PostFileAsync", "PostOrQueueAsync", "StartPost", "PutAsync", "PatchAsync", "DeleteAsync", "SendAsync", "SendFileAsync"];
string[] writes = ["PostAsync", "PutAsync", "PatchAsync", "DeleteAsync", "PostFileAsync", "PostOrQueueAsync"];
var files = new[] { "AispaStudio.Desktop", "AispaStudio.Client" }
    .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root, "src", p), "*.cs", SearchOption.AllDirectories))
    .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/")).ToList();
var trees = files.Select(f => (File: Path.GetRelativePath(root, f), Tree: CSharpSyntaxTree.ParseText(File.ReadAllText(f)))).ToList();
var types = new Dictionary<string, List<TypeDeclarationSyntax>>();
foreach (var (_, t) in trees)
    foreach (var ty in t.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
    { if (!types.TryGetValue(ty.Identifier.ValueText, out var l)) types[ty.Identifier.ValueText] = l = []; l.Add(ty); }

// Routen: Gruppe.Name -> (HTTP, Schablone mit {}, Formatangabe je Loch, Rumpftyp)
var routes = new Dictionary<string, (string Http, string Template, List<string> Formats, string Body)>();
foreach (var m in CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(root, "src/AispaStudio.Client/ApiRoutes.g.cs"))).GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
{
    var grp = m.FirstAncestorOrSelf<ClassDeclarationSyntax>()!.Identifier.ValueText;
    var mm = Regex.Match(m.ToString(), @"HttpMethod\.(\w+),\s*\$?""([^""]*)""");
    var body = Regex.Match(m.ReturnType.ToString(), @"^ApiRoute<(.+?),").Groups[1].Value;
    if (!mm.Success) continue;
    var formats = Regex.Matches(mm.Groups[2].Value, @"\{(\w+)(:[^}]*)?\}").Select(x => x.Groups[2].Value).ToList();
    routes[$"{grp}.{m.Identifier.ValueText}"] = (mm.Groups[1].Value.ToUpperInvariant(), Regex.Replace(mm.Groups[2].Value, @"\{[^}]*\}", "{}"), formats, body);
}

string? ApiMethod(InvocationExpressionSyntax inv)
{
    switch (inv.Expression)
    {
        case MemberAccessExpressionSyntax member when all.Contains(member.Name.Identifier.ValueText):
            var rec = member.Expression switch { IdentifierNameSyntax id => id.Identifier.ValueText, MemberAccessExpressionSyntax inner => inner.Name.Identifier.ValueText, _ => null };
            return rec is not null && string.Equals(rec.TrimStart('_'), "api", StringComparison.OrdinalIgnoreCase) ? member.Name.Identifier.ValueText : null;
        case SimpleNameSyntax simple when all.Contains(simple.Identifier.ValueText) && simple.Identifier.ValueText is not ("SendAsync" or "SendFileAsync"):
            var type = inv.FirstAncestorOrSelf<TypeDeclarationSyntax>();
            return type is not null && !(types.TryGetValue(type.Identifier.ValueText, out var parts) ? parts : [type]).SelectMany(t => t.Members).OfType<MethodDeclarationSyntax>().Any(x => x.Identifier.ValueText == simple.Identifier.ValueText) ? simple.Identifier.ValueText : null;
        default: return null;
    }
}
bool IsRoute(ExpressionSyntax a) { ExpressionSyntax c = a is InvocationExpressionSyntax i ? i.Expression : a; while (c is MemberAccessExpressionSyntax m) c = m.Expression; return !ReferenceEquals(c, a) && c is IdentifierNameSyntax { Identifier.ValueText: "ApiRoutes" }; }
string Clean(string s) => Regex.Replace(s, @"\s+", " ").Trim();
string Body(ExpressionSyntax? b) => b is null || b.IsKind(SyntaxKind.NullLiteralExpression) ? "" : Clean(b.ToString());

var rows = new List<string>();
int text = 0, route = 0;
foreach (var (file, tree) in trees)
    foreach (var inv in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
    {
        if (ApiMethod(inv) is not { } name || inv.ArgumentList.Arguments.Count == 0) continue;
        var a = inv.ArgumentList.Arguments;
        var line = inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        var meth = inv.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText
            ?? inv.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault()?.ToString().Split('\n')[0].Trim() ?? "";
        var rest = string.Join(" , ", a.Skip(2).Select(x => Clean(x.ToString())));
        string http, template, holes, body;
        if (IsRoute(a[0].Expression))
        {
            var ri = (InvocationExpressionSyntax)a[0].Expression;
            var key = Regex.Replace(ri.Expression.ToString(), @"^(AispaStudio\.Client\.)?ApiRoutes\.", "");
            if (!routes.TryGetValue(key, out var r)) { http = "?"; template = Clean(ri.ToString()); holes = ""; }
            else
            {
                http = r.Http; template = r.Template;
                holes = string.Join(" | ", ri.ArgumentList.Arguments.Select((x, k) => Clean(x.ToString()) + (k < r.Formats.Count ? r.Formats[k] : "")));
            }
            // Name der Route bewusst nicht im Schlüssel: verglichen wird, was auf die Leitung geht.
            body = name is "SendAsync" or "SendFileAsync" or "PostOrQueueAsync" ? Body(a.Count > 1 ? a[1].Expression : null) : "?";
            if (name is "SendFileAsync") http += "/Datei";
            route++;
        }
        else
        {
            if (!writes.Contains(name)) continue;
            http = name switch { "PutAsync" => "PUT", "PatchAsync" => "PATCH", "DeleteAsync" => "DELETE", _ => "POST" } + (name == "PostFileAsync" ? "/Datei" : "");
            if (a[0].Expression is InterpolatedStringExpressionSyntax s)
            {
                template = string.Concat(s.Contents.Select(c => c is InterpolatedStringTextSyntax t ? t.TextToken.ValueText : "{}")).TrimStart('/');
                holes = string.Join(" | ", s.Contents.OfType<InterpolationSyntax>().Select(x => Clean(x.Expression.ToString()) + (x.FormatClause is { } f ? ":" + f.FormatStringToken.ValueText : "")));
            }
            else if (a[0].Expression is LiteralExpressionSyntax l && l.Token.Value is string v) { template = v.TrimStart('/'); holes = ""; }
            else { template = "AUSDRUCK " + Clean(a[0].Expression.ToString()); holes = ""; }
            body = Body(a.Count > 1 ? a[1].Expression : null);
            text++;
        }
        if (name == "PostOrQueueAsync") http += "/Vormerken";
        rows.Add(string.Join("\t", file, meth, http, template, holes, body, rest, line.ToString()));
    }
File.WriteAllLines(args[1], new[] { "Datei\tMethode\tHTTP\tSchablone\tLoecher\tRumpf\tRest\tZeile" }.Concat(rows));
Console.WriteLine($"Text-Aufrufe schreibend: {text}; Routen-Aufrufe: {route}; zusammen {text + route}; Routen gelesen {routes.Count}");
ENDE
```

### `nachweis/vergleich.py`

```bash
mkdir -p $S/werkzeug/nachweis && cat > $S/werkzeug/nachweis/vergleich.py <<'ENDE'
#!/usr/bin/env python3
"""Vergleich zweier Läufe von nachweis: vorher.tsv nachher.tsv [erlaubt.tsv]
Schlüssel: Datei, Methode, HTTP, Schablone, Löcher, Rumpf, Rest (ohne Zeile). Exit 0 nur, wenn beide Seiten gleich sind
oder jede Differenz in erlaubt.tsv steht (Zeilen 'Datei<TAB>Schablone<TAB>Rumpf vorher', Rumpf nachher muss leer sein)."""
import csv, sys, collections
def load(p):
    c = collections.Counter()
    for r in list(csv.reader(open(p, encoding='utf-8'), delimiter='\t', quoting=csv.QUOTE_NONE))[1:]:
        c[tuple(r[:7])] += 1
    return c
a, b = load(sys.argv[1]), load(sys.argv[2])
allowed = set()
if len(sys.argv) > 3:
    for r in csv.reader(open(sys.argv[3], encoding='utf-8'), delimiter='\t', quoting=csv.QUOTE_NONE):
        if r and not r[0].startswith('#'): allowed.add((r[0], r[1], r[2]))
only_a, only_b = a - b, b - a
# Paare bilden: gleiche Zeile bis auf den Rumpf, nachher leer, vorher erlaubt
rest = []
for k, n in list(only_b.items()):
    for j in range(n):
        match = next((x for x in only_a if only_a[x] > 0 and x[:5] == k[:5] and x[6] == k[6] and k[5] == '' and (x[0], x[3], x[5]) in allowed), None)
        if match: only_a[match] -= 1; only_b[k] -= 1; print('erlaubt |', *match[:6], sep=' | ')
print(f'vorher {sum(a.values())}, nachher {sum(b.values())}')
bad = 0
for k, n in sorted(+only_a and (+only_a).items()):
    for _ in range(n): print('- |', *k, sep=' | '); bad += 1
for k, n in sorted(+only_b and (+only_b).items()):
    for _ in range(n): print('+ |', *k, sep=' | '); bad += 1
print('DIFFERENZ' if bad else 'GLEICH (bis auf erlaubte)', bad)
sys.exit(1 if bad else 0)
ENDE
```

### `commit-1.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-1.txt <<'ENDE'
# Commit 1: A Kassa
src/AispaStudio.Desktop/Services/TerminalAgent.cs
src/AispaStudio.Desktop/ViewModels/AccountingViewModel.cs
src/AispaStudio.Desktop/ViewModels/ComplianceReportViewModel.cs
src/AispaStudio.Desktop/ViewModels/DevicesViewModel.cs
src/AispaStudio.Desktop/ViewModels/PaymentsViewModel.cs
src/AispaStudio.Desktop/ViewModels/PosSettingsViewModel.cs
src/AispaStudio.Desktop/ViewModels/PosViewModel.Day.cs
src/AispaStudio.Desktop/ViewModels/PosViewModel.OnlineInfo.cs
src/AispaStudio.Desktop/ViewModels/PosViewModel.Promotions.cs
src/AispaStudio.Desktop/ViewModels/PosViewModel.cs
src/AispaStudio.Desktop/ViewModels/RegisterWizardViewModel.cs
src/AispaStudio.Desktop/ViewModels/RegistersViewModel.cs
ENDE
```

### `commit-2.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-2.txt <<'ENDE'
# Commit 2: B Stammdaten
src/AispaStudio.Desktop/ViewModels/AreasViewModel.cs
src/AispaStudio.Desktop/ViewModels/BusinessInfoViewModel.cs
src/AispaStudio.Desktop/ViewModels/ClosureSetupViewModel.cs
src/AispaStudio.Desktop/ViewModels/ClosuresViewModel.cs
src/AispaStudio.Desktop/ViewModels/CompanyViewModel.cs
src/AispaStudio.Desktop/ViewModels/CostsViewModel.cs
src/AispaStudio.Desktop/ViewModels/HandbookViewModel.cs
src/AispaStudio.Desktop/ViewModels/LocationsViewModel.Former.cs
src/AispaStudio.Desktop/ViewModels/LocationsViewModel.cs
src/AispaStudio.Desktop/ViewModels/OnlineRulesViewModel.cs
src/AispaStudio.Desktop/ViewModels/PromotionsViewModel.cs
src/AispaStudio.Desktop/ViewModels/RemindersViewModel.cs
src/AispaStudio.Desktop/ViewModels/RoomClosuresViewModel.cs
src/AispaStudio.Desktop/ViewModels/SetupWizardViewModel.Catalog.cs
src/AispaStudio.Desktop/ViewModels/SetupWizardViewModel.Team.cs
src/AispaStudio.Desktop/ViewModels/SetupWizardViewModel.cs
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs
src/AispaStudio.Desktop/ViewModels/TreatmentsViewModel.cs
ENDE
```

### `commit-3.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-3.txt <<'ENDE'
# Commit 3: C Lager
src/AispaStudio.Desktop/ViewModels/MovementBookingViewModel.cs
src/AispaStudio.Desktop/ViewModels/StockCountViewModel.cs
src/AispaStudio.Desktop/ViewModels/StockItemFormViewModel.cs
src/AispaStudio.Desktop/ViewModels/StockOrdersViewModel.cs
src/AispaStudio.Desktop/ViewModels/StockOverviewViewModel.cs
src/AispaStudio.Desktop/ViewModels/StockSuppliersViewModel.cs
src/AispaStudio.Desktop/ViewModels/StoragePlacesViewModel.cs
ENDE
```

### `commit-4.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-4.txt <<'ENDE'
# Commit 4: D Kunden
src/AispaStudio.Desktop/ViewModels/CustomerContactFormViewModel.cs
src/AispaStudio.Desktop/ViewModels/CustomerImportViewModel.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Anonymize.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Booking.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Card.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Emails.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Export.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.Flags.cs
src/AispaStudio.Desktop/ViewModels/CustomersViewModel.cs
src/AispaStudio.Desktop/ViewModels/DuplicateHintViewModel.cs
src/AispaStudio.Desktop/ViewModels/NewCustomerMatchesViewModel.cs
ENDE
```

### `commit-5.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-5.txt <<'ENDE'
# Commit 5: E Terminannahme
src/AispaStudio.Desktop/ViewModels/CalendarRequestViewModel.cs
src/AispaStudio.Desktop/ViewModels/CompanionViewModel.Suggestions.cs
src/AispaStudio.Desktop/ViewModels/CompanionViewModel.cs
src/AispaStudio.Desktop/ViewModels/InboxViewModel.cs
src/AispaStudio.Desktop/ViewModels/IntakeViewModel.cs
src/AispaStudio.Desktop/ViewModels/MessageDetailViewModel.cs
src/AispaStudio.Desktop/ViewModels/SenderRulesViewModel.cs
src/AispaStudio.Desktop/ViewModels/SubscriptionsViewModel.cs
ENDE
```

### `commit-6.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-6.txt <<'ENDE'
# Commit 6: F Termin-Nachzug und Tagesbetrieb
src/AispaStudio.Desktop/ViewModels/AppointmentRestorer.cs
src/AispaStudio.Desktop/ViewModels/BriefingReportViewModel.cs
src/AispaStudio.Desktop/ViewModels/CalendarEntryViewModel.cs
src/AispaStudio.Desktop/ViewModels/DayOperationsViewModel.cs
src/AispaStudio.Desktop/ViewModels/DayPlanReportViewModel.cs
src/AispaStudio.Desktop/ViewModels/GroupBookingViewModel.cs
src/AispaStudio.Desktop/ViewModels/HygieneReportViewModel.cs
src/AispaStudio.Desktop/ViewModels/RoomCarePanelViewModel.cs
src/AispaStudio.Desktop/ViewModels/RoomChecklistViewModel.cs
ENDE
```

### `commit-7.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-7.txt <<'ENDE'
# Commit 7: G Team und Personal
src/AispaStudio.Desktop/ViewModels/AbsenceAssistantViewModel.cs
src/AispaStudio.Desktop/ViewModels/LeaveAccountViewModel.cs
src/AispaStudio.Desktop/ViewModels/PayrollViewModel.cs
src/AispaStudio.Desktop/ViewModels/PersonAccessViewModel.cs
src/AispaStudio.Desktop/ViewModels/PersonCardViewModel.cs
src/AispaStudio.Desktop/ViewModels/PersonPayrollViewModel.cs
src/AispaStudio.Desktop/ViewModels/PersonQualificationsViewModel.cs
src/AispaStudio.Desktop/ViewModels/RosterPlanViewModel.cs
src/AispaStudio.Desktop/ViewModels/TimeDayEditorViewModel.cs
ENDE
```

### `commit-8.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-8.txt <<'ENDE'
# Commit 8: H Rest (System, Berichte)
src/AispaStudio.Desktop/ViewModels/AiViewModel.cs
src/AispaStudio.Desktop/ViewModels/ManagementReportViewModel.cs
src/AispaStudio.Desktop/ViewModels/ShellViewModel.Demo.cs
src/AispaStudio.Desktop/ViewModels/ShellViewModel.cs
src/AispaStudio.Desktop/ViewModels/SyncViewModel.cs
ENDE
```

### `commit-9.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-9.txt <<'ENDE'
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs
ENDE
```

### `commit-10.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/commit-10.txt <<'ENDE'
src/AispaStudio.Desktop/ViewModels/LocationsViewModel.cs
ENDE
```

### `ausschluss.txt`

```bash
mkdir -p $S/werkzeug && cat > $S/werkzeug/ausschluss.txt <<'ENDE'
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs:665
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs:676
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs:687
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs:698
src/AispaStudio.Desktop/ViewModels/TreatmentEditorViewModel.cs:709
src/AispaStudio.Desktop/ViewModels/LocationsViewModel.cs:464
# RightsTableViewModel.cs:200 ist kein Schreibaufruf (Pfad als Argument von RemoveAsync); der Umschreiber erfasst ihn nicht. Nur Welle 2 von Hand.
ENDE
```

### `erlaubt-commit-10.tsv` (drei Felder, durch Tabulator getrennt)

```bash
printf '%s\t%s\t%s\n' 'src/AispaStudio.Desktop/ViewModels/LocationsViewModel.cs' 'api/locations/{}/reopen' 'new { }' > $S/werkzeug/erlaubt-commit-10.tsv
```

## Änderungen der Gegenprobe (07.12.2026)

Nachgebaut im Wegwerfklon von `5800cfe`: Anhang B wörtlich angelegt (identisch mit den gemessenen Werkzeugen), beide Werkzeuge gebaut, 3.5 Nr. 1 bis 5 und 7, K2 mit beiden Messläufen (613, 51), K3 und K4, W1 bis W10 mit allen Zahlen aus 5.1 (Umg., Text, Route, null, P6 gleich bzw. nur `reopen` erlaubt), Release-Build ohne Warnung, `dotnet format` sauber, P3 grün, Tabelle T (54 in 24 Dateien) gegen die Inventur. Nicht nachgebaut: Welle 2, T und A im Code, die volle API-Suite, P8 je Commit, `ViewTests`.

| Stelle | Fehler | Korrektur |
|---|---|---|
| 5.2 K3, `Routes()` | `Sources.Routes()` gibt es schon in `DesktopApiPathTests.Stubs.cs` (Tabu-Datei). Der Build bricht mit CS0111 ab | Name `ApiRoutesOf()`, Rückgabetyp genannt |
| 5.2 K3, Suche der Operation | Passen mehrere Operationen per `Strict`, ist die Wahl offen | wenigste Pfadparameter, wie im Text-Zweig; Routen einmal vorab lesen |
| 4.1 P3 | Ohne laufendes PostgreSQL scheitern 28 von 126 Tests mit Docker-Stapel. Das sieht wie ein Abbruchgrund aus | Hinweis: 3.2 erneut, P3 wiederholen, kein Abbruch |
| 2.1 Attribution | Ersatzzeile „Claude Sonnet 5.5“ widerspricht „Erfinde nichts Eigenes“ und Arbeitsweise Abschnitt 4 | ohne Vorgabe keine Zeilen; 7.2 entfällt dann |
| 2.2 / 3.1 | Ein ungepushter Nachfolger von `5800cfe` löst A1 aus (`origin` ≠ `HEAD`) | muss gepusht sein |
| 6 A4, A7, „Rücknahme nach T“ | Ein Revert eines einzelnen W-Commits läuft in einen Konflikt an `WritingTextCalls` (für W2 nachgewiesen); „trägt seine Zahl selbst mit“ stimmt nicht | A4 nach dem Commit: nicht zurücknehmen, anhalten, berichten. A7: `git revert --no-commit <sha K4>..HEAD` in einem Commit (geprüft konfliktfrei, Stand gleich K4) |
| 6, fehlende Regel | Rote P1/P3/P4/P6 oder ein Compilerfehler in K2 bis K4, T oder A hatten keine Regel | neue Regel A8; Bericht 8 nennt A1 bis A8 |
| 3.5 Nr. 7, 4.3 | Die Rauschtests wechseln: in der Gegenprobe rot `SettingsTransactionTests`, `SessionBoundaryTests` (einzeln je zweimal grün). Laufzeit 1 min 8 s statt 3 bis 8 min. Wiederkehrendes Rauschen konnte als mehrere leichte Befunde fälschlich A4 auslösen | Namen und Laufzeit angepasst, beide Klassen als Rauschen; leichte Befunde zählen je Test |
| 3.5 API-Suite | Scheitert `mkdir` der Sperre, liefen die Suiten trotzdem | Abbruch des Blocks mit `exit 1`, wenn die Sperre belegt ist |
| 5.5 Z4 | `var failed = …` wird zu `if`/`else`; die Deklaration fehlte (Z5 hatte sie) | `string? failed;` davor |
| 5.6 Statusdokument | Mit „… und `RegisterFiscalViewModel` je zweimal“ ergeben sich 9 statt 7 Query-Aufrufe. Wird „Sperrklinke bei 262“ ohne Komma gestrichen, bleibt „, ,“ stehen | Aufzählung richtig gestellt; „, Sperrklinke bei 262“ ersetzen |
| 5.6 PR-Protokoll | „Abweichung von Arbeitsweise Abschnitt 4 und 9“, im Kopf steht 2, 4 und 9 | 2, 4 und 9 |
| 5.2 K3, K4 | `Total` nach K3/K4 nicht angegeben | im Nachbau 130 bzw. 135 |
