# Runs checks one after the other and shows what they say. Unity's own exit code is 0 even when a check fails, so this reads the log.
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Checks)
. (Join-Path $PSScriptRoot 'unity.ps1')
if (-not $Checks) { Write-Host 'Which checks? For example: Check.cmd CheckStars CheckFlight'; exit 2 }
try {
    Confirm-Assets
    Confirm-Closed
    $failed = @()
    foreach ($check in $Checks) {
        if ($check -notmatch '^Check\w+$') { throw "$check is not the name of a check." }
        $log = Join-Path $Root "Logs\checks\$check.log"
        if (Test-Path $log) { Remove-Item $log }
        Write-Host "== $check"
        $code = Invoke-Unity "Spork.EditorTools.SporkBuilder.$check" $log
        $lines = Get-Content $log | Where-Object { $_ -match '^\[Spork\]|error CS\d+|^\w*Exception|Shader error' } | Select-Object -Unique
        $lines | ForEach-Object { Write-Host $_ }
        $wrong = $lines | Where-Object { $_ -cmatch 'WRONG|FAILED|error CS\d+|Exception|Shader error' }
        $said = $lines | Where-Object { $_ -match '^\[Spork\]' }
        if ($code -ne 0 -or $wrong -or -not $said) { $failed += $check }
    }
    if ($failed) { Write-Host "FAILED: $($failed -join ', ')" -ForegroundColor Red; exit 1 }
    Write-Host "All passed: $($Checks -join ', ')" -ForegroundColor Green
    exit 0
}
catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
