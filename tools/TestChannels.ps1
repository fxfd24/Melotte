# Exercise the packaged files with the original readers, in isolation.
# Uses only a one-time in-memory key. Writes no manifests to dist/ or to the source directory.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    . .\tools\UpdateManifest.ps1
    $sandbox=(New-Item -ItemType Directory -Force -Path ("build\.checks\channels\"+[guid]::NewGuid().ToString('N'))).FullName
    $version=(Get-Content VERSION -Raw).Trim()
    foreach ($name in 'src','tools','releases','packages') {
        $null=New-Item -ItemType Directory -Path (Join-Path $sandbox $name)
    }
    foreach ($file in 'src/Transfer.cs','src/Release.cs','src/Distribution.cs','tools/VerifyRelease.cs','tools/VerifyRelease.ps1',"releases/$version.json",'VERSION') {
        Copy-Item -LiteralPath $file -Destination (Join-Path $sandbox $file)
    }
    $folder=Join-Path $sandbox 'packages'
    $rsa=[Security.Cryptography.RSA]::Create(3072)
    try {
        $rsa.ToXmlString($false) | Set-Content -LiteralPath (Join-Path $sandbox 'src/update-public.xml') -Encoding ascii
        foreach ($product in 'Atleyra','Orbit') {
            $data=Get-AtleyraPayload -Folder (Resolve-Path dist).Path -Version $version -Product $product
            foreach($file in "$product-Setup.exe","$product.exe","$product-Lite.exe","$product-News.zip") {
                Copy-Item -LiteralPath (Join-Path dist $file) -Destination $folder
            }
            $signature=$rsa.SignData($data,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
            $envelope=@{payload=[Convert]::ToBase64String($data);signature=[Convert]::ToBase64String($signature)}
            $signed=Join-Path $folder "$product.update.json"
            ConvertTo-Json -InputObject $envelope -Compress | Set-Content -LiteralPath $signed -Encoding ascii
            if ((Get-Item $signed).Length -gt 65536) {throw 'Update manifest exceeds 64 KiB.'}
            & (Join-Path $sandbox 'tools/VerifyRelease.ps1') -Manifest $signed -AsVersion 2.2.1 -Legacy:($product -ceq 'Orbit')
        }
    } finally { $rsa.Dispose() }
    Write-Host 'Both update channels passed offline. No publisher key or installed profile used.'
} finally {Pop-Location}
