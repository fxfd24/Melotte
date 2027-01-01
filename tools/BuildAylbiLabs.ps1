# Windows PowerShell, x64. No network, app profile or desktop input.
# Compile the same adapters against a pinned production revision and this checkout.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$baseline = '5f9a5361d3c11fe85b1c7c434deb5f3a10784e40'
$baseVersion = git show "${baseline}:VERSION"
if ($LASTEXITCODE -ne 0 -or $baseVersion -ne '2.7.0') {throw 'Expected the local 2.7.0 source revision.'}
. .\build.ps1 -ActionLab
. .\build.ps1 -GroundLab

$fixture = 'build\.checks\lab-5f9a536'
$null = New-Item -ItemType Directory -Force -Path $fixture
git archive --format=zip --output="$fixture\base.zip" $baseline -- 'src/*.cs'
if ($LASTEXITCODE -ne 0) {throw 'Cannot read local source reference'}
Expand-Archive -LiteralPath "$fixture\base.zip" -DestinationPath $fixture -Force
$files = @(git ls-tree -r --name-only $baseline -- src)
if ($LASTEXITCODE -ne 0) {throw 'Cannot list local reference sources'}
$original = @($files | Where-Object {$_ -match '^src/[^/]+\.cs$'} | ForEach-Object { Join-Path $fixture $_ })
if ($original.Count -eq 0) {throw 'No reference sources'}
$workingVersion = (Get-Content -Raw -LiteralPath 'VERSION').Trim()
$metadata = (Get-Content -Raw -LiteralPath 'build\Version.g.cs').Replace($workingVersion, $baseVersion)
Set-Content -LiteralPath "$fixture\Version.g.cs" -Value $metadata -Encoding ascii
if ($workingVersion -ne $baseVersion) {
    Write-Warning 'Only source code and version metadata differ. Model catalog and other resources come from this checkout.'
}
foreach ($name in 'ActionLab','GroundLab') {
    & $compiler @refs "/main:Orbit.$name" "/out:build\$name-reference.exe" "$fixture\Version.g.cs" @original "tools\$name.cs"
    if ($LASTEXITCODE -ne 0) {throw "Cannot build $name reference"}
}
Write-Output 'Ready: ActionLab and GroundLab, reference and working tree. No tasks run.'
