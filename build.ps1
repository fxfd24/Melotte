param([switch]$Check, [switch]$TestWindow, [switch]$Gallery, [switch]$WindowLab, [switch]$TablesGallery)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$meta = Join-Path $env:SystemRoot 'System32\WinMetadata'
$null = New-Item -ItemType Directory -Force -Path 'build'
$version = (Get-Content -Raw -LiteralPath 'VERSION').Trim()
if ($version -cnotmatch '^(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})\.(0|[1-9]\d{0,4})$' -or
    @($version.Split('.') | Where-Object { [int]$_ -gt 65534 }).Count) { throw 'Expected MAJOR.MINOR.PATCH with components <= 65534' }
Set-Content build\app.manifest ((Get-Content -Raw src\app.manifest).Replace('@VERSION@',$version)) -Encoding UTF8
Set-Content build\Version.g.cs -Encoding ascii -Value @"
using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
namespace Orbit { internal static class ReleaseInfo { public const string Version = "$version"; } }
"@
$refs = @('/nologo','/optimize+','/platform:x64','/codepage:65001', '/langversion:5',
    "/r:$framework\WPF\PresentationFramework.dll", "/r:$framework\WPF\WindowsBase.dll",
    "/r:$framework\WPF\PresentationCore.dll","/r:$framework\System.Xaml.dll",
    '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:Microsoft.CSharp.dll','/r:System.Xml.Linq.dll',
    '/r:System.IO.Compression.dll','/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll',
    "/r:$framework\WPF\UIAutomationClient.dll","/r:$framework\WPF\UIAutomationTypes.dll",
    "/r:$framework\System.Runtime.WindowsRuntime.dll","/r:$framework\System.Runtime.dll", "/r:$framework\System.Runtime.InteropServices.WindowsRuntime.dll")
& $compiler @refs /out:build\IconBuilder.exe src\Artwork.cs tools\Icon.cs
if ($LASTEXITCODE) {throw 'Icon compilation failed'}
& .\build\IconBuilder.exe build\Orbit.ico
if ($LASTEXITCODE) {throw 'Icon generation failed'}
$refs += 'Foundation','Storage','Media','UI','ApplicationModel','Data','System','Graphics','Globalization' | ForEach-Object { "/r:$meta\Windows.$_.winmd" }
& .\tools\News.ps1 -Version $version -Preview:($Gallery -or $TestWindow -or $TablesGallery)
$refs += @('/win32manifest:build\app.manifest','/resource:models\orbit-mini.bin,Orbit.Mini',
    '/resource:assets\Orbit-Examples.xlsx,Orbit.Examples',
    '/resource:build\Orbit-News.zip,Orbit.Art',
    '/resource:models\catalog.json,Orbit.Catalog','/resource:models\runtimes.json,Orbit.Runtimes',
    "/resource:releases\$version.json,Orbit.Notes",'/resource:src\update-public.xml,Orbit.UpdateKey')
if ($WindowLab) {
    if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted') {throw 'Use only in Windows CI.'}
    & $compiler @refs /main:Orbit.WindowLab /out:build\WindowLab.exe build\Version.g.cs src\*.cs tools\WindowLab.cs
    if ($LASTEXITCODE) {throw 'Window test compilation failed'}
    & .\build\WindowLab.exe
    if ($LASTEXITCODE) {throw 'Isolated window interaction failed'}
    return
}
if ($Gallery -or $TablesGallery) {
    $files = if ($TablesGallery) { @('/define:GALLERY;TABLE_GALLERY','tools\Gallery.cs','tools\GalleryTables.cs') } else { @('/define:GALLERY','tools\Gallery.cs') }
    & $compiler @refs /target:winexe /win32icon:build\Orbit.ico /out:build\Gallery.exe build\Version.g.cs src\*.cs @files
    if ($LASTEXITCODE) {throw 'Gallery compilation failed'}
    $null = New-Item -ItemType Directory -Force -Path 'docs','build/frames'
    $proc = Start-Process -FilePath '.\build\Gallery.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) { throw 'Gallery rendering failed. See build\check.log' }
    if ($TablesGallery) {
        & ffmpeg -y -loglevel error -framerate 18 -i 'build/tables/%03d.png' -frames:v 126 -filter_complex 'format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle' -loop 0 docs/tables.gif
        if ($LASTEXITCODE) { throw 'Tables GIF encoding failed' }
        Copy-Item build/tables/025.png docs/tables.gif.png -Force
        return
    }
    & ffmpeg -y -loglevel error -framerate 24 -i 'build/frames/%03d.png' -filter_complex 'format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle' -loop 0 docs/orbit.gif
    if ($LASTEXITCODE) { throw 'GIF encoding failed' }
    & ffmpeg -y -loglevel error -framerate 20 -i 'build/skills/%03d.png' -filter_complex 'format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle' -loop 0 docs/skills.gif
    if ($LASTEXITCODE) { throw 'Skill GIF encoding failed' }
    & ffmpeg -y -loglevel error -framerate 20 -i 'build/orbi/%03d.png' -filter_complex 'format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle' -loop 0 docs/orbi.gif
    if ($LASTEXITCODE) { throw 'Orbi GIF encoding failed' }
    Copy-Item build/orbi/087.png docs/orbi.gif.png -Force
    return
}
if ($TestWindow) {
    & $compiler @refs /define:TEST_WINDOW /target:winexe /win32icon:build\Orbit.ico /out:build\OrbitTest.exe build\Version.g.cs src\*.cs
    if ($LASTEXITCODE) {throw 'Test window compilation failed'}
    return
}
& $compiler @refs /target:winexe /win32icon:build\Orbit.ico /out:build\Orbit.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Compilation failed'}
& .\tools\News.ps1 -Version $version -Lite
$liteRefs=$refs -replace 'Orbit-News\.zip,Orbit.Art','Orbit-News-Lite.zip,Orbit.Art'
& $compiler @liteRefs /define:LITE /target:winexe /win32icon:build\Orbit.ico /out:build\Orbit-Lite.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Lite compilation failed'}
if ($Check) {
    $proc = Start-Process -FilePath '.\build\Orbit-Lite.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {throw 'Lite checks failed. See build\check.log'}
    Copy-Item build\check.log build\lite-check.log -Force
    Copy-Item build\Performance.png build\lite-mode.png -Force
    Get-Content build\lite-check.log -Encoding UTF8
    $proc = Start-Process -FilePath '.\build\Orbit.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {throw 'Checks failed. See build\check.log'}
    Get-Content build\check.log -Encoding UTF8
}
Copy-Item -LiteralPath 'build\Orbit.exe' -Destination 'Orbit.exe' -Force
Copy-Item -LiteralPath 'build\Orbit-Lite.exe' -Destination 'Orbit-Lite.exe' -Force
Write-Host 'Ready: Orbit.exe and Orbit-Lite.exe'
