# agent-verify.ps1
# Verification gate for unattended DripKings runs.
# Writes one verdict line to stdout. Exit codes: 0 PASS, 1 FAIL, 2 SKIP.
#
# Exists as a script rather than an inline command on purpose: commands sent
# through a remote bridge get their PowerShell variables stripped before the
# shell sees them, which silently breaks anything using $_ or $env:.
#
# What a PASS means here, and did not before 2026-12-11: Unity reported return
# code zero, the log carries no 'error CS' line and no DRIP_KINGS_*_FAIL marker,
# and every suite the runner declared it would run logged its own
# DRIP_KINGS_<name>_PASS. The previous version returned PASS on the first marker
# it found - the clock suite's, logged before the seven suites behind it had run
# - never grepped for _FAIL, never read an exit code, and threw Unity's stdout
# and stderr away. Seven suites could fail under a green gate, and every PASS on
# the queue written before this date rests on that.

param(
    [string]$ProjectPath    = 'C:\Users\cmhcm\DripKings_prototype',
    [string]$Method         = 'DripKings.EditorTools.TabletSmokeTests.Run',
    [string]$Editor         = 'C:\Program Files\Unity\Hub\Editor\6000.3.2f1\Editor\Unity.exe',
    [int]   $TimeoutSeconds = 2400,
    # Judge an existing Unity log instead of launching the Editor. The point of it
    # is that this script's verdict can be checked against a known log - a clean
    # one, or one broken on purpose - in a second rather than in three minutes, so
    # a change to the gate can be tested rather than trusted.
    [string]$JudgeLog       = ''
)

# Floor for the suite roster. The runner logs its own list as
# DRIP_KINGS_SUITES_EXPECTED and the gate requires the union of that and this,
# so a suite added in C# is enforced here without this file being edited, and a
# missing or truncated declaration can only add to this list, never shrink it.
$FallbackSuites = @(
    'CLOCK', 'CUSTOMERS', 'DEMAND', 'METRICS',
    'TUNING', 'CLASSIFIEDS', 'MVP_SMOKE', 'TABLET'
)

if ($JudgeLog) {
    $logFile  = $JudgeLog
    $errFile  = "$JudgeLog.stderr.txt"
    $procExit = $null
}
else {

# One Unity per project. If the Editor holds the lock, skip rather than fail.
if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Write-Output 'SKIP_EDITOR_OPEN: Unity is running; project lock unavailable.'
    exit 2
}

$stamp   = Get-Date -Format 'yyyyMMdd-HHmmss'
$logDir  = Join-Path $ProjectPath 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$logFile = Join-Path $logDir "agent-verify-$stamp.log"
$outFile = Join-Path $logDir "agent-verify-$stamp.stdout.txt"
$errFile = Join-Path $logDir "agent-verify-$stamp.stderr.txt"

$unityArgs = @(
    '-batchmode', '-nographics', '-quit',
    '-projectPath', $ProjectPath,
    '-executeMethod', $Method,
    '-logFile', $logFile
)

