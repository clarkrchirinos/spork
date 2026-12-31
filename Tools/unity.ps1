# Shared by play.ps1 and check.ps1: finds the right Unity and makes sure the project can be opened.
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot

function Find-Unity {
    $line = Select-String -Path (Join-Path $Root 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion: (\S+)'
    $version = $line.Matches[0].Groups[1].Value
    $own = Join-Path $Root 'unity-path.txt'
    $places = @()
    if (Test-Path $own) { $places += (Get-Content $own -TotalCount 1).Trim() }
    if ($env:UNITY_EXE) { $places += $env:UNITY_EXE }
    $places += "$env:ProgramFiles\Unity\Hub\Editor\$version\Editor\Unity.exe"
    foreach ($drive in (Get-PSDrive -PSProvider FileSystem)) { $places += "$($drive.Root)$version\Editor\Unity.exe" }
    foreach ($place in $places) { if ($place -and (Test-Path $place)) { return $place } }
    throw "Unity $version was not found. Install it with Unity Hub, or copy unity-path.example.txt to unity-path.txt and write there where your Unity.exe is."
}

# Pictures and sounds are in Git LFS. Without it there are only small text files in their place.
function Confirm-Assets {
    $sample = Join-Path $Root 'Assets\Spork\Art\Menu\Icon.png'
    if ((Get-Item $sample).Length -gt 1000) { return }
    Write-Host 'The pictures and sounds are missing. Fetching them with Git LFS...'
    git -C $Root lfs install --local
    git -C $Root lfs pull
    if ((Get-Item $sample).Length -le 1000) { throw 'Git LFS could not fetch the pictures and sounds. Install it from https://git-lfs.com and run "git lfs pull".' }
}

# Unity opens a project only once at a time.
function Confirm-Closed {
    $lock = Join-Path $Root 'Temp\UnityLockfile'
    if (-not (Test-Path $lock)) { return }
    try { $file = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $file.Close() }
    catch { throw 'This project is open in Unity. Close it first, or press Play in Unity instead.' }
}

# Runs one editor method without a window. Never add -nographics: it turns every picture blank.
function Invoke-Unity([string]$Method, [string]$Log) {
    $unity = Find-Unity
    New-Item -ItemType Directory -Force (Split-Path -Parent $Log) | Out-Null
    $run = Start-Process $unity -PassThru -ArgumentList @('-batchmode', '-quit', '-projectPath', "`"$Root`"", '-executeMethod', $Method, '-logFile', "`"$Log`"")
    # (Reading the handle keeps the exit code.)
    $null = $run.Handle
    try { $run.PriorityClass = 'BelowNormal' } catch { }
    $run.WaitForExit()
    return $run.ExitCode
}
