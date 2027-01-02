param([switch]$Check, [switch]$TestWindow, [switch]$Gallery, [switch]$WindowLab, [Alias("IncludeArchive")][switch]$FullGallery, [string]$ReplayModel,
    [string]$MeasureModel, [string]$ModelRoot, [switch]$Challenge, [switch]$Walk, [switch]$PhoneLab,
    [switch]$Preview, [switch]$Store, [switch]$ActionLab, [switch]$GroundLab, [switch]$VisionLab,
    [switch]$VisionPreview, [switch]$WindowProbe)
$ErrorActionPreference = 'Stop'
if ($VisionPreview) {
    if ($Store -or $ActionLab -or $GroundLab -or $VisionLab) {throw 'Use -VisionPreview alone or with -Check.'}
    $Preview = $true
}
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
& .\build\IconBuilder.exe build\Atleyra.ico
if ($LASTEXITCODE) {throw 'Icon generation failed'}
$refs += 'Foundation','Storage','Media','UI','ApplicationModel','Data','System','Graphics','Globalization','Security','Networking' | ForEach-Object { "/r:$meta\Windows.$_.winmd" }
& .\tools\News.ps1 -Version $version -Preview:($Gallery -or $TestWindow)
$refs += @('/win32manifest:build\app.manifest','/resource:models\orbit-mini.bin,Orbit.Mini',
    '/resource:build\Atleyra-News.zip,Orbit.Art','/resource:shared\optics.png,Orbit.StarLens','/resource:shared\veil.png,Orbit.StarVeil',
    '/resource:models\catalog.json,Orbit.Catalog','/resource:models\runtimes.json,Orbit.Runtimes','/resource:models\vision.json,Orbit.Vision',
    '/resource:phone\index.html,Orbit.PhoneHtml','/resource:phone\phone.css,Orbit.PhoneStyle',
    '/resource:phone\phone.js,Orbit.PhoneJS','/resource:phone\scan.js,Orbit.PhoneScan','/resource:phone\cipher.js,Orbit.PhoneAES',
    "/resource:releases\$version.json,Orbit.Notes",'/resource:src\update-public.xml,Orbit.UpdateKey')
