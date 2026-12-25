# Assemble the exact same data for offline tests and publishing. No signing key access.
function Get-AtleyraPayload {
    param([Parameter(Mandatory)][string]$Folder,
          [Parameter(Mandatory)][string]$Version,
          [Parameter(Mandatory)][ValidateSet('Atleyra','Orbit')][string]$Product)
    $sums=Get-Content (Join-Path $folder 'SHA256SUMS.txt')
    function Get-OrbitPackage([string]$Name) {
        $file=Get-Item (Join-Path $folder $Name)
        $hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($sums -cnotcontains "$hash  $Name") {throw "Wrong SHA-256 for $Name."}
        if ($Name.EndsWith('.exe')) {
            $info=$file.VersionInfo
            $expectedProduct=if ($Name.StartsWith('Orbit')) {'Orbit'} else {'Atleyra'}
            if ($info.OriginalFilename -cne $Name -or $info.ProductName -cne $expectedProduct -or $info.FileVersion -ne "$version.0") {throw "Wrong binary version in $Name."}
        }
        return [ordered]@{size=$file.Length;sha256=$hash}
    }
    $notes=Get-Content "releases/$version.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable -DateKind String
    if ($notes.version -cne $version) {throw 'Wrong release notes.'}
    $legacy=$product -ceq 'Orbit'
    $identity=if($legacy){'fxfd24/Orbit'}else{'fxfd24/Melotte'}
    $release=[ordered]@{
        schema=1
        repository=$identity
        notes=$notes
        installer=(Get-OrbitPackage "$product-Setup.exe")
        portable=(Get-OrbitPackage "$product.exe")
        art=(Get-OrbitPackage "$product-News.zip")
        lite=(Get-OrbitPackage "$product-Lite.exe")
    }
    return ,([Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $release -Depth 16 -Compress)))
}
