<#
.SYNOPSIS
  Runs the game's own Unity tests in batch mode for this worktree and compares them with Tools/test-baseline.txt.

.DESCRIPTION
  - Only the game's test assemblies (CastleOfTheD20.Tests.EditMode / .PlayMode) run; the UnityCliBridge
    package tests are left out.
  - PlayMode skips [Category("Slow")] tests (MainPathSmokeTests and other long runs) unless -Full is given.
  - Waits while another Unity test run is going on, refuses to start if this project is open in an editor.
  - Exports the editor PlayerPrefs (the real save) to D:\Unity\_backups\save_<time>.reg before the run and
    checks afterwards, byte for byte, that CastleOfDice_SaveData is unchanged (-RestoreSave puts the old value back
    if something else changed it during the run; the changed value is kept as save_<time>_changed.bin).
  - Prints NEW FAILURES (UUDET VIRHEET), FIXED (KORJAANTUNEET) and a summary. Exit code 1 only for new
    failures (or when the run produced no results); known failures in the baseline do not fail the script.
  - -UpdateBaseline rewrites this platform's lines of the baseline with the failures of this run.

.EXAMPLE
  .\Tools\run-tests.ps1 -Platform EditMode
  .\Tools\run-tests.ps1 -Platform PlayMode            # fast set, no Slow tests
  .\Tools\run-tests.ps1 -Platform PlayMode -Full      # everything
  .\Tools\run-tests.ps1 -Platform EditMode -UpdateBaseline
  .\Tools\run-tests.ps1 -Platform PlayMode -Full -Filter AllCombatGridsPlayTests   # one class (regex on full names)
#>
param(
    [ValidateSet('EditMode', 'PlayMode')]
    [string]$Platform = 'EditMode',
    [switch]$Full,
    [switch]$UpdateBaseline,
    [string]$Filter,
    [switch]$RestoreSave,
    [string]$UnityExe = 'D:\6000.3.14f1\Editor\Unity.exe',
    [string]$BackupDir = 'D:\Unity\_backups',
    [int]$WaitMinutes = 120
)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$baselinePath = Join-Path $PSScriptRoot 'test-baseline.txt'
$assembly = "CastleOfTheD20.Tests.$Platform"
$logsDir = Join-Path $project 'Logs'
$resultsPath = Join-Path $logsDir "TestResults_$Platform.xml"
$logPath = Join-Path $logsDir "TestRun_$Platform.log"
$prefsKey = 'Software\Unity\UnityEditor\DefaultCompany\My project'
$saveValue = 'CastleOfDice_SaveData_h1923585253'

