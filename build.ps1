param([switch]$Check, [switch]$TestWindow, [switch]$Gallery)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$framework = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$meta = Join-Path $env:SystemRoot 'System32\WinMetadata'
$null = New-Item -ItemType Directory -Force -Path 'build'
$refs = @('/nologo','/optimize+','/platform:x64','/codepage:65001', '/langversion:5',
    "/r:$framework\WPF\PresentationFramework.dll", "/r:$framework\WPF\WindowsBase.dll",
    "/r:$framework\WPF\PresentationCore.dll","/r:$framework\System.Xaml.dll",
    '/r:System.Drawing.dll','/r:System.Windows.Forms.dll',
    '/r:System.IO.Compression.dll','/r:System.Net.Http.dll','/r:System.Security.dll','/r:System.Web.Extensions.dll',
    "/r:$framework\WPF\UIAutomationClient.dll","/r:$framework\WPF\UIAutomationTypes.dll",
    "/r:$framework\System.Runtime.dll", "/r:$framework\System.Runtime.InteropServices.WindowsRuntime.dll")
& $compiler @refs /out:build\IconBuilder.exe src\Artwork.cs tools\Icon.cs
if ($LASTEXITCODE) {throw 'Icon compilation failed'}
& .\build\IconBuilder.exe build\Orbit.ico
if ($LASTEXITCODE) {throw 'Icon generation failed'}
$refs += 'Foundation','Storage','Media','UI','ApplicationModel','Data','System' | ForEach-Object { "/r:$meta\Windows.$_.winmd" }
if ($Gallery) {
    & $compiler @refs /define:GALLERY /target:winexe /win32icon:build\Orbit.ico /win32manifest:src\app.manifest /out:build\Gallery.exe src\*.cs tools\Gallery.cs
    if ($LASTEXITCODE) {throw 'Gallery compilation failed'}
    $null = New-Item -ItemType Directory -Force -Path 'docs','build/frames'
    $proc = Start-Process -FilePath '.\build\Gallery.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) { throw 'Gallery rendering failed. See build\check.log' }
    & ffmpeg -y -loglevel error -framerate 24 -i 'build/frames/%03d.png' -filter_complex 'format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle' -loop 0 docs/orbit.gif
    if ($LASTEXITCODE) { throw 'GIF encoding failed' }
    return
}
if ($TestWindow) {
    & $compiler @refs /define:TEST_WINDOW /target:winexe /win32icon:build\Orbit.ico /win32manifest:src\app.manifest /out:build\OrbitTest.exe src\*.cs
    if ($LASTEXITCODE) {throw 'Test window compilation failed'}
    return
}
& $compiler @refs /target:winexe /win32icon:build\Orbit.ico /win32manifest:src\app.manifest /out:build\Orbit.exe src\*.cs
if ($LASTEXITCODE) {throw 'Compilation failed'}
if ($Check) {
    $proc = Start-Process -FilePath '.\build\Orbit.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {throw 'Checks failed. See build\check.log'}
    Get-Content build\check.log -Encoding UTF8
}
Copy-Item -LiteralPath 'build\Orbit.exe' -Destination 'Orbit.exe' -Force
Write-Host 'Ready: Orbit.exe'
