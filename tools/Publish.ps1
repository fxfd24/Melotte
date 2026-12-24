# Run in PowerShell 7 on the Windows profile that owns the non-exportable signing key.
# Only a successful Windows x64 CI artifact for the current main commit can become a release.
[CmdletBinding()]
param([switch]$Publish,[switch]$SiteOnly)
$ErrorActionPreference='Stop'
if ($PSVersionTable.PSVersion -lt [version]'7.5') {throw 'Use PowerShell 7.5 or later.'}
Set-Location (Split-Path -Parent $PSScriptRoot)
. .\tools\Signing.ps1
$repo='fxfd24/Orbit'
$api="https://api.github.com/repos/$repo"
$version=(Get-Content VERSION -Raw).Trim()
if ($version -notmatch '^\d{1,5}\.\d{1,5}\.\d{1,5}$') {throw 'Invalid version'}
$tag="v$version"
$head=(git rev-parse HEAD)
if ($LASTEXITCODE -or (git branch --show-current) -ne 'main' -or (git status --porcelain)) {throw 'Expected a clean checkout of main.'}
if ((git remote get-url origin) -ne "https://github.com/$repo.git") {throw 'Unexpected remote'}
$env:GIT_TERMINAL_PROMPT='0'
$env:GCM_INTERACTIVE='Never'
$entry = "protocol=https" + [char]10 + "host=github.com" + [char]10 + "username=fxfd24" + [char]10 + [char]10 | git credential fill
$token=($entry | Where-Object {$_ -like 'password=*'}) -replace '^password=',''
if (!$token) {throw 'Git Credential Manager has no fxfd24 account.'}
$h=@{'User-Agent'='Orbit-Publisher';Authorization=('Bearer '+$token);Accept='application/vnd.github+json'}
$me=Invoke-RestMethod https://api.github.com/user -Headers $h
if ($me.login -ne 'fxfd24' -or $me.id -ne 92445614) {throw 'Wrong GitHub identity.'}
function Submit-OrbitApi([string]$Path,$Data,[string]$Method='Post') {
    $payload=[Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -Depth 20 -InputObject $Data -Compress))
    Invoke-RestMethod "$api/$Path" -Headers $h -Method $Method -ContentType 'application/json' -Body $payload
}
function Send-OrbitSite {
    $null=Submit-OrbitApi 'actions/workflows/pages.yml/dispatches' @{ref='main';inputs=@{version=$version}}
    Write-Host "Website build requested for $tag."
}
$latest=Invoke-RestMethod "$api/releases/latest" -Headers $h
if ($SiteOnly) {
    if($latest.tag_name -cne $tag) {throw 'The site can only use the published stable release.'}
    Send-OrbitSite
    return
}
if ([version]$version -le [version]($latest.tag_name.TrimStart('v'))) {throw 'VERSION must increase.'}
$remoteHead=(Invoke-RestMethod "$api/commits/main" -Headers $h).sha
if ($remoteHead -ne $head) {throw 'Local main differs from GitHub main.'}
$matchesRun=Invoke-RestMethod "$api/actions/workflows/build.yml/runs?branch=main&event=push&head_sha=$head" -Headers $h
$run=$matchesRun.workflow_runs | Where-Object { $_.head_sha -ceq $head -and $_.head_branch -ceq 'main' -and $_.event -eq 'push' } | Select-Object -First 1
if (!$run -or $run.conclusion -ne 'success') {throw 'Wait for successful Windows x64 CI on this main commit.'}
$artifacts=Invoke-RestMethod "$api/actions/runs/$($run.id)/artifacts" -Headers $h
$asset=$artifacts.artifacts | Where-Object { $_.name -ceq 'Orbit-Windows-x64' -and !$_.expired }
if (@($asset).Count -ne 1 -or $asset.digest -cnotmatch '^sha256:[a-f0-9]{64}$') {throw 'Missing verified CI package.'}
$folder=(New-Item -ItemType Directory -Force -Path "build\publisher\$version\$head").FullName
$zip=Join-Path $folder 'orbit-ci.zip'
# PowerShell 7 strips Authorization on redirects to the GitHub artifact storage host.
Invoke-WebRequest "$api/actions/artifacts/$($asset.id)/zip" -OutFile $zip -Headers $h -TimeoutSec 120
if (('sha256:'+(Get-FileHash $zip -Algorithm SHA256).Hash) -ne $asset.digest) {throw 'CI artifact digest mismatch.'}
$names=@('Orbit-Setup.exe','Orbit.exe','Orbit-News.zip','Orbit-Lite.exe','SHA256SUMS.txt')
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($archive.Entries.Count -ne $names.Count) {throw 'Unexpected artifact entries.'}
    foreach($name in $names) {
        $item=$archive.GetEntry($name)
        if (!$item -or $item.Length -le 0 -or $item.Length -gt 250MB) {throw "Invalid entry $name"}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($item,(Join-Path $folder $name),$true)
    }
} finally {$archive.Dispose()}
$sums=Get-Content (Join-Path $folder 'SHA256SUMS.txt')
function Get-OrbitPackage([string]$Name) {
    $file=Get-Item (Join-Path $folder $Name)
    $hash=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($sums -cnotcontains "$hash  $Name") {throw "Wrong SHA-256 for $Name."}
    if ($Name.EndsWith('.exe')) {
        $info=$file.VersionInfo
        if ($info.OriginalFilename -cne $Name -or $info.ProductName -ne 'Orbit' -or $info.FileVersion -ne "$version.0") {throw "Wrong binary version in $Name."}
    }
    return [ordered]@{size=$file.Length;sha256=$hash}
}
$notes=Get-Content "releases/$version.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable -DateKind String
$release=[ordered]@{schema=1;repository=$repo;notes=$notes;installer=(Get-OrbitPackage $names[0]);portable=(Get-OrbitPackage $names[1]);art=(Get-OrbitPackage $names[2]);lite=(Get-OrbitPackage $names[3])}
if ($release.notes.version -cne $version) {throw 'Wrong release notes.'}
$data=[Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $release -Depth 16 -Compress))
$signature=New-OrbitSignature -Data $data
$envelope=[ordered]@{payload=[Convert]::ToBase64String($data);signature=$signature}
$signed=Join-Path $folder 'Orbit.update.json'
Set-Content -LiteralPath $signed -Encoding ascii -Value (ConvertTo-Json -InputObject $envelope -Compress)
if ((Get-Item $signed).Length -gt 65536) {throw 'Update manifest exceeds 64 KiB.'}
& .\tools\VerifyRelease.ps1 -Manifest $signed -AsVersion $latest.tag_name.TrimStart('v')
$names+='Orbit.update.json'
python -X utf8 site/build.py
if ($LASTEXITCODE) {throw 'Website validation failed.'}
$body=Get-Content build/notes.md -Raw -Encoding UTF8
Write-Host "Verified and signed $tag from $head ($($run.html_url))"
if (!$Publish) {Write-Host "Dry run. No files published. $folder";return}
# A partially uploaded build remains a draft. Re-running can resume with identical files only.
$preexisting=git ls-remote --tags origin "refs/tags/$tag"
if($LASTEXITCODE -or ($preexisting -and ($preexisting -split '\s+')[0] -cne $head)) {throw 'Cannot release a tag pointing to another commit.'}
$all=Invoke-RestMethod "$api/releases?per_page=100" -Headers $h
$draft=$all | Where-Object tag_name -CEQ $tag | Select-Object -First 1
if ($draft -and (!$draft.draft -or $draft.target_commitish -ne $head)) {throw 'Version already exists, or the pending draft points to a different commit.'}
if (!$draft) {
    $draft=Submit-OrbitApi 'releases' @{tag_name=$tag;name="Orbit $tag";target_commitish=$head;draft=$true;prerelease=$false;body=$body}
}
if (!$draft.draft -or $draft.tag_name -cne $tag) {throw 'Could not verify the draft.'}
foreach ($name in $names) {
    $file=Join-Path $folder $name
    $existing=$draft.assets | Where-Object name -CEQ $name
    if (!$existing) {
        $uploadUri="https://uploads.github.com/repos/$repo/releases/$($draft.id)/assets?name=$name"
        $existing=Invoke-RestMethod $uploadUri -Method Post -Headers $h -ContentType 'application/octet-stream' -InFile $file -TimeoutSec 180
    }
    if ($existing.state -ne 'uploaded' -or $existing.digest -ne ('sha256:'+(Get-FileHash $file -Algorithm SHA256).Hash)) {throw "Remote checksum mismatch for $name"}
    Write-Host "Verified $name"
}
if ((Invoke-RestMethod "$api/commits/main" -Headers $h).sha -ne $head) {throw 'main advanced while packaging. Release left in drafts.'}
if ((Invoke-RestMethod "$api/releases/latest" -Headers $h).id -ne $latest.id) {throw 'A newer release appeared while packaging. Release left in drafts.'}
$published=Submit-OrbitApi "releases/$($draft.id)" @{draft=$false;make_latest='true';prerelease=$false;body=$body} 'Patch'
if ($published.draft -or $published.prerelease -or $published.tag_name -cne $tag) {throw 'Check the release state on GitHub.'}
Write-Host $published.html_url
Send-OrbitSite
