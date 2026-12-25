param([Parameter(Mandatory)][string]$Version, [switch]$Preview, [switch]$Lite)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
$root = Split-Path -Parent $PSScriptRoot
$notes = Get-Content -Raw -Encoding UTF8 (Join-Path $root "releases/$Version.json") | ConvertFrom-Json
if ($notes.version -cne $Version -or !$notes.highlights.Count) { throw 'Release notes must match VERSION' }
$file = if ($Lite) {'build/Atleyra-News-Lite.zip'} else {'build/Atleyra-News.zip'}
$output = [IO.File]::Create((Join-Path $root $file))
$archive = [IO.Compression.ZipArchive]::new($output,[IO.Compression.ZipArchiveMode]::Create)
try {
    for ($i=0; $i -lt $notes.highlights.Count; $i++) {
        $media = $notes.highlights[$i].media
        if ($media -cnotmatch '^[a-z0-9._-]+\.(png|gif)$') { throw 'Invalid media name' }
        $path = Join-Path $root "docs/$media"
        if ($Preview -and !(Test-Path -LiteralPath $path)) { continue }
        # Lite embeds the same static illustration as the website.
        if ($Lite -and $media.EndsWith('.gif') -and (Test-Path -LiteralPath "$path.png" -PathType Leaf)) {
            $path += '.png'
        }
        $image = [Drawing.Image]::FromFile($path)
        try {
            $count = if ($path.EndsWith('.gif')) { $image.GetFrameCount([Drawing.Imaging.FrameDimension]::Time) } else {1}
            $frames = if ($Lite) {1} else {[Math]::Min(24,$count)}
            $width = if ($Lite) {340} elseif ($count -gt 1) { 500 } else { 720 }
            $height = [int]($image.Height*$width/$image.Width)
            for ($n=0; $n -lt $frames; $n++) {
                if ($count -gt 1) { $null = $image.SelectActiveFrame([Drawing.Imaging.FrameDimension]::Time,[int]([Math]::Floor($n*$count/$frames))) }
                $small = [Drawing.Bitmap]::new($width,$height)
                $g = [Drawing.Graphics]::FromImage($small)
                $stream = $archive.CreateEntry(('{0}-{1:D2}.jpg' -f $i,$n)).Open()
                $buffer = [IO.MemoryStream]::new()
                try {
                    $g.Clear([Drawing.Color]::FromArgb(13,16,22))
                    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                    $g.DrawImage($image,0,0,$width,$height)
                    $small.Save($buffer,[Drawing.Imaging.ImageFormat]::Jpeg)
                    $buffer.WriteTo($stream)
                } finally {
                    $buffer.Dispose()
                    $stream.Dispose()
                    $g.Dispose()
                    $small.Dispose()
                }
            }
        } finally { $image.Dispose() }
    }
} finally {
    $archive.Dispose()
    $output.Dispose()
}
