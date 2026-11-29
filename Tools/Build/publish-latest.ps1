<#
.SYNOPSIS
    Publishes the newest local play builds to the woodcasa share, one zip per platform.

.DESCRIPTION
    Replaces the contents of the "latest" folder (default D:\woodcasa-files\MusicTowers\latest,
    shared on the LAN as \\<this PC>\WoodCasa-Files\MusicTowers\latest) with:

        MusicTowers-Windows.zip   Builds\Windows, minus the *_DoNotShip Burst debug folder, plus README.txt
        MusicTowers-macOS.zip     Builds\macOS\MusicTowers.app (exec bits kept) plus README.txt
        version.txt                   commit, build time, size and SHA-256 for each zip

    The file names never change, so a link to them keeps working. A platform is only re-zipped
    when its build is newer than the zip already published (or with -Force). Each zip is written
    under a temporary name and swapped in at the end, so a half-written file is never visible.

    The commit comes from build-info.txt, which BuildCommands writes next to every build. Builds
    made before that stamp existed get the commit HEAD pointed at when they were built, read from
    git's reflog, and version.txt marks it as inferred.

.EXAMPLE
    .\Tools\Build\publish-latest.ps1
.EXAMPLE
    .\Tools\Build\publish-latest.ps1 -Platform macOS -Force
#>
[CmdletBinding()]
param(
    [ValidateSet('Windows', 'macOS')]
    [string[]] $Platform = @('Windows', 'macOS'),

    [string] $Destination = 'D:\woodcasa-files\MusicTowers\latest',

    # Folder that holds Windows\ and macOS\ build output. Defaults to this checkout's Builds\.
    [string] $BuildsRoot,

    # Re-zip even when the published zip is already up to date.
    [switch] $Force
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 3

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $BuildsRoot) { $BuildsRoot = Join-Path $repo 'Builds' }
$metaDir = Join-Path $Destination '.meta'
$stageRoot = Join-Path $env:TEMP 'musictowers-publish'

$platforms = @{
    Windows = @{
        Zip      = 'MusicTowers-Windows.zip'
        Source   = Join-Path $BuildsRoot 'Windows'
        Label    = 'Windows (64-bit)'
        Run      = 'Unzip, open the MusicTowers-Windows folder and run MusicTowers.exe. Keep the whole folder together.'
    }
    macOS   = @{
        Zip      = 'MusicTowers-macOS.zip'
        Source   = Join-Path $BuildsRoot 'macOS'
        Label    = 'macOS (Universal: Apple Silicon + Intel)'
        Run      = 'Unzip and open MusicTowers.app. It is unsigned: the first time, right-click it and choose Open (or run: xattr -cr MusicTowers.app).'
    }
}

function Write-Step([string] $text) { Write-Host "[publish] $text" }

function Invoke-Git {
    $out = & git -C $repo @args 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    return ($out | Select-Object -First 1)
}

# Newest file time in a build, ignoring the Burst debug folder that never ships.
function Get-BuildTime([string] $path) {
    $newest = Get-ChildItem -LiteralPath $path -Recurse -File -Force |
        Where-Object { $_.FullName -notmatch '_DoNotShip' -and $_.Name -ne 'build-info.txt' -and $_.Extension -ne '.zip' } |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $newest) { throw "No build files found under $path" }
    return $newest.LastWriteTime
}

function Read-KeyValues([string] $path) {
    $map = @{}
    foreach ($line in Get-Content -LiteralPath $path) {
        $i = $line.IndexOf('=')
        if ($i -gt 0) { $map[$line.Substring(0, $i).Trim()] = $line.Substring($i + 1).Trim() }
    }
    return $map
}

# Commit for a build: the build-info.txt stamp when it belongs to this build, else HEAD at build time.
function Get-BuildInfo([string] $buildDir, [datetime] $builtAt) {
    $stamp = Join-Path $buildDir 'build-info.txt'
    if ((Test-Path -LiteralPath $stamp) -and (Get-Item -LiteralPath $stamp).LastWriteTime -ge $builtAt.AddMinutes(-10)) {
        $kv = Read-KeyValues $stamp
        if ($kv['commit']) {
            return [ordered]@{
                commit   = $kv['commit']
                branch   = $kv['branch']
                dirty    = $kv['dirty']
                version  = $kv['version']
                unity    = $kv['unity']
                source   = 'build-info.txt'
            }
        }
    }
    $when = $builtAt.ToString('yyyy-MM-dd HH:mm:ss')
    $commit = Invoke-Git rev-parse "HEAD@{$when}"
    return [ordered]@{
        commit  = if ($commit) { $commit } else { 'unknown' }
        branch  = ''
        dirty   = ''
        version = ''
        unity   = ''
        source  = 'inferred from git reflog (build predates build-info.txt)'
    }
}

