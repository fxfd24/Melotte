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

# The native Linux client accepts a platform-specific manifest and the same release notes.
$AtleyraLinuxAssets=@('Atleyra-Linux-x86_64','Atleyra-Linux-Lite-x86_64',
    'Atleyra-Linux-x86_64.tar.gz','Atleyra-Linux-Lite-x86_64.tar.gz',
    'Atleyra-Linux-Notices.txt','SHA256SUMS-Linux.txt')
function Get-AtleyraLinuxPayload {
    param([Parameter(Mandatory)][string]$Folder, [Parameter(Mandatory)][string]$Version)
    python -X utf8 tools/verify_linux.py $Folder $Version | Out-Host
    if ($LASTEXITCODE) {throw 'Bad Linux package, marker, or archive.'}
    $sums=@(Get-Content -LiteralPath (Join-Path $Folder 'SHA256SUMS-Linux.txt'))
    if ($sums.Count -ne ($AtleyraLinuxAssets.Count - 1)) {throw 'Wrong number of Linux hashes'}
    $packages=@{}
    foreach ($name in $AtleyraLinuxAssets + 'Atleyra-News.zip') {
        $path=Get-Item -LiteralPath (Join-Path $Folder $name)
        $hash=(Get-FileHash -LiteralPath $path.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($name -eq 'Atleyra-News.zip') {
            if ($path.Length -gt 10MB) {throw 'Oversized update artwork'}
            $list=Get-Content -LiteralPath (Join-Path $Folder 'SHA256SUMS.txt')
            if ($list -cnotcontains "$hash  $name") {throw 'Wrong artwork hash'}
        } elseif ($name -ne 'SHA256SUMS-Linux.txt' -and $sums -cnotcontains "$hash  $name") {
            throw "Wrong Linux checksum for $name"
        }
        $packages[$name]=[ordered]@{size=$path.Length;sha256=$hash}
    }
    $notes=Get-Content "releases/$Version.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable -DateKind String
    if ($notes.version -cne $Version) {throw 'Wrong Linux release notes'}
    $release=[ordered]@{
        schema=1
        repository='fxfd24/Melotte'
        platform='linux-x86_64'
        notes=$notes
        portable=$packages['Atleyra-Linux-x86_64']
        lite=$packages['Atleyra-Linux-Lite-x86_64']
        art=$packages['Atleyra-News.zip']
        archive=$packages['Atleyra-Linux-x86_64.tar.gz']
        liteArchive=$packages['Atleyra-Linux-Lite-x86_64.tar.gz']
        notices=$packages['Atleyra-Linux-Notices.txt']
        checksums=$packages['SHA256SUMS-Linux.txt']
    }
    return ,([Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $release -Depth 16 -Compress)))
}
