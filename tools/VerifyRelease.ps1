# Verify the current client and the original readers shipped with older packages.
[CmdletBinding(DefaultParameterSetName='Local')]
param(
    [Parameter(Mandatory,ParameterSetName='Local')][string]$Manifest,
    [Parameter(Mandatory,ParameterSetName='Public')][switch]$Published,
    [switch]$Legacy,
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
    $sources=@('src\Transfer.cs','src\Release.cs','src\Distribution.cs')
$readers=@(
    [pscustomobject]@{Version='Atleyra'; Commit=''; Editions=@('CURRENT')}
    [pscustomobject]@{Version='2.6.0'; Commit='1641ac984c2e703f6311fa95fd5ff6a66c1c811b'; Editions=@('FULL','LITE')}
    [pscustomobject]@{Version='2.5.0'; Commit='ceb9eb0d803a104125a696bf2dfa1d0139644ffc'; Editions=@('FULL','LITE')}
)
if ($Legacy) {
    # Two distinct readers shipped. The full/Lite pair was unchanged from 1.2.0 to 2.2.1.
    $readers=@(
        [pscustomobject]@{Version='1.1.0';Commit='39719bfccb2b2f478901bb8cbb8d5acfb7e166d2';Editions=@('EARLY')}
        [pscustomobject]@{Version='2.2.1';Commit='9034202aa419cf170b0103f13fab79a45a252334';Editions=@('FULL','LITE')}
    )
}
foreach ($generation in $readers) {
    $reader=$sources
    if ($generation.Commit) {
        Write-Host "Checking the original $($generation.Version) reader."
        $names=@('Transfer.cs','Release.cs')
        if ($generation.Version -eq '2.6.0') { $names+='Distribution.cs' }
        $reader=foreach ($name in $names) {
            $text=git show "$($generation.Commit):src/$name"
            if ($LASTEXITCODE -ne 0) {throw "Fetch commit $($generation.Commit) for the $($generation.Version) compatibility check."}
            $path=Join-Path $temp "$($generation.Version)-$name"
            Set-Content -LiteralPath $path -Encoding utf8 -Value $text
            $path
        }
    }
    foreach ($edition in $generation.Editions) {
        $base=(New-Item -ItemType Directory -Path (Join-Path $temp "$($generation.Version)-$edition")).FullName
        $file=Join-Path $base "$edition.exe"
        & "$fx\csc.exe" @refs "/define:$edition" "/out:$file" @reader tools\VerifyRelease.cs
        if($LASTEXITCODE) {throw 'Failed to build verifier'}
        # While developing at the last released VERSION, use its exact reader
        # and simulate the older installed number required for an upgrade.
        $from=if($edition -eq 'EARLY'){'1.1.0'}elseif (!$Legacy -and $generation.Commit -and [version]$generation.Version -lt [version]$version){$generation.Version}else{$AsVersion}
        & $file $from $Manifest $version $base
        if($LASTEXITCODE) {throw "Update reader failed for $edition"}
    }
}
} finally {Pop-Location}