function Get-CommitSubject([string] $commit) {
    if (-not $commit -or $commit -eq 'unknown') { return '' }
    $s = Invoke-Git log -1 --format=%s $commit
    if ($s) { return $s } else { return '' }
}

function New-Readme([string] $name, [hashtable] $p, $info, [datetime] $builtAt, [string] $outPath) {
    $short = if ($info.commit.Length -ge 7) { $info.commit.Substring(0, 7) } else { $info.commit }
    $lines = @(
        "Music Towers - $($p.Label) play build"
        "Built $($builtAt.ToString('yyyy-MM-dd HH:mm')) from commit $short$(if ($info.branch) { " ($($info.branch))" })"
        ''
        $p.Run
        'Controller: plug in or pair before or after launching. Menus: D-pad/stick to move, A to select, B to back.'
        'In game: Start opens the pause menu.'
    )
    if ($name -eq 'Windows') {
        $lines += 'Alt+Enter toggles fullscreen.'
        $lines += 'Saves and settings go to %USERPROFILE%\AppData\LocalLow\woodraskam\Music Towers.'
    } else {
        $lines += 'Saves and settings go to ~/Library/Application Support/woodraskam/Music Towers.'
    }
    Set-Content -LiteralPath $outPath -Value $lines -Encoding UTF8
}

function Write-InfoFile($info, [datetime] $builtAt, [string] $platformName, [string] $outPath) {
    $lines = @(
        "product=Music Towers"
        "platform=$platformName"
        "commit=$($info.commit)"
        "branch=$($info.branch)"
        "dirty=$($info.dirty)"
        "version=$($info.version)"
        "unity=$($info.unity)"
        "built=$($builtAt.ToString('yyyy-MM-ddTHH:mm:ssK'))"
        "commit_source=$($info.source)"
    )
    Set-Content -LiteralPath $outPath -Value $lines -Encoding UTF8
}

function Find-Python {
    foreach ($name in 'python', 'py') {
        $cmd = Get-Command $name -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
    }
    throw 'Python is needed to zip the macOS build (it keeps the exec bit). Install Python 3 or put it on PATH.'
}

