# Produces a fresh, unsigned x64 package and verifies every input after unpack.
# No certificate import, registration, update, Partner Center API or signing.
param(
    [string]$MakeAppx,
    [switch]$Submission,
    [string]$IdentityFile
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw -Encoding UTF8).Trim()
if($version -notmatch '^[1-9][0-9]*\.[0-9]+\.[0-9]+$') {throw 'The MSIX version must start at 1 or higher.'}
[xml]$manifest=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AppxManifest.xml') -Encoding UTF8
$pkg=$manifest.Package
$pkg.Identity.SetAttribute('Version',"$version.0")
$layout='layout-check'
if ($Submission) {
    if (!$IdentityFile) {throw 'Pass a local -IdentityFile with the four reserved Partner Center values.'}
    $identity=Get-Content -Raw -LiteralPath $IdentityFile -Encoding UTF8 | ConvertFrom-Json
    $keys=@('Name','Publisher','PublisherDisplayName','DisplayName')
    if (Compare-Object $keys @($identity.PSObject.Properties.Name)) {throw 'Expected only Name, Publisher, PublisherDisplayName and DisplayName.'}
    foreach($field in $keys) {
        $value=$identity.$field
        if ($value -isnot [string] -or !$value.Trim() -or $value.Trim() -cne $value -or
            $value -match '[\x00-\x1f]|Layout[. ]?Check|^@|^ms-resource:' -or $value.Length -gt 256) {
            throw "Invalid or sample identity field: $field"
        }
    }
    if ($identity.Name -cnotmatch '^[a-zA-Z0-9.-]{3,50}$' -or !$identity.Publisher.StartsWith('CN=')) {
        throw 'Recheck the package name and publisher in Partner Center.'
    }
    $layout='partner-center'
    $pkg.Identity.SetAttribute('Name',$identity.Name)
    $pkg.Identity.SetAttribute('Publisher',$identity.Publisher)
    $pkg.Properties.DisplayName=$identity.DisplayName
    $pkg.Properties.PublisherDisplayName=$identity.PublisherDisplayName
    $pkg.Applications.Application.VisualElements.SetAttribute('DisplayName',$identity.DisplayName)
    $pkg.Applications.Application.Extensions.Extension.StartupTask.SetAttribute('DisplayName',$identity.DisplayName)
} elseif ($IdentityFile) {throw 'A real identity requires -Submission.'}
if (!$MakeAppx) {
    $sdk=Join-Path $([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Windows Kits\10\bin'
    $choices=@(Get-ChildItem -Path (Join-Path $sdk '10.*\x64\makeappx.exe') -ErrorAction SilentlyContinue | Sort-Object FullName -Descending)
    if($choices.Count) {$MakeAppx=$choices[0].FullName}
    else {$MakeAppx=Join-Path $root 'build\.checks\msix-10.0.26100.9457\makeappx.exe'}
}
if(!(Test-Path -LiteralPath $MakeAppx -PathType Leaf)) {throw 'Install the Windows SDK packaging tools or supply -MakeAppx.'}
$tool=(Resolve-Path -LiteralPath $MakeAppx).Path
$trust=Get-AuthenticodeSignature -LiteralPath $tool
if ((Split-Path -Leaf $tool) -ne 'makeappx.exe' -or $trust.Status -ne 'Valid' -or $trust.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
    throw 'Expected a verified Microsoft Windows SDK MakeAppx.exe'
}
Push-Location $root
try {
    & (Join-Path $root 'build.ps1') -Store -Check
    $output=Join-Path $root 'build\store'
    $work=Join-Path $output ([Guid]::NewGuid().ToString('N'))
    $stage=Join-Path $work 'stage'
    $assets=Join-Path $stage 'Assets'
    $unpacked=Join-Path $work 'unpacked'
    $null=New-Item -ItemType Directory -Path $assets
    $manifest.Save((Join-Path $stage 'AppxManifest.xml'))
    Copy-Item -LiteralPath 'build\store-app\Atleyra.exe' -Destination $stage
    & .\build\IconBuilder.exe --store-assets $assets
    if($LASTEXITCODE) {throw 'Store logo creation failed'}
    $file=Join-Path $work 'Atleyra.msix'
    & $tool pack /d $stage /p $file /h SHA256 /o
    if($LASTEXITCODE) {throw 'MSIX manifest validation or packing failed'}
    & $tool unpack /p $file /d $unpacked /o
    if($LASTEXITCODE) {throw 'MSIX unpack failed'}
    $expected=@('Atleyra.exe','AppxManifest.xml','Assets\StoreLogo.png','Assets\Square150x150Logo.png','Assets\Square44x44Logo.png')
    $files=@(Get-ChildItem -LiteralPath $unpacked -File -Recurse | ForEach-Object {$_.FullName.Substring($unpacked.Length+1)})
    if(Compare-Object ($expected+@('AppxBlockMap.xml')) $files) {throw "Unexpected MSIX content: $files"}
    [xml]$map=Get-Content -LiteralPath (Join-Path $unpacked 'AppxBlockMap.xml') -Raw -Encoding UTF8
    if(Compare-Object $expected @($map.BlockMap.File.Name)) {throw 'MSIX payload mismatch in block map'}
    foreach($item in $expected) {
        if((Get-FileHash -LiteralPath (Join-Path $stage $item)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $unpacked $item)).Hash) {
            throw "MSIX roundtrip mismatch for $item"
        }
    }
    $name="Atleyra-$version-$layout-x64-unsigned.msix"
    $result=Join-Path $output $name
    Copy-Item -LiteralPath $file -Destination $result -Force
    $hash=(Get-FileHash -LiteralPath $result).Hash
    [IO.File]::WriteAllText("$result.sha256","$hash  $name"+[Environment]::NewLine,[Text.Encoding]::ASCII)
    Write-Output "Verified unsigned $layout package. $result"
    Write-Output 'Only the executable, manifest and three logo assets were packed. No local installation or Store submission.'
} finally {Pop-Location}