function ConvertTo-Seconds([string]$v) {
    # Unity writes durations in the machine's culture (26,74 on a Finnish Windows)
    $d = 0.0
    [void][double]::TryParse(([string]$v).Replace(',', '.'), [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$d)
    return $d
}

function Get-SaveBytes {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($prefsKey)
    if ($null -eq $key) { return $null }
    try {
        $v = $key.GetValue($saveValue)
        if ($null -eq $v) { return $null }
        if ($v -is [byte[]]) { return ,$v }
        return ,([System.Text.Encoding]::UTF8.GetBytes([string]$v))
    } finally { $key.Close() }
}

function Format-Save($bytes) {
    if ($null -eq $bytes) { return '<no save>' }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    return ([System.BitConverter]::ToString($sha.ComputeHash([byte[]]$bytes)) -replace '-', '').Substring(0, 16) + " ($($bytes.Length) bytes)"
}

function Test-SameBytes($a, $b) {
    if ($null -eq $a -or $null -eq $b) { return ($null -eq $a) -and ($null -eq $b) }
    if ($a.Length -ne $b.Length) { return $false }
    for ($i = 0; $i -lt $a.Length; $i++) { if ($a[$i] -ne $b[$i]) { return $false } }
    return $true
}
# 1) Only one test run at a time, and not while this project is open in an editor
$deadline = (Get-Date).AddMinutes($WaitMinutes)
while ($true) {
    $others = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -match '(?i)-runTests|-executeMethod' })
    if ($others.Count -eq 0) { break }
    if ((Get-Date) -gt $deadline) { Write-Host "Another Unity test or -executeMethod run is still going (pid $($others[0].ProcessId)); giving up." -ForegroundColor Red; exit 1 }
    Write-Host "Another Unity test or -executeMethod run is going (pid $($others[0].ProcessId)); waiting..." -ForegroundColor Yellow
    Start-Sleep -Seconds 30
}
$projectRx = [regex]::Escape($project.TrimEnd('\'))
$open = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -match "(?i)-projectpath\s+`"?$projectRx`"?(\s|$)" })
if ($open.Count -gt 0) { Write-Host "This project is open in Unity (pid $($open[0].ProcessId)); close it or use another worktree." -ForegroundColor Red; exit 1 }

# 2) Back up the real save
New-Item -ItemType Directory -Force $BackupDir | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$backupFile = Join-Path $BackupDir "save_$stamp.reg"
& reg.exe export "HKCU\$prefsKey" $backupFile /y | Out-Null
$saveBytesBefore = Get-SaveBytes
$saveBefore = Format-Save $saveBytesBefore
Write-Host "Save backed up to $backupFile  [$saveValue = $saveBefore]"

# 3) Run
New-Item -ItemType Directory -Force $logsDir | Out-Null
if (Test-Path $resultsPath) { Remove-Item $resultsPath -Force }
$unityArgs = @('-batchmode', '-projectPath', "`"$project`"", '-runTests', '-testPlatform', $Platform,
    '-assemblyNames', $assembly, '-testResults', "`"$resultsPath`"", '-logFile', "`"$logPath`"")
if ($Platform -eq 'PlayMode' -and -not $Full) { $unityArgs += @('-testCategory', '"!Slow"') }
if ($Filter) { $unityArgs += @('-testFilter', "`"$Filter`"") }
Write-Host "Running $assembly$(if ($Platform -eq 'PlayMode' -and -not $Full) { ' (without Slow)' }) ..."
$watch = [System.Diagnostics.Stopwatch]::StartNew()
$proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
$watch.Stop()
$wall = $watch.Elapsed

$saveBytesAfter = Get-SaveBytes
$saveAfter = Format-Save $saveBytesAfter
$saveOk = Test-SameBytes $saveBytesBefore $saveBytesAfter
if ($saveOk) {
    Write-Host "Save check: byte for byte unchanged [$saveAfter]" -ForegroundColor Green
} else {
    # Tests never write the real slot (TestSaveIsolation), so a change came from elsewhere (another run, the open editor)
    $changedFile = Join-Path $BackupDir "save_${stamp}_changed.bin"
    if ($null -ne $saveBytesAfter) { [System.IO.File]::WriteAllBytes($changedFile, [byte[]]$saveBytesAfter) }
    if ($RestoreSave -and $null -ne $saveBytesBefore) {
        $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($prefsKey, $true)
        $key.SetValue($saveValue, [byte[]]$saveBytesBefore, [Microsoft.Win32.RegistryValueKind]::Binary)
        $key.Close()
    }    $restored = Format-Save (Get-SaveBytes)
    Write-Host "Save check: CHANGED during the run! before [$saveBefore] after [$saveAfter]. Now [$restored]$(if ($RestoreSave) { ' (restored the value from before the run)' } else { '; not restored: rerun with -RestoreSave or import ' + $backupFile }). The changed value is kept in $changedFile." -ForegroundColor Red
}
if (-not (Test-Path $resultsPath)) {
    Write-Host "No results ($resultsPath); Unity exit code $($proc.ExitCode). Log tail:" -ForegroundColor Red
    if (Test-Path $logPath) { Get-Content $logPath -Tail 40 }
    exit 1
}

# 4) Read the results
[xml]$xml = Get-Content $resultsPath -Raw
$cases = @($xml.SelectNodes('//test-case'))
$all = @{}
foreach ($c in $cases) { $all[$c.fullname] = $c.result }
$failed = @($cases | Where-Object { $_.result -eq 'Failed' } | ForEach-Object { $_.fullname } | Sort-Object -Unique)
$passed = @($cases | Where-Object { $_.result -eq 'Passed' }).Count
$skipped = @($cases | Where-Object { $_.result -eq 'Skipped' -or $_.result -eq 'Inconclusive' }).Count

$baseline = @()
if (Test-Path $baselinePath) {
    $baseline = @(Get-Content $baselinePath | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
}
$known = @($baseline | Where-Object { $all.ContainsKey($_) })    # baseline lines that belong to this run
$new = @($failed | Where-Object { $known -notcontains $_ })
$fixed = @($known | Where-Object { $all[$_] -eq 'Passed' })
$stillKnown = @($failed | Where-Object { $known -contains $_ })

Write-Host ''
Write-Host "UUDET VIRHEET (new failures): $($new.Count)" -ForegroundColor $(if ($new.Count) { 'Red' } else { 'Green' })
foreach ($n in $new) {
    $c = $cases | Where-Object { $_.fullname -eq $n } | Select-Object -First 1
    $msg = ''
    $node = $c.SelectSingleNode('failure/message')
    if ($node) { $msg = ($node.InnerText.Trim() -split "`n")[0].Trim() }
    Write-Host "  $n"
    if ($msg) { Write-Host "      $msg" -ForegroundColor DarkGray }
}
Write-Host "KORJAANTUNEET (fixed since baseline): $($fixed.Count)" -ForegroundColor Cyan
foreach ($f in $fixed) { Write-Host "  $f" }
Write-Host "Tunnetut virheet (known, still failing): $($stillKnown.Count)"
foreach ($k in $stillKnown) { Write-Host "  $k" -ForegroundColor DarkGray }

Write-Host ''
Write-Host "Slowest tests:"
$cases | Sort-Object { ConvertTo-Seconds $_.duration } -Descending | Select-Object -First 8 |
    ForEach-Object { Write-Host ("  {0,7:N1} s  {1}" -f (ConvertTo-Seconds $_.duration), $_.fullname) }

$total = $cases.Count
Write-Host ''
Write-Host ("Yhteenveto {0}: {1}/{2} passed, {3} failed ({4} new, {5} known), {6} skipped. Run {7:N0} s (Unity wall time {8:mm\:ss})." -f `
    $Platform, $passed, $total, $failed.Count, $new.Count, $stillKnown.Count, $skipped, (ConvertTo-Seconds $xml.'test-run'.duration), $wall)
Write-Host "Results: $resultsPath  Log: $logPath"

# 5) Baseline update: keep the other platform's lines, replace this run's
if ($UpdateBaseline) {
    $header = @('# Known failing tests (full NUnit names), one per line. Tools/run-tests.ps1 reports only failures not listed here.',
        '# Rewrite with: .\Tools\run-tests.ps1 -Platform <EditMode|PlayMode> [-Full] -UpdateBaseline')
    $existing = @()
    if (Test-Path $baselinePath) { $existing = @(Get-Content $baselinePath | Where-Object { $_.Trim().StartsWith('#') }) }
    if ($existing.Count -gt 0) { $header = $existing }
    $keep = @($baseline | Where-Object { -not $all.ContainsKey($_) })
    $lines = $header + (@($keep + $failed) | Sort-Object -Unique)
    [System.IO.File]::WriteAllLines($baselinePath, [string[]]$lines)
    Write-Host "Baseline updated: $baselinePath ($($failed.Count) failures of this run)" -ForegroundColor Cyan
}

if (-not $saveOk) { Write-Host 'WARNING: the real save changed during the run.' -ForegroundColor Red }
if ($new.Count -gt 0) { exit 1 }
exit 0
