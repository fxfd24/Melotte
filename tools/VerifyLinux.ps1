# Verify the publisher signature and the exact binary and archive set, without launching Linux code.
[CmdletBinding(DefaultParameterSetName='Local')]
param(
    [Parameter(Mandatory,ParameterSetName='Local')][string]$Folder,
    [Parameter(Mandatory,ParameterSetName='Public')][switch]$Published
)
$ErrorActionPreference='Stop'
if (!$Published) {$Folder=(Resolve-Path -LiteralPath $Folder).Path}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    . .\tools\UpdateManifest.ps1
    $version=(Get-Content VERSION -Raw).Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+$') {throw 'Bad version'}
    $url='https://github.com/fxfd24/Melotte/releases'
    $file='Atleyra-Linux.update.json'
    if ($Published) {
        $Folder=(New-Item -Type Directory -Force -Path ("build\.checks\linux-reader\"+[guid]::NewGuid().ToString('N'))).FullName
        Invoke-WebRequest "$url/latest/download/$file" -OutFile (Join-Path $Folder $file) -TimeoutSec 120
    }
    $path=Get-Item -LiteralPath (Join-Path $Folder $file)
    if ($path.Length -gt 65536) {throw 'Oversized update file'}
    $envelope=Get-Content -Raw -LiteralPath $path.FullName | ConvertFrom-Json
    $payload=[Convert]::FromBase64String($envelope.payload)
    $signature=[Convert]::FromBase64String($envelope.signature)
    $key=[Security.Cryptography.RSA]::Create()
    try {
        $key.FromXmlString((Get-Content src/update-public.xml -Raw))
        if ($key.KeySize -ne 3072 -or !$key.VerifyData($payload,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)) {
            throw 'Invalid signature for Linux update'
        }
    } finally { $key.Dispose() }
    $data=[Text.Encoding]::UTF8.GetString($payload)|ConvertFrom-Json -DateKind String
    if($data.schema -ne 1 -or $data.repository -cne 'fxfd24/Melotte' -or $data.platform -cne 'linux-x86_64' -or $data.notes.version -cne $version) {throw 'Wrong Linux update'}
    if ($Published) {
        foreach ($name in $AtleyraLinuxAssets + @('Atleyra-News.zip','SHA256SUMS.txt')) {
            Invoke-WebRequest "$url/download/v$version/$name" -OutFile (Join-Path $Folder $name) -TimeoutSec 240
        }
    }
    $expected=Get-AtleyraLinuxPayload -Folder $Folder -Version $version
    if ([Convert]::ToBase64String($expected) -cne $envelope.payload) {throw 'Payload differs from the verified release files'}
    Write-Host "Verified signed Linux release $version, both archives and update binaries."
} finally {Pop-Location}
