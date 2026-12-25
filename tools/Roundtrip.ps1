# Reuse the production transaction with a temporary profile, registry and independent mutex.
param([string]$PreviousRelease)
$ErrorActionPreference = 'Stop'
if ($PreviousRelease) {
    $PreviousRelease = (Resolve-Path -LiteralPath $PreviousRelease).Path
    $sums = Get-Content -LiteralPath (Join-Path $PreviousRelease 'SHA256SUMS.txt') -Encoding UTF8
    $family=if(Test-Path -LiteralPath (Join-Path $PreviousRelease 'Atleyra.exe')){'Atleyra'}else{'Orbit'}
    foreach($name in "$family.exe","$family-Setup.exe") {
        $hash=(Get-FileHash -LiteralPath (Join-Path $PreviousRelease $name) -Algorithm SHA256).Hash
        if ("$hash  $name" -notin $sums) {throw "Previous release mismatch for $name"}
    }
}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $target = New-Item -ItemType Directory -Force -Path 'build\.checks\roundtrip'
    Copy-Item -LiteralPath 'dist\Atleyra-Setup.exe','build\Atleyra.exe','dist\Orbit-Setup.exe','build\Orbit.exe' -Destination $target.FullName -Force
    $source = (Get-Content -Raw -Encoding UTF8 installer\Install.cs).
        Replace('using Microsoft.Win32;', '').
        Replace('static bool Link(string path, bool write)', 'public static bool Link(string path, bool write)').
        Replace('static readonly string Source = Assembly.GetExecutingAssembly().Location;', 'static string Source { get {return Fixture.Running ? Remover : Fixture.Source;} }').
        Replace('Environment.GetFolderPath(name, Environment.SpecialFolderOption.DoNotVerify)', 'Fixture.Folder(name.ToString())').
        Replace('Assembly.GetExecutingAssembly().GetManifestResourceStream', 'Fixture.Image.GetManifestResourceStream').
        Replace('@"Local\Orbit.Island.App.1"', 'Fixture.Gate').
        Replace('Path.GetTempPath()', 'Fixture.Temp')
    if ($source -match 'Microsoft\.Win32|Environment\.GetFolderPath|GetTempPath|GetExecutingAssembly|Orbit\.Island\.App') {throw 'Isolation check failed.'}
    Set-Content build\.checks\roundtrip\Isolated.cs $source -Encoding UTF8
    $csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $csc /nologo /codepage:65001 /langversion:5 /platform:x64 /r:Microsoft.CSharp.dll /out:build\.checks\roundtrip\Roundtrip.exe build\Version.g.cs build\.checks\roundtrip\Isolated.cs tools\Roundtrip.cs
    if ($LASTEXITCODE) {throw 'Isolation fixture build failed'}
    & .\build\.checks\roundtrip\Roundtrip.exe
    if ($LASTEXITCODE) {throw 'Installer transaction checks failed'}
    & .\build\.checks\roundtrip\Roundtrip.exe --legacy
    if ($LASTEXITCODE) {throw 'Orbit compatibility checks failed'}
    if ($PreviousRelease) {
        & .\build\.checks\roundtrip\Roundtrip.exe "$PreviousRelease"
        if ($LASTEXITCODE) {throw 'Upgrade from the previous release failed'}
    }
} finally {Pop-Location}
