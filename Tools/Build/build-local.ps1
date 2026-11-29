<#
.SYNOPSIS
    Local play builds (Windows and/or universal macOS), then publishes them to the woodcasa share.

.DESCRIPTION
    Runs Unity in batch mode with BuildCommands.BuildWindows / BuildCommands.BuildMac, one platform
    after the other, into Builds\Windows and Builds\macOS. Logs go to Logs\build-<platform>-<time>.log.
    When every requested build succeeds it runs publish-latest.ps1, which zips them into
    D:\woodcasa-files\MusicTowers\latest (skip that with -NoPublish).

    Unity must not have this project open. The editor version comes from ProjectSettings\ProjectVersion.txt.

.EXAMPLE
    .\Tools\Build\build-local.ps1
.EXAMPLE
    .\Tools\Build\build-local.ps1 -Platform Windows -NoPublish
#>
[CmdletBinding()]
param(
    [ValidateSet('Windows', 'macOS')]
    [string[]] $Platform = @('Windows', 'macOS'),

    [switch] $NoPublish,

    [string] $UnityPath,

    # Passed through to publish-latest.ps1.
    [string] $Destination = 'D:\woodcasa-files\MusicTowers\latest'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not $UnityPath) {
    $versionLine = Get-Content (Join-Path $repo 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -like 'm_EditorVersion:*' }
    $version = ($versionLine -split ':', 2)[1].Trim()
    $UnityPath = "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
}
if (-not (Test-Path -LiteralPath $UnityPath)) { throw "Unity not found at $UnityPath (pass -UnityPath)." }

# Unity refuses to open a project another editor has open; say so up front instead of failing deep in a log.
$repoPattern = [regex]::Escape($repo.TrimEnd('\'))
$open = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
    Where-Object { $_.CommandLine -match "-projectPath\s+`"?$repoPattern`"?(\s|$)" }
if ($open) { throw "Unity already has this project open (PID $($open.ProcessId -join ', ')). Close it first." }

$logs = Join-Path $repo 'Logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmm'

$targets = @{
    Windows = @{ BuildTarget = 'Win64'; Method = 'BuildCommands.BuildWindows' }
    macOS   = @{ BuildTarget = 'OSXUniversal'; Method = 'BuildCommands.BuildMac' }
}

foreach ($name in $Platform) {
    $t = $targets[$name]
    $log = Join-Path $logs "build-$name-$stamp.log"
    Write-Host "[build] $name -> Builds\$name (log: $log)"
    $started = Get-Date
    $unityArgs = @('-batchmode', '-quit', '-projectPath', "`"$repo`"", '-buildTarget', $t.BuildTarget,
              '-executeMethod', $t.Method, '-logFile', "`"$log`"")
    $proc = Start-Process -FilePath $UnityPath -ArgumentList $unityArgs -PassThru -Wait -NoNewWindow
    $minutes = [math]::Round(((Get-Date) - $started).TotalMinutes, 1)
    $result = Select-String -LiteralPath $log -Pattern '^Build (Succeeded|Failed)' -ErrorAction SilentlyContinue | Select-Object -Last 1
    if ($proc.ExitCode -ne 0) {
        throw "$name build failed (exit $($proc.ExitCode), $minutes min). See $log"
    }
    Write-Host "[build] $name done in $minutes min. $(if ($result) { $result.Line })"
}

if ($NoPublish) {
    Write-Host '[build] Skipping publish (-NoPublish).'
    return
}
& (Join-Path $PSScriptRoot 'publish-latest.ps1') -Platform $Platform -Destination $Destination