function Publish-Platform([string] $name) {
    $p = $platforms[$name]
    $src = $p.Source
    if ($name -eq 'Windows') {
        $buildPath = $src
        if (-not (Test-Path -LiteralPath (Join-Path $src 'MusicTowers.exe'))) { throw "No Windows build at $src" }
    } else {
        $buildPath = Join-Path $src 'MusicTowers.app'
        if (-not (Test-Path -LiteralPath (Join-Path $buildPath 'Contents\MacOS'))) { throw "No macOS build at $buildPath" }
    }

    $builtAt = Get-BuildTime $buildPath
    $finalZip = Join-Path $Destination $p.Zip
    $metaFile = Join-Path $metaDir "$name.json"

    if (-not $Force -and (Test-Path -LiteralPath $finalZip) -and (Test-Path -LiteralPath $metaFile)) {
        $prev = Get-Content -LiteralPath $metaFile -Raw | ConvertFrom-Json
        if ([datetime]$prev.built -ge $builtAt.AddSeconds(-2)) {
            Write-Step "$name is already up to date (built $($builtAt.ToString('yyyy-MM-dd HH:mm'))); skipping. Use -Force to re-zip."
            return
        }
    }

    $info = Get-BuildInfo $src $builtAt
    Write-Step "$name build from $($builtAt.ToString('yyyy-MM-dd HH:mm')), commit $($info.commit) ($($info.source))"

    $stage = Join-Path $stageRoot $name
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    $tmpZip = Join-Path $Destination ($p.Zip -replace '\.zip$', '.partial.zip')
    if (Test-Path -LiteralPath $tmpZip) { Remove-Item -LiteralPath $tmpZip -Force }

    try {
        if ($name -eq 'Windows') {
            $folder = Join-Path $stage 'MusicTowers-Windows'
            Write-Step 'Copying Windows build to staging (skipping Burst debug info)...'
            & robocopy $src $folder /E /XD '*_DoNotShip' /XF '*.zip' /NFL /NDL /NJH /NJS /NP /MT:8 | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "robocopy failed with exit code $LASTEXITCODE" }
            New-Readme $name $p $info $builtAt (Join-Path $folder 'README.txt')
            Write-InfoFile $info $builtAt $name (Join-Path $folder 'build-info.txt')
            Write-Step "Zipping to $tmpZip ..."
            & tar.exe -a -cf $tmpZip -C $stage 'MusicTowers-Windows'
            if ($LASTEXITCODE -ne 0) { throw "tar failed with exit code $LASTEXITCODE" }
        } else {
            $readme = Join-Path $stage 'README.txt'
            $stampOut = Join-Path $stage 'build-info.txt'
            New-Readme $name $p $info $builtAt $readme
            Write-InfoFile $info $builtAt $name $stampOut
            $python = Find-Python
            Write-Step "Zipping to $tmpZip (keeps the exec bit) ..."
            & $python -I (Join-Path $PSScriptRoot 'zip_mac_app.py') $buildPath $tmpZip $readme $stampOut
            if ($LASTEXITCODE -ne 0) { throw "zip_mac_app.py failed with exit code $LASTEXITCODE" }
        }

        Write-Step 'Hashing...'
        $hash = (Get-FileHash -LiteralPath $tmpZip -Algorithm SHA256).Hash.ToLowerInvariant()
        $size = (Get-Item -LiteralPath $tmpZip).Length
        try {
            Move-Item -LiteralPath $tmpZip -Destination $finalZip -Force
        } catch {
            throw "Could not replace $finalZip (is someone downloading it right now?). The new zip is at $tmpZip. $_"
        }
    } finally {
        if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
    }

    [ordered]@{
        platform = $name
        zip      = $p.Zip
        label    = $p.Label
        built    = $builtAt.ToString('o')
        commit   = $info.commit
        branch   = $info.branch
        subject  = Get-CommitSubject $info.commit
        source   = $info.source
        size     = $size
        sha256   = $hash
        run      = $p.Run
    } | ConvertTo-Json | Set-Content -LiteralPath $metaFile -Encoding UTF8
    Write-Step "$name published: $finalZip ($([math]::Round($size / 1MB)) MB)"
}

function Write-VersionFile {
    $lines = @(
        'Music Towers - latest play builds'
        "Updated $((Get-Date).ToString('yyyy-MM-dd HH:mm'))"
        ''
    )
    foreach ($name in 'Windows', 'macOS') {
        $metaFile = Join-Path $metaDir "$name.json"
        if (-not (Test-Path -LiteralPath $metaFile) -or -not (Test-Path -LiteralPath (Join-Path $Destination $platforms[$name].Zip))) { continue }
        $m = Get-Content -LiteralPath $metaFile -Raw | ConvertFrom-Json
        $short = if ($m.commit.Length -ge 7) { $m.commit.Substring(0, 7) } else { $m.commit }
        $lines += "$($m.label): $($m.zip)"
        $lines += "  Built:   $(([datetime]$m.built).ToString('yyyy-MM-dd HH:mm'))"
        $lines += "  Commit:  $short$(if ($m.branch) { " on $($m.branch)" })$(if ($m.subject) { " - $($m.subject)" })"
        if ($m.source -ne 'build-info.txt') { $lines += "           ($($m.source))" }
        $lines += "  Size:    $([math]::Round($m.size / 1MB)) MB"
        $lines += "  SHA-256: $($m.sha256)"
        $lines += "  How to run: $($m.run)"
        $lines += ''
    }
    Set-Content -LiteralPath (Join-Path $Destination 'version.txt') -Value $lines -Encoding UTF8
}

New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$metaItem = New-Item -ItemType Directory -Path $metaDir -Force
$metaItem.Attributes = $metaItem.Attributes -bor [IO.FileAttributes]::Hidden

foreach ($name in $Platform) { Publish-Platform $name }

# Old dated zips and partials left by a failed run go, so the folder only holds the latest.
$keep = @($platforms.Values | ForEach-Object { $_.Zip })
Get-ChildItem -LiteralPath $Destination -File -Force |
    Where-Object { $_.Name -like 'MusicTowers*' -and $keep -notcontains $_.Name } |
    ForEach-Object { Write-Step "Removing old file $($_.Name)"; Remove-Item -LiteralPath $_.FullName -Recurse -Force }

Write-VersionFile
Write-Step "Done. $Destination"
Get-Content -LiteralPath (Join-Path $Destination 'version.txt') | ForEach-Object { Write-Host "  $_" }
