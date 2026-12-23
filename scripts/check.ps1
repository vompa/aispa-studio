# Die eine Prüfkette (ADR 0126): Release-Build, dann nebeneinander Format, Skripttests, Web-Kette, API-Tests und die Tests der Windows-App
# ohne Ansichtstests, zuletzt die Ansichtstests. Die API-Tests warten viel auf die Datenbank und lassen Platz für die kurzen
# Schritte; die Ansichtstests lasten den Rechner mit zwölf Prozessen aus und laufen deshalb für sich.
# Gibt je Schritt Dauer und Exitcode aus, bricht nach der ersten roten Stufe ab und meldet am Ende die Gesamtzeit gegen das Budget.
# Protokolle je Schritt in .test-logs/check. Aufruf im Hauptordner: pwsh scripts/check.ps1 [-From <Schritt>]
param([ValidateSet('build', 'format', 'scripts', 'web', 'api', 'desktop', 'views')][string]$From = 'build')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$logs = Join-Path $root '.test-logs/check'
$budgetMinutes = 15
New-Item -ItemType Directory -Force $logs | Out-Null

# Jeder Schritt ist eine Befehlszeile für eine eigene PowerShell; ein Exitcode ungleich 0 heißt rot.
$web = "Set-Location web; foreach (`$s in 'gen:api','format:check','lint','typecheck','knip:check','test','build','check:bundle') { npm run `$s; if (`$LASTEXITCODE -ne 0) { Write-Output ""npm run `$s ist rot""; exit 1 } }"
$stages = @(
    [ordered]@{ build = 'dotnet build AispaStudio.slnx -c Release; exit $LASTEXITCODE' },
    [ordered]@{
        format  = 'dotnet format AispaStudio.slnx --verify-no-changes --no-restore; exit $LASTEXITCODE'
        scripts = 'python -X utf8 -m unittest discover scripts/tests; exit $LASTEXITCODE'
        web     = $web
        api     = '& scripts/api-tests.ps1; exit $LASTEXITCODE'
        desktop = "dotnet test --project tests/AispaStudio.Desktop.Tests -c Release --no-build -- --filter-not-class 'AispaStudio.Desktop.Tests.ViewTests'; exit `$LASTEXITCODE"
    },
    [ordered]@{ views = '& scripts/view-tests.ps1; exit $LASTEXITCODE' }
)

$total = [Diagnostics.Stopwatch]::StartNew()
$failed = @()
$started = $false
foreach ($stage in $stages) {
    if ($stage.Contains($From)) { $started = $true }
    if (-not $started) { continue }
    $runs = foreach ($name in $stage.Keys) {
        $log = Join-Path $logs "$name.log"
        $process = Start-Process pwsh -PassThru -NoNewWindow -WorkingDirectory $root -RedirectStandardOutput $log -RedirectStandardError "$log.err" `
            -ArgumentList '-NoProfile', '-Command', $stage[$name]
        # Handle merken, sonst liefert ExitCode unter Windows nach dem Ende nichts.
        $null = $process.Handle
        [pscustomobject]@{ Name = $name; Process = $process; Log = $log; Watch = [Diagnostics.Stopwatch]::StartNew() }
    }
    while ($pending = @($runs | Where-Object { $_.Watch.IsRunning })) {
        foreach ($run in $pending | Where-Object { $_.Process.HasExited }) {
            $run.Watch.Stop()
            '{0,-8} {1,6:N0} s  Exitcode {2}' -f $run.Name, $run.Watch.Elapsed.TotalSeconds, $run.Process.ExitCode
            if ($run.Process.ExitCode -ne 0) { $failed += $run }
        }
        Start-Sleep -Milliseconds 500
    }
    if ($failed) { break }
}

$minutes = $total.Elapsed.TotalMinutes
'{0,-8} {1,6:N1} min (Budget {2} min)' -f 'gesamt', $minutes, $budgetMinutes
if ($failed) {
    foreach ($run in $failed) { "Rot: $($run.Name), Protokoll $($run.Log)" }
    exit 1
}
if ($From -eq 'build' -and $minutes -gt $budgetMinutes) {
    'Grün, aber über dem Budget.'
    exit 3
}
exit 0
