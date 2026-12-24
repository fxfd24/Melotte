param([switch]$Check)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    foreach ($path in @('build\Orbit.exe','build\Orbit.ico')) {
        if (!(Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Missing $path. Run the top-level build.ps1 first."
        }
    }
    $version = (Get-Content -Raw -LiteralPath 'VERSION').Trim()
    if ((Get-Item build\Orbit.exe).VersionInfo.FileVersion -ne "$version.0") { throw 'Payload version mismatch. Rebuild Orbit.' }
    $null = New-Item -ItemType Directory -Force -Path 'dist'
    $fw = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    $refs = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5',
        '/target:winexe','/win32icon:build\Orbit.ico','/win32manifest:build\app.manifest',
        '/resource:build\Orbit.exe,Orbit.Payload','/out:dist\Orbit-Setup.exe',
        "/r:$fw\WPF\PresentationFramework.dll","/r:$fw\WPF\WindowsBase.dll",
        "/r:$fw\WPF\PresentationCore.dll","/r:$fw\System.Xaml.dll",'/r:Microsoft.CSharp.dll')
    & "$fw\csc.exe" @refs build\Version.g.cs src\Artwork.cs src\Orbi.cs installer\*.cs
    if ($LASTEXITCODE) {throw 'Installer compilation failed'}
    if ($Check) {
        $checkDir = New-Item -ItemType Directory -Force -Path 'installer\.checks'
        $test = Start-Process -FilePath '.\dist\Orbit-Setup.exe' -WorkingDirectory $checkDir.FullName -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
        if ($test.ExitCode -ne 0) {throw 'Installer check failed. See installer\.checks\check.log'}
        Get-Content -LiteralPath 'installer\.checks\check.log' -Encoding UTF8
    }
    Write-Host 'Ready: dist\Orbit-Setup.exe'
} finally {
    Pop-Location
}