# Start-Process holds a handle, so the exit code survives the wait, and Unity's
# own streams land in files instead of being piped to Out-Null.
$proc = Start-Process -FilePath $Editor -ArgumentList $unityArgs -PassThru `
                      -RedirectStandardOutput $outFile -RedirectStandardError $errFile

# Touching the handle is what keeps ExitCode readable after the process exits.
try { $null = $proc.Handle } catch { }

if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    Get-Process Unity -ErrorAction SilentlyContinue |
        Stop-Process -Force -ErrorAction SilentlyContinue
    Write-Output "FAIL: Unity did not exit within $TimeoutSeconds seconds. Log: $logFile"
    exit 1
}

$procExit = $null
try { $procExit = $proc.ExitCode } catch { }

# Unity has been seen to hand a batch run to a second process. If one is still
# alive, the code above belongs to the launcher rather than to the run, so it is
# discarded and the log's own reported code is relied on instead.
if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Get-Process Unity -ErrorAction SilentlyContinue |
        Wait-Process -Timeout $TimeoutSeconds -ErrorAction SilentlyContinue
    $procExit = $null
}

} # end of the launch branch

if (-not (Test-Path $logFile)) {
    Write-Output "FAIL: no log produced at $logFile"
    exit 1
}

$log = @(Get-Content -Path $logFile -ErrorAction SilentlyContinue)
if ($log.Count -eq 0) {
    Write-Output "FAIL: log is empty at $logFile"
    exit 1
}

# Unity prints its own return code as it leaves. That line is readable whether
# or not the process this script waited on was the one that ran the suites.
$loggedExit = $null
$exitLine = $log | Select-String -Pattern 'terminate with return code (-?\d+)' |
            Select-Object -Last 1
if ($exitLine) { $loggedExit = [int]$exitLine.Matches[0].Groups[1].Value }

$compileErrors = @($log | Select-String -Pattern 'error CS')
$failMarkers   = @($log | Select-String -Pattern 'DRIP_KINGS_\w+_FAIL')

$required = $FallbackSuites
$declared = $log | Select-String -Pattern 'DRIP_KINGS_SUITES_EXPECTED:\s*(.+)$' |
            Select-Object -First 1
if ($declared) {
    $names = $declared.Matches[0].Groups[1].Value -split '[,\s]+' |
             Where-Object { $_ -ne '' }
    $required = @(($FallbackSuites + $names) | Select-Object -Unique)
}

$seen = @{}
foreach ($hit in @($log | Select-String -Pattern 'DRIP_KINGS_(\w+)_PASS')) {
    $seen[$hit.Matches[0].Groups[1].Value] = $hit.Line.Trim()
}
$missing = @($required | Where-Object { -not $seen.ContainsKey($_) })

# Every reason to fail is collected, so one run reports all of them rather than
# stopping at the first and hiding the rest behind a second gate run.
$problems = @()
if ($null -ne $procExit   -and $procExit   -ne 0) { $problems += "Unity exit code $procExit" }
if ($null -ne $loggedExit -and $loggedExit -ne 0) { $problems += "Unity reported return code $loggedExit" }
if ($null -eq $procExit   -and $null -eq $loggedExit) { $problems += 'no exit code from Unity' }
if ($compileErrors.Count) { $problems += "$($compileErrors.Count) 'error CS' line(s)" }
if ($failMarkers.Count)   { $problems += "$($failMarkers.Count) DRIP_KINGS _FAIL marker(s)" }
if ($missing.Count)       { $problems += "missing suite marker(s): $($missing -join ', ')" }

if ($problems.Count) {
    Write-Output ('FAIL: ' + ($problems -join '; ') + ". Log: $logFile")
    foreach ($hit in ($failMarkers   | Select-Object -First 10)) { Write-Output "  $($hit.Line.Trim())" }
    foreach ($hit in ($compileErrors | Select-Object -First 10)) { Write-Output "  $($hit.Line.Trim())" }
    if ($missing.Count -and -not $compileErrors.Count) {
        Get-Content $logFile -Tail 15 | ForEach-Object { Write-Output "  $_" }
    }
    if ((Test-Path $errFile) -and (Get-Item $errFile).Length -gt 0) {
        Write-Output "  stderr tail ($errFile):"
        Get-Content $errFile -Tail 5 | ForEach-Object { Write-Output "    $_" }
    }
    exit 1
}

$codeNote = 'exit code unavailable'
if ($null -ne $loggedExit)   { $codeNote = "return code $loggedExit" }
elseif ($null -ne $procExit) { $codeNote = "exit code $procExit" }

Write-Output "PASS: $($required.Count) suites, $codeNote, no 'error CS', no _FAIL markers."
foreach ($name in $required) { Write-Output "  $($seen[$name])" }
Write-Output "Log: $logFile"
exit 0
