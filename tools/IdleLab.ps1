# Measure the real, portable Lite binary on a fresh Windows runner. No interaction with personal desktops.
$ErrorActionPreference='Stop'
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true') {throw 'Use only in Windows CI.'}
$exe=Join-Path (Split-Path -Parent $PSScriptRoot) 'build\Atleyra-Lite.exe'
$child=Start-Process -FilePath $exe -ArgumentList '--tray' -WindowStyle Hidden -PassThru
try {
    $child.Refresh()
    $allowed=$child.ProcessorAffinity.ToInt64()
    $child.ProcessorAffinity=[IntPtr]($allowed -band (-$allowed))
    if (!$child.WaitForInputIdle(9000) -or $child.WaitForExit(3000)) {throw 'Lite could not reach idle'}
    $child.Refresh()
    $cpu=$child.TotalProcessorTime
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $samples=foreach ($i in 1..8) {
        if ($child.WaitForExit(1000)) {throw 'Lite closed unexpectedly'}
        $child.Refresh()
        $child.WorkingSet64
    }
    $seconds=$timer.Elapsed.TotalSeconds
    $load=100*($child.TotalProcessorTime-$cpu).TotalSeconds/$seconds
    $avg=($samples | Measure-Object -Average).Average/1MB
    $peak=$child.PeakWorkingSet64/1MB
    Write-Host ('Atleyra Lite idle on 1 logical processor | {0:F1} s | CPU {1:F2}% | working set {2:F1} MiB mean | process peak {3:F1} MiB' -f $seconds,$load,$avg,$peak)
    if ($load -gt 40 -or $avg -gt 250) {throw 'Large regression in idle resource use'}
} finally {
    if (!$child.HasExited) {
        $null=$child.CloseMainWindow()
        if (!$child.WaitForExit(1000)) {$child.Kill();$child.WaitForExit()}
    }
    $child.Dispose()
}
