# Windows CNG owns the private key. No private key material can be exported by this script.
$OrbitSigningName = 'fxfd24.Orbit.Release.v1'
$OrbitPublicPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\update-public.xml'

function Open-OrbitSigningKey {
    param([switch]$Initialize)
    $provider = [System.Security.Cryptography.CngProvider]::MicrosoftSoftwareKeyStorageProvider
    if ([System.Security.Cryptography.CngKey]::Exists($OrbitSigningName, $provider)) {
        $key = [System.Security.Cryptography.CngKey]::Open($OrbitSigningName, $provider)
    } else {
        if (!$Initialize -or (Test-Path -LiteralPath $OrbitPublicPath)) {
            throw 'The Windows user profile holding the Orbit signing key is required. The key will not be replaced.'
        }
        $options = [System.Security.Cryptography.CngKeyCreationParameters]::new()
        $options.Provider = $provider
        $options.ExportPolicy = [System.Security.Cryptography.CngExportPolicies]::None
        $options.KeyUsage = [System.Security.Cryptography.CngKeyUsages]::Signing
        $options.Parameters.Add([System.Security.Cryptography.CngProperty]::new('Length',[BitConverter]::GetBytes([int]3072),0))
        $key = [System.Security.Cryptography.CngKey]::Create([System.Security.Cryptography.CngAlgorithm]::Rsa,$OrbitSigningName,$options)
    }
    try {
        $rsa = [System.Security.Cryptography.RSACng]::new($key)
        if ($key.ExportPolicy -ne 0 -or $rsa.KeySize -ne 3072) {throw 'Expected a non-exportable RSA-3072 signing key'}
        $pub = $rsa.ToXmlString($false)
        if ($Initialize -and !(Test-Path -LiteralPath $OrbitPublicPath)) {
            Set-Content -LiteralPath $OrbitPublicPath -Encoding ascii -Value $pub
        }
        if ($pub -cne (Get-Content -Raw -LiteralPath $OrbitPublicPath).Trim()) { throw 'Signing key mismatch' }
        return $rsa
    } finally { $key.Dispose() }
}

function New-OrbitSignature {
    param([Parameter(Mandatory)][byte[]]$Data)
    $key = Open-OrbitSigningKey
    try {
        $sig = $key.SignData($Data,[System.Security.Cryptography.HashAlgorithmName]::SHA256,[System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        return [Convert]::ToBase64String($sig)
    } finally { $key.Dispose() }
}
