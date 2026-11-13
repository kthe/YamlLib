param(
    [string]$DotnetExe = 'dotnet',
    [string]$Filter = '*TypedThroughputBenchmarks*',
    [string[]]$Runtimes = @('net10.0', 'net11.0'),
    [switch]$Baseline,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$cli = (Get-Command $DotnetExe).Source
$project = Join-Path $PSScriptRoot 'YamlLib.TypedBenchmarks.csproj'
if (-not $OutputDirectory) {
    $label = if ($Baseline) { 'baseline' } else { 'optimized' }
    $OutputDirectory = Join-Path $repo ("artifacts\typed-$label-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$oldConfig = $env:RestoreConfigFile
$oldBaseline = $env:UseBaselinePackage
$lock = $null
try {
    $env:RestoreConfigFile = Join-Path $repo 'consumers\NuGet.Config'
    $env:UseBaselinePackage = $Baseline.IsPresent.ToString().ToLowerInvariant()
    # Match the shared lock used by the existing competition runners on Windows.
    $lockPath = if ($IsLinux -or $IsMacOS) { Join-Path ([System.IO.Path]::GetTempPath()) 'yamllib-benchmark.lock' } else { 'C:\temp77\perf\benchmark.lock' }
    New-Item -ItemType Directory -Path (Split-Path $lockPath) -Force | Out-Null
    $lock = [System.IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
    & $cli build $project -c Release --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark build failed.' }
    $log = Join-Path $OutputDirectory 'run.log'
    & $cli run --project $project -c Release -f net11.0 --no-build --no-restore -- `
        --filter $Filter --runtimes $Runtimes --warmupCount 3 --iterationCount 8 --iterationTime 250 `
        --cli $cli --artifacts $OutputDirectory *> $log
    if ($LASTEXITCODE -ne 0) { throw "Benchmark failed; see $log" }
    $reports = @(Get-ChildItem (Join-Path $OutputDirectory 'results') -Filter '*-report.csv')
    if ($reports.Count -eq 0) { throw "No benchmark results; see $log" }
    foreach ($report in $reports) {
        $rows = @(Import-Csv $report.FullName)
        if ($rows.Count -eq 0 -or ($rows | Where-Object { $_.Mean -eq 'NA' -or -not $_.Mean })) {
            throw "Incomplete report: $($report.FullName)"
        }
        Write-Output $report.FullName
    }
} finally {
    if ($null -ne $lock) { $lock.Dispose() }
    $env:RestoreConfigFile = $oldConfig
    $env:UseBaselinePackage = $oldBaseline
}
