# Optional development dependency only. Never copied to dist or embedded in Orbit.
[CmdletBinding()]
param([string]$Package)
$ErrorActionPreference='Stop'
if ($Package) {$Package=(Resolve-Path -LiteralPath $Package).Path}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $dir=(New-Item -ItemType Directory -Force -Path 'build/.checks/validation').FullName
    $lib=Join-Path $dir 'DocumentFormat.OpenXml.dll'
    $program=Join-Path $dir 'ValidateBooks.exe'
    $digest='379DFB830452B1B7476F1CD3F21423D9F99CF0C84BBF70B1611BA5E53D320F4B'
    if (!(Test-Path -LiteralPath $lib) -or (Get-FileHash -LiteralPath $lib -Algorithm SHA256).Hash -cne $digest) {
        if (!$Package) {
            $Package=Join-Path $dir 'documentformat.openxml.2.20.0.nupkg'
            $url='https://api.nuget.org/v3-flatcontainer/documentformat.openxml/2.20.0/documentformat.openxml.2.20.0.nupkg'
            Invoke-WebRequest $url -OutFile $Package -TimeoutSec 90 -MaximumRetryCount 2
        }
        if ((Get-FileHash -LiteralPath $Package -Algorithm SHA256).Hash -cne '053312E1A2A606DCC5BCFCFF6CC9F37235A1F43B3745AC907283D3122CE9F768') {throw 'Open XML SDK package checksum'}
        $archive=[IO.Compression.ZipFile]::OpenRead($Package)
        try {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/net46/DocumentFormat.OpenXml.dll'),$lib,$true)
        } finally {$archive.Dispose()}
    }
    if ((Get-FileHash -LiteralPath $lib -Algorithm SHA256).Hash -cne $digest) {throw 'Open XML SDK library checksum'}
    $fx=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    & "$fx\csc.exe" /nologo /langversion:5 /codepage:65001 /platform:x64 /r:System.Xml.Linq.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$lib" "/out:$program" tools\ValidateBooks.cs
    if($LASTEXITCODE) {throw 'Failed to build validator'}
    $test=Get-ChildItem 'build/.checks/sheets/books' -Directory | Where-Object {Test-Path (Join-Path $_.FullName 'Batch.xlsx')} |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$test) {throw 'Run tools\SheetTests.ps1 first'}
    $samples=@(Get-ChildItem -LiteralPath 'assets' -File -Filter 'Orbit-*.xlsx')
    $results=@(Get-ChildItem -LiteralPath $test.FullName -File -Filter '*.xlsx')
    if ($samples.Count -lt 3 -or $results.Count -lt 13) {throw 'Missing test cases'}
    & $program ($samples+$results).FullName
    if ($LASTEXITCODE) {throw 'Invalid spreadsheet structure'}
} finally {Pop-Location}
