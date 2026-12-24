[CmdletBinding()]
param([ValidateRange(1,50000)][int]$Rows)
$ErrorActionPreference='Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $null=New-Item -ItemType Directory -Force -Path 'build/.checks/sheets'
    $compiler=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $refs=@('/nologo','/langversion:5','/optimize+','/platform:x64','/codepage:65001',
        '/r:System.Xml.Linq.dll','/r:System.IO.Compression.dll','/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll',
        '/resource:assets\Orbit-Examples.xlsx,Orbit.Examples','/resource:models\orbit-mini.bin,Orbit.Mini')
    & $compiler @refs /out:build\.checks\sheets\SheetTests.exe src\Workbook*.cs src\ExcelSelection.cs src\SheetTeam.cs src\SheetBatch.cs src\Mini.cs src\AssistantLogic.cs tools\SheetTests.cs
    if($LASTEXITCODE) {throw 'Failed to compile sheet tests'}
    if ($Rows) {& .\build\.checks\sheets\SheetTests.exe $Rows}
    else {& .\build\.checks\sheets\SheetTests.exe}
    if($LASTEXITCODE) {throw 'Spreadsheet checks failed'}
} finally {Pop-Location}
