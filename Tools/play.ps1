# Makes the Windows game if the project has changed since the last time, and starts it. See README.md.
param([string]$What = 'game')
. (Join-Path $PSScriptRoot 'unity.ps1')
# What the game is made from: the commit, and everything changed since. (Taken after making it, for Unity itself changes some settings then.)
function Get-Fingerprint {
    $parts = @(git -C $Root rev-parse HEAD) + @(git -C $Root diff HEAD -- Assets Packages ProjectSettings)
    foreach ($new in @(git -C $Root ls-files --others --exclude-standard -- Assets Packages ProjectSettings)) {
        $file = Get-Item -LiteralPath (Join-Path $Root $new) -ErrorAction SilentlyContinue
        if ($file) { $parts += "$new $($file.Length) $($file.LastWriteTimeUtc.Ticks)" }
    }
    $bytes = [Text.Encoding]::UTF8.GetBytes($parts -join "`n")
    return [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace("-", "")
}

try {
    Confirm-Assets
    if ($What -eq 'editor') {
        Start-Process (Find-Unity) -ArgumentList @('-projectPath', "`"$Root`"")
        Write-Host 'Unity is opening the project. The first time takes several minutes. Then press Play at the top.'
        exit 0
    }
    $game = Join-Path $Root 'Builds\Windows\Odd Breed.exe'
    $mark = Join-Path $Root 'Builds\Windows\built-from.txt'
    $now = Get-Fingerprint
    $old = if (Test-Path $mark) { (Get-Content $mark -TotalCount 1).Trim() } else { '' }
    if (-not (Test-Path $game) -or $old -ne $now) {
        Confirm-Closed
        Write-Host 'Making the game. The first time takes several minutes, later much less...'
        $log = Join-Path $Root 'Logs\build.log'
        $code = Invoke-Unity 'Spork.EditorTools.SporkWindows.Build' $log
        if ($code -ne 0 -or -not (Test-Path $game)) { throw "The game could not be made (exit code $code). Look at the end of $log" }
        Set-Content -Path $mark -Value (Get-Fingerprint) -Encoding ascii
    }
    Start-Process $game
}
catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
