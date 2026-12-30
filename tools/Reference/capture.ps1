# Windows PowerShell, Framework 4.8 x64. No application profile or desktop input.
param([switch]$HintsVideo)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..\..')
try {
    # Share the exact resource names, manifest, compiler and Lite flags with the app.
    . .\build.ps1
    $sources = 'build\Version.g.cs','src\*.cs','tools\Gallery.cs','tools\LiveGallery.cs','tools\AgentGallery.cs','tools\Reference\Capture.cs','tools\Reference\Motion.cs'
    if ($HintsVideo) {
        $encoder = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        $null = New-Item -ItemType Directory -Force -Path 'build\screens\film'
        & $compiler @refs /define:GALLERY /main:Orbit.Reference /out:build\screens\film\Capture.exe @sources
        if ($LASTEXITCODE) {throw 'Cannot compile the hints demo'}
        & '.\build\screens\film\Capture.exe' '--hints-video' $encoder
        if ($LASTEXITCODE) {throw 'Cannot render the hints demo'}
        return
    }
    foreach ($edition in 'windows','lite') {
        $dest = "build\screens\$edition"
        $null = New-Item -ItemType Directory -Force -Path $dest
        $options = if ($edition -eq 'lite') { $liteRefs + '/define:LITE' } else { $refs }
        & $compiler @options /define:GALLERY /main:Orbit.Reference "/out:$dest\Capture.exe" @sources
        if ($LASTEXITCODE) {throw "Cannot compile $edition capture"}
        & ".\$dest\Capture.exe"
        if ($LASTEXITCODE) {throw "Failed to render $edition"}
        Get-Content "$dest\check.log" -Encoding UTF8
    }
} finally {Pop-Location}
