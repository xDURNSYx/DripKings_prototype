# Prune old build folders, keeping the newest N (default 2).
#   powershell -NoProfile -ExecutionPolicy Bypass -File Tools\prune-builds.ps1
#   ... -KeepNewest 4          keep more
#   ... -DryRun                list what would go, remove nothing
#
# Builds/ is gitignored, so nothing here is recoverable from git. A pruned build is
# remade by rebuilding from source, which is the only reason this is safe to run.
# Keep the logic in a file: $ variables are stripped when a command is sent over the
# remote bridge, so an inline version of this silently does the wrong thing.
param(
    [Parameter()] [int] $KeepNewest = 2,
    [Parameter()] [switch] $DryRun
)

$ErrorActionPreference = 'Stop'
$keepN = [int] $KeepNewest
if ($keepN -lt 1) { Write-Output 'KeepNewest must be at least 1.'; exit 1 }

$root = Join-Path (Split-Path -Parent $PSScriptRoot) 'Builds'
if (-not (Test-Path -LiteralPath $root)) { Write-Output 'No Builds folder.'; exit 0 }

$all = @(Get-ChildItem -LiteralPath $root -Directory | Sort-Object LastWriteTime -Descending)
$keep = @($all | Select-Object -First $keepN)
$drop = @($all | Select-Object -Skip $keepN)

function SizeGb($dirs) {
    $sum = 0
    foreach ($d in $dirs) {
        $m = Get-ChildItem -LiteralPath $d.FullName -Recurse -File -ErrorAction SilentlyContinue |
             Measure-Object -Property Length -Sum
        if ($m.Sum) { $sum += $m.Sum }
    }
    return [math]::Round($sum / 1GB, 2)
}

Write-Output ('Keeping {0} of {1}:' -f $keep.Count, $all.Count)
foreach ($d in $keep) { Write-Output ('  ' + $d.Name) }
Write-Output ('Removing {0}, {1} GB:' -f $drop.Count, (SizeGb $drop))
foreach ($d in $drop) { Write-Output ('  ' + $d.Name) }

if ($DryRun) { Write-Output 'Dry run: nothing removed.'; exit 0 }

$failed = 0
foreach ($d in $drop) {
    Remove-Item -LiteralPath $d.FullName -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $d.FullName) { $failed++; Write-Output ('  FAILED: ' + $d.Name) }
}

$left = @(Get-ChildItem -LiteralPath $root -Directory)
Write-Output ('Done. {0} folders left, {1} GB. Failures: {2}' -f $left.Count, (SizeGb $left), $failed)
if ($failed -gt 0) { exit 1 }
exit 0
