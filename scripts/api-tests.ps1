# Führt die API-Tests lokal in zwei Prozessen nebeneinander aus, jeder mit eigenem PostgreSQL-Container:
# - "alone": die Klassen, die für sich laufen müssen (Abgleich und Zählungen, siehe SyncAlone und BookingCheckAlone). Im Prozess der
#   übrigen Tests kämen sie erst nach allen anderen an die Reihe; im eigenen Prozess laufen sie daneben (rund 2,5 Minuten, wenig Last).
# - alle übrigen Klassen in -Groups Teilen (Standard 1), nach der Laufzeit des letzten Laufs (api-tests-*.trx) verteilt.
#   Mehr Teile lohnen auf einem Rechner mit 32 GB nicht: Ein Prozess belegt bis zu 7 GB, fünf Prozesse liefen langsamer als einer.
# Vorher bauen: dotnet build AispaStudio.slnx -c Release. Protokolle und Ergebnisdateien landen in .test-logs.
# Die CI nutzt weiter scripts/api-tests.sh (ein Job je Gruppe).
param([ValidateRange(1, 8)][int]$Groups = 1)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$logs = Join-Path $root '.test-logs'
$prefix = 'AispaStudio.Api.Tests.'
$alone = 'SyncTests', 'ChangeLogTests', 'CustomerAnonymizeSyncTests', 'BookingCheckSpeedTests', 'CommandCounterTests' | ForEach-Object { "$prefix$_" }
$exe = Join-Path $root 'tests/AispaStudio.Api.Tests/bin/Release/net11.0/AispaStudio.Api.Tests.exe'
if (-not (Test-Path $exe)) { throw "Nicht gebaut: $exe" }

New-Item -ItemType Directory -Force $logs | Out-Null
$classes = @(& $exe -list classes -noLogo -noColor | Where-Object { $_ -like "$prefix*" } | Sort-Object -Unique)
if ($classes.Count -eq 0) { throw 'Keine API-Tests gefunden.' }
$missing = @($alone | Where-Object { $_ -notin $classes })
if ($missing.Count -gt 0) { throw "Klasse der Allein-Gruppe fehlt: $($missing -join ', ')" }

# Sekunden je Klasse aus dem letzten Lauf.
$seconds = @{}
foreach ($file in Get-ChildItem $logs -Filter 'api-tests-*.trx' -ErrorAction SilentlyContinue) {
    try { [xml]$trx = Get-Content $file.FullName -Raw } catch { continue }
    foreach ($result in $trx.TestRun.Results.UnitTestResult) {
        $method = ($result.testName -split '\(')[0]
        $name = $method.Substring(0, $method.LastIndexOf('.'))
        $seconds[$name] = [double]$seconds[$name] + ([timespan]$result.duration).TotalSeconds
    }
}

$parts = [ordered]@{ alone = @($alone) }
$rest = @($classes | Where-Object { $_ -notin $alone })
$load = [double[]]::new($Groups)
$groupsOfRest = @(0..($Groups - 1) | ForEach-Object { , [Collections.Generic.List[string]]::new() })
# Die längsten zuerst, jeweils in die bisher kürzeste Gruppe.
foreach ($name in $rest | Sort-Object { if ($seconds.ContainsKey($_)) { - $seconds[$_] } else { -5 } }, { $_ }) {
    $index = 0
    for ($i = 1; $i -lt $Groups; $i++) { if ($load[$i] -lt $load[$index]) { $index = $i } }
    $groupsOfRest[$index].Add($name)
    $load[$index] += if ($seconds.ContainsKey($name)) { $seconds[$name] } else { 5 }
}
foreach ($index in 0..($Groups - 1)) { $parts["rest$index"] = @($groupsOfRest[$index]) }

Get-ChildItem $logs -Filter 'api-tests-*' | Remove-Item -Force
$runs = foreach ($part in $parts.GetEnumerator()) {
    $log = Join-Path $logs "api-tests-$($part.Key).log"
    $filter = ($part.Value | ForEach-Object { "-class `"$_`"" }) -join ' '
    $process = Start-Process $exe -PassThru -NoNewWindow -WorkingDirectory $root -RedirectStandardOutput $log -RedirectStandardError "$log.err" `
        -ArgumentList "$filter -noLogo -noColor -result-trx `"$(Join-Path $logs "api-tests-$($part.Key).trx")`""
    # Handle merken, sonst liefert ExitCode unter Windows nach dem Ende nichts.
    $null = $process.Handle
    [pscustomobject]@{ Name = $part.Key; Process = $process; Log = $log; Watch = [Diagnostics.Stopwatch]::StartNew() }
}

$failed = 0
foreach ($run in $runs) {
    $run.Process.WaitForExit()
    $summary = Select-String -Path $run.Log -Pattern '\bTotal: \d+' | ForEach-Object { $_.Line.Trim() }
    "$($run.Name): $summary"
    if ($run.Process.ExitCode -ne 0) {
        $failed++
        "Rot: $($run.Log)"
        Select-String -Path $run.Log -Pattern '\[FAIL\]' | ForEach-Object { '  ' + $_.Line.Trim() }
    }
}

exit $failed
