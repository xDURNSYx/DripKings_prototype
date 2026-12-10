# agent-verify.ps1
# Verification gate for unattended DripKings runs.
# Writes one verdict line to stdout. Exit codes: 0 PASS, 1 FAIL, 2 SKIP.
#
# Exists as a script rather than an inline command on purpose: commands sent
# through a remote bridge get their PowerShell variables stripped before the
# shell sees them, which silently breaks anything using $_ or $env:.

param(
    [string]$ProjectPath = 'C:\Users\cmhcm\DripKings_prototype',
    [string]$Method      = 'DripKings.EditorTools.TabletSmokeTests.Run',
    [string]$Editor      = 'C:\Program Files\Unity\Hub\Editor\6000.3.2f1\Editor\Unity.exe'
)

# One Unity per project. If the Editor holds the lock, skip rather than fail.
if (Get-Process Unity -ErrorAction SilentlyContinue) {
    Write-Output 'SKIP_EDITOR_OPEN: Unity is running; project lock unavailable.'
    exit 2
}

$stamp   = Get-Date -Format 'yyyyMMdd-HHmmss'
$logDir  = Join-Path $ProjectPath 'Logs'
$logFile = Join-Path $logDir "agent-verify-$stamp.log"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

& $Editor -batchmode -nographics -quit -projectPath $ProjectPath `
          -executeMethod $Method -logFile $logFile | Out-Null

# Unity detaches, so wait for it rather than trusting the call to block.
Start-Sleep -Seconds 20
Get-Process Unity -ErrorAction SilentlyContinue | Wait-Process -Timeout 1800 -ErrorAction SilentlyContinue

if (-not (Test-Path $logFile)) {
    Write-Output "FAIL: no log produced at $logFile"
    exit 1
}

$errors = Select-String -Path $logFile -Pattern 'error CS' -ErrorAction SilentlyContinue
$pass   = Select-String -Path $logFile -Pattern 'DRIP_KINGS_\w+_PASS' -ErrorAction SilentlyContinue

if ($errors) {
    Write-Output "FAIL: $($errors.Count) compile error lines. Log: $logFile"
    $errors | Select-Object -First 10 -ExpandProperty Line | ForEach-Object { Write-Output "  $_" }
    exit 1
}

if (-not $pass) {
    Write-Output "FAIL: no DRIP_KINGS pass marker found. Log: $logFile"
    Get-Content $logFile -Tail 15 | ForEach-Object { Write-Output "  $_" }
    exit 1
}

Write-Output "PASS: $($pass[0].Line.Trim())"
Write-Output "Log: $logFile"
exit 0
