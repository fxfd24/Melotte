# Measure the compact island with synthetic weather. No real app profile.
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    . .\build.ps1 -Preview
    $dir=New-Item -ItemType Directory -Force -Path 'build\.checks\scene'
    $binary=Join-Path $dir 'SceneLab.exe'
    & $compiler @refs /main:Orbit.SceneLab "/out:$binary" build\Version.g.cs src\*.cs tools\SceneLab.cs
    if($LASTEXITCODE) {throw 'Scene harness compilation failed'}
    $log=Join-Path $dir 'performance.log'
    $errorLog=Join-Path $dir 'error.log'
    $proc=Start-Process -FilePath $binary -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput $log -RedirectStandardError $errorLog
    Get-Content -LiteralPath $log
    if($proc.ExitCode) {Get-Content -LiteralPath $errorLog; throw 'Scene checks failed'}
} finally {Pop-Location}
