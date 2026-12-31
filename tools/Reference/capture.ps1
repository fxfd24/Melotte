# Windows PowerShell, Framework 4.8 x64. No application profile or desktop input.
param([switch]$HintsVideo,[switch]$IslandVideo)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    # Share the exact resource names, manifest and compiler with the app.
    . .\build.ps1 -Preview
    $sources = 'build\Version.g.cs','src\*.cs','tools\Gallery.cs','tools\LiveGallery.cs','tools\AgentGallery.cs','tools\Reference\Capture.cs','tools\Reference\Motion.cs'
    if ($HintsVideo -or $IslandVideo) {
        $encoder = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        $null = New-Item -ItemType Directory -Force -Path 'build\screens\film'
        & $compiler @refs /define:GALLERY /main:Orbit.Reference /out:build\screens\film\Capture.exe @sources
        if ($LASTEXITCODE) {throw 'Cannot compile video previews'}
        $clips = @()
        if ($IslandVideo) { $clips += '--island-video' }
        if ($HintsVideo) { $clips += '--hints-video' }
        foreach ($clip in $clips) {
            & '.\build\screens\film\Capture.exe' $clip $encoder
            if ($LASTEXITCODE) {throw "Cannot render $clip"}
        }
        return
    }
    $dest = "build\screens\windows"
    $null = New-Item -ItemType Directory -Force -Path $dest
    & $compiler @refs /define:GALLERY /main:Orbit.Reference "/out:$dest\Capture.exe" @sources
    if ($LASTEXITCODE) {throw "Cannot compile Windows capture"}
    & ".\$dest\Capture.exe"
    if ($LASTEXITCODE) {throw 'Failed to render Atleyra for Windows'}
    Get-Content "$dest\check.log" -Encoding UTF8
} finally {Pop-Location}