foreach($sky in 0..14) {
    $refs+="/resource:themes\sky-$sky.jpg,Orbit.Sky$sky"
}
if ($ActionLab -or $GroundLab -or $VisionLab -or $WindowProbe) {
    if ($PSBoundParameters.Count -ne 1) {throw 'Use a single lab target.'}
    $probe=if ($WindowProbe) {'WindowProbe'} elseif ($VisionLab) {'VisionLab'} elseif ($GroundLab) {'GroundLab'} else {'ActionLab'}
    $probeSources=@("tools\$probe.cs")
    if ($WindowProbe) {$probeSources+='tools\NativePanels.cs'}
    & $compiler @refs /define:ATLEYRA_LAB "/main:Orbit.$probe" "/out:build\$probe.exe" build\Version.g.cs src\*.cs tools\LabPaths.cs @probeSources
    if ($LASTEXITCODE) {throw 'Lab compilation failed'}
    return
}
if ($Preview -or $Store) {
    if (($Preview -and $Store) -or $PhoneLab -or $MeasureModel -or $ReplayModel -or $WindowLab -or $TestWindow -or $Gallery -or $FullGallery -or $Challenge -or $Walk) {throw 'Select a single target. Only -Check can be combined.'}
    $variant=if ($VisionPreview) {'vision-preview'} elseif ($Preview) {'preview'} else {'store-app'}
    $symbol=if ($VisionPreview) {'ATLEYRA_PREVIEW;VISION_PREVIEW'} elseif ($Preview) {'ATLEYRA_PREVIEW'} else {'STORE_EDITION'}
    $folder="build\$variant"
    $null=New-Item -ItemType Directory -Force -Path $folder
    $target=if ($VisionPreview) {"$folder\Atleyra-Vision.exe"} elseif ($Preview) {"$folder\Atleyra-Preview.exe"} else {"$folder\Atleyra.exe"}
    $probeFiles=@()
    if ($VisionPreview) {$probeFiles+='tools\VisionPreviewCheck.cs'}
    & $compiler @refs "/define:$symbol" /target:winexe /win32icon:build\Atleyra.ico "/out:$target" build\Version.g.cs src\*.cs @probeFiles
    if ($LASTEXITCODE) {throw "$variant compilation failed"}
    if($Check) {
        $proc=Start-Process -FilePath $target -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
        if ($proc.ExitCode) {throw "Checks failed. See $folder\check.log"}
        Get-Content "$folder\check.log" -Encoding UTF8
    }
    Write-Output "Ready: $target"
    return
}
if ($PhoneLab) {
    if ($MeasureModel -or $ReplayModel -or $Check -or $WindowLab -or $TestWindow -or $Gallery -or $FullGallery) {throw 'Use -PhoneLab on its own.'}
    & $compiler @refs /define:PHONE_LAB /main:Orbit.PhoneLab /out:build\PhoneLab.exe build\Version.g.cs src\*.cs tools\PhoneLab.cs
    if ($LASTEXITCODE) {throw 'Phone lab compilation failed'}
    return
}
if (($Challenge -or $Walk -or $ModelRoot) -and !$MeasureModel) {throw 'Use -Challenge, -Walk or -ModelRoot with -MeasureModel.'}
if ($Challenge -and $Walk) {throw 'Select one benchmark per run.'}
if ($ReplayModel) {
    if ($MeasureModel -or $Check -or $WindowLab -or $TestWindow -or $Gallery -or $FullGallery) {throw 'Use -ReplayModel on its own.'}
    & $compiler @refs /main:Orbit.ActionReplay /out:build\ActionReplay.exe build\Version.g.cs src\*.cs tools\ActionReplay.cs
    if ($LASTEXITCODE) {throw 'Replay compilation failed'}
    & .\build\ActionReplay.exe $ReplayModel
    if ($LASTEXITCODE) {throw 'Model replay failed'}
    return
}
if ($MeasureModel) {
    if ($Check -or $WindowLab -or $TestWindow -or $Gallery -or $FullGallery) {throw 'Use -MeasureModel on its own.'}
    & $compiler @refs /define:ATLEYRA_LAB /main:Orbit.ActionMatrix /out:build\ActionMatrix.exe build\Version.g.cs src\*.cs tools\LabPaths.cs tools\ActionMatrix.cs tools\ActionWalk.cs
    if ($LASTEXITCODE) {throw 'Model measurement compilation failed'}
    $options = @($MeasureModel)
    if ($ModelRoot) {$options += (Get-Item -LiteralPath $ModelRoot).FullName}
    elseif ($Challenge -or $Walk) {$options += '-'}
    if ($Challenge) {$options += 'challenge'}
    if ($Walk) {$options += 'walk'}
    & .\build\ActionMatrix.exe @options
    if ($LASTEXITCODE) {throw 'Model measurement failed'}
    return
}
if ($WindowLab) {
    if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted') {throw 'Use only in Windows CI.'}
    & $compiler @refs /main:Orbit.WindowLab /out:build\WindowLab.exe build\Version.g.cs src\*.cs tools\WindowLab.cs tools\IslandLab.cs tools\BrowserLab.cs
    if ($LASTEXITCODE) {throw 'Window test compilation failed'}
    & .\build\WindowLab.exe
    if ($LASTEXITCODE) {throw 'Isolated window interaction failed'}
    return
}
if ($Gallery) {
    $files = @('/define:GALLERY','tools\Gallery.cs','tools\LiveGallery.cs','tools\AgentGallery.cs')
    & $compiler @refs /target:winexe /win32icon:build\Atleyra.ico /out:build\Gallery.exe build\Version.g.cs src\*.cs @files
    if ($LASTEXITCODE) {throw 'Gallery compilation failed'}
    $null = New-Item -ItemType Directory -Force -Path 'docs','build/agent-frames','build/guide-frames','build/tour-frames','build/music-frames','build/live-frames','build/layout-frames','build/states-frames'
    $proc = Start-Process -FilePath '.\build\Gallery.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) { throw 'Gallery rendering failed. See build\check.log' }
    $palette='format=rgb24,split[frames][copy];[copy]palettegen=stats_mode=diff[pal];[frames][pal]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle'
    & ffmpeg -y -loglevel error -framerate 20 -i 'build/live-frames/%03d.png' -filter_complex $palette -frames:v 144 -loop 0 docs/aylbi-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render aylbi animation'}
    Copy-Item build/live-frames/061.png docs/aylbi-23.gif.png -Force
    if (!$FullGallery) {return}
    & ffmpeg -y -loglevel error -framerate 25 -i 'build/agent-frames/%03d.png' -filter_complex $palette -frames:v 220 -loop 0 docs/agent-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render agent animation'}
    Copy-Item build/agent-frames/125.png docs/agent-23.gif.png -Force
    & ffmpeg -y -loglevel error -framerate 25 -i 'build/guide-frames/%03d.png' -filter_complex $palette -frames:v 360 -loop 0 docs/tour-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render tour animation'}
    Copy-Item build/guide-frames/162.png docs/tour-23.gif.png -Force
    & ffmpeg -y -loglevel error -framerate 15 -i 'build/music-frames/%03d.png' -filter_complex $palette -frames:v 132 -loop 0 docs/music-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render music animation'}
    Copy-Item build/music-frames/094.png docs/music-23.gif.png -Force
    & ffmpeg -y -loglevel error -framerate 16 -i 'build/layout-frames/%03d.png' -filter_complex $palette -frames:v 136 -loop 0 docs/layout-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render layout animation'}
    Copy-Item build/layout-frames/088.png docs/layout-23.gif.png -Force
    & ffmpeg -y -loglevel error -framerate 20 -i 'build/states-frames/%03d.png' -filter_complex $palette -frames:v 184 -loop 0 docs/states-23.gif
    if ($LASTEXITCODE) {throw 'Cannot render states animation'}
    Copy-Item build/states-frames/056.png docs/states-23.gif.png -Force
    return
}
if ($TestWindow) {
    & $compiler @refs /define:TEST_WINDOW /target:winexe /win32icon:build\Atleyra.ico /out:build\OrbitTest.exe build\Version.g.cs src\*.cs
    if ($LASTEXITCODE) {throw 'Test window compilation failed'}
    return
}
& $compiler @refs /target:winexe /win32icon:build\Atleyra.ico /out:build\Atleyra.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Compilation failed'}
# Keep the PE OriginalFilename expected by older signed manifests.
# Both old names now contain the same client, artwork and features.
& $compiler @refs /target:winexe /win32icon:build\Atleyra.ico /out:build\Atleyra-Lite.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Legacy filename compilation failed'}
# Older signed clients enforce both OriginalFilename and ProductName.
# Compatibility binaries run the same UI and switch to the new feed after installation.
& $compiler @refs /define:ORBIT_PACKAGE /target:winexe /win32icon:build\Atleyra.ico /out:build\Orbit.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Legacy full package compilation failed'}
& $compiler @refs /define:ORBIT_PACKAGE /target:winexe /win32icon:build\Atleyra.ico /out:build\Orbit-Lite.exe build\Version.g.cs src\*.cs
if ($LASTEXITCODE) {throw 'Legacy Lite package compilation failed'}
if ($Check) {
    $proc = Start-Process -FilePath '.\build\Atleyra-Lite.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {throw 'Legacy filename checks failed. See build\check.log'}
    Copy-Item build\check.log build\lite-check.log -Force
    Get-Content build\lite-check.log -Encoding UTF8
    $proc = Start-Process -FilePath '.\build\Atleyra.exe' -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($proc.ExitCode -ne 0) {throw 'Checks failed. See build\check.log'}
    Get-Content build\check.log -Encoding UTF8
}
Copy-Item -LiteralPath 'build\Atleyra.exe' -Destination 'Atleyra.exe' -Force
Write-Host 'Ready: Atleyra.exe'
