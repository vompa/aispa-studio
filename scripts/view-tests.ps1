# Führt die ViewTests in mehreren Prozessen aus: Eine Sitzung hat nur einen Oberflächen-Thread, also geht parallel nur über Prozesse.
# Vorher bauen: dotnet build tests/AispaStudio.Desktop.Tests -c Release. Protokolle und Ergebnisdateien landen in .test-logs.
# Die Testmethoden werden nach der Laufzeit des letzten Laufs (view-tests-*.trx) gleichmäßig auf die Prozesse verteilt; ohne Messung zählt jede gleich.
# Mit -Group 0..(Groups-1) läuft nur diese Gruppe im Vordergrund, Ausgabe auf der Konsole (CI: ein Job je Gruppe, dort ohne Messung).
param([ValidateRange(1, 32)][int]$Groups = 12, [ValidateRange(-1, 31)][int]$Group = -1)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$logs = Join-Path $root '.test-logs'
$class = 'AispaStudio.Desktop.Tests.ViewTests'
$exe = Join-Path $root 'tests/AispaStudio.Desktop.Tests/bin/Release/net11.0/AispaStudio.Desktop.Tests.exe'
if (-not (Test-Path $exe)) { throw "Nicht gebaut: $exe" }
if ($Group -ge $Groups) { throw "Gruppe $Group gibt es bei $Groups Gruppen nicht." }

New-Item -ItemType Directory -Force $logs | Out-Null
$methods = @(& $exe -class $class -list methods -noLogo -noColor | Where-Object { $_ -like "$class.*" } | Sort-Object -Unique)
if ($methods.Count -eq 0) { throw 'Keine ViewTests gefunden.' }

# Sekunden je Methode aus dem letzten Lauf; Datenfälle einer Methode zählen zusammen.
$seconds = @{}
foreach ($file in Get-ChildItem $logs -Filter 'view-tests-*.trx' -ErrorAction SilentlyContinue) {
    try { [xml]$trx = Get-Content $file.FullName -Raw } catch { continue }
    foreach ($result in $trx.TestRun.Results.UnitTestResult) {
        $name = ($result.testName -split '\(')[0]
        $seconds[$name] = [double]$seconds[$name] + ([timespan]$result.duration).TotalSeconds
    }
}

# Die längsten zuerst, jeweils in die bisher kürzeste Gruppe.
$load = [double[]]::new($Groups)
$parts = 0..($Groups - 1) | ForEach-Object { , [Collections.Generic.List[string]]::new() }
foreach ($method in $methods | Sort-Object { if ($seconds.ContainsKey($_)) { - $seconds[$_] } else { -1.5 } }, { $_ }) {
    $index = 0
    for ($i = 1; $i -lt $Groups; $i++) { if ($load[$i] -lt $load[$index]) { $index = $i } }
    $parts[$index].Add($method)
    $load[$index] += if ($seconds.ContainsKey($method)) { $seconds[$method] } else { 1.5 }
}

function Get-Arguments([int]$index, [string]$trx) {
    $filter = ($parts[$index] | ForEach-Object { "-method `"$_`"" }) -join ' '
    $result = if ($trx) { " -result-trx `"$trx`"" } else { '' }
    "$filter -noLogo -noColor$result"
}

if ($Group -ge 0) {
    # Windows nimmt höchstens 32.767 Zeichen je Befehlszeile: Eine große Gruppe (CI: vier Gruppen) läuft deshalb in mehreren Aufrufen nacheinander.
    $chunks = [Collections.Generic.List[string]]::new()
    $line = ''
    foreach ($method in $parts[$Group]) {
        $argument = "-method `"$method`""
        if ($line.Length + $argument.Length -gt 24000) { $chunks.Add($line); $line = '' }
        $line = "$line $argument".Trim()
    }
    if ($line) { $chunks.Add($line) }
    $failed = 0
    foreach ($chunk in $chunks) {
        $process = Start-Process $exe -PassThru -NoNewWindow -WorkingDirectory $root -ArgumentList "$chunk -noLogo -noColor"
        $null = $process.Handle
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { $failed++ }
    }
    exit $failed
}

Get-ChildItem $logs -Filter 'view-tests-*' | Remove-Item -Force
$runs = foreach ($index in 0..($Groups - 1)) {
    $log = Join-Path $logs "view-tests-$index.log"
    $process = Start-Process $exe -PassThru -NoNewWindow -WorkingDirectory $root -RedirectStandardOutput $log -RedirectStandardError "$log.err" `
        -ArgumentList (Get-Arguments $index (Join-Path $logs "view-tests-$index.trx"))
    # Handle merken, sonst liefert ExitCode unter Windows nach dem Ende nichts.
    $null = $process.Handle
    [pscustomobject]@{ Process = $process; Log = $log }
}

$failed = 0
foreach ($run in $runs) {
    $run.Process.WaitForExit()
    Select-String -Path $run.Log -Pattern '^\s*Total: \d+' | ForEach-Object { $_.Line.Trim() }
    if ($run.Process.ExitCode -ne 0) {
        $failed++
        "Rot: $($run.Log)"
        Select-String -Path $run.Log -Pattern '\[FAIL\]' | ForEach-Object { '  ' + $_.Line.Trim() }
    }
}

exit $failed
