# Verify both editions with the real C# update reader. All writes are under build/.checks.
[CmdletBinding(DefaultParameterSetName='Local')]
param(
    [Parameter(Mandatory,ParameterSetName='Local')][string]$Manifest,
    [Parameter(Mandatory,ParameterSetName='Public')][switch]$Published,
    [ValidatePattern('^\d{1,5}\.\d{1,5}\.\d{1,5}$')][string]$AsVersion='1.1.0'
)
$ErrorActionPreference='Stop'
if(!$Published) {$Manifest=(Resolve-Path -LiteralPath $Manifest).Path}
else {$Manifest='live'}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $version=(Get-Content 'VERSION' -Raw).Trim()
    if([version]$AsVersion -ge [version]$version) {throw 'Expected an older version to simulate.'}
    $temp=(New-Item -ItemType Directory -Force -Path ('build\.checks\update-reader\'+[guid]::NewGuid().ToString('N'))).FullName
    $fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    $refs=@('/nologo','/langversion:5','/optimize+','/platform:x64','/codepage:65001','/r:System.Xaml.dll',
        '/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.IO.Compression.dll',
        "/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll",'/resource:src\update-public.xml,Orbit.UpdateKey',
        "/resource:releases\$version.json,Orbit.Notes")
    foreach ($edition in 'FULL','LITE') {
        $file=Join-Path $temp "$edition.exe"
        & "$fx\csc.exe" @refs "/define:$edition" "/out:$file" src\Transfer.cs src\Release.cs tools\VerifyRelease.cs
        if($LASTEXITCODE) {throw 'Failed to build verifier'}
        & $file $AsVersion $Manifest $version $temp
        if($LASTEXITCODE) {throw "Update reader failed for $edition"}
    }
} finally {Pop-Location}
