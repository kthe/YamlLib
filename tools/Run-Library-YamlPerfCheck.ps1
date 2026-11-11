[CmdletBinding()]
param(
    [ValidateSet("Lib1", "Lib2")]
    [string]$Library,
    [switch]$ShortRun
)

$ErrorActionPreference = "Stop"
$yamlLib1Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$yamlLib2Root = (Resolve-Path (Join-Path $yamlLib1Root "..\yaml_lib2")).Path
if ([string]::IsNullOrWhiteSpace($Library)) {
    $currentPath = [IO.Path]::GetFullPath((Get-Location).Path).TrimEnd('\')
    if ($currentPath -eq $yamlLib1Root -or
        $currentPath.StartsWith($yamlLib1Root + '\', [StringComparison]::OrdinalIgnoreCase)) {
        $Library = "Lib1"
    }
    elseif ($currentPath -eq $yamlLib2Root -or
        $currentPath.StartsWith($yamlLib2Root + '\', [StringComparison]::OrdinalIgnoreCase)) {
        $Library = "Lib2"
    }
    else {
        throw "Run from either repository root, or specify -Library Lib1 or -Library Lib2."
    }
}

$dataDirectory = "C:\temp77\perf"
$resultsDirectory = Join-Path $dataDirectory "results"
$assessmentScript = Join-Path $PSScriptRoot "Compare-Latest-YamlBenchmarks.ps1"
$startedUtc = [DateTime]::UtcNow
$job = if ($ShortRun) { "ShortRun" } else { "Dry" }
$projectRoot = if ($Library -eq "Lib1") { $yamlLib1Root } else { $yamlLib2Root }
$projectName = if ($Library -eq "Lib1") { "YamlLib1" } else { "YamlLib2" }
$latestName = if ($Library -eq "Lib1") { "lib1_latest.csv" } else { "lib2_latest.csv" }
$logPath = Join-Path $env:TEMP "YamlLib-$Library-$($startedUtc.ToString('yyyyMMdd-HHmmss-fffffff')).log"
$previousDataDirectory = $env:YAMLLIB_BENCHMARK_DATA
$benchmarkExitCode = $null
$assessmentSucceeded = $false
$env:YAMLLIB_BENCHMARK_DATA = $dataDirectory

try {
    Write-Host "Running $Library full-matrix $job benchmark; output is captured."
    Push-Location -LiteralPath $projectRoot
    try {
        if ($ShortRun) {
            & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job short *> $logPath
        }
        else {
            & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job dry -i *> $logPath
        }
        $benchmarkExitCode = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }

    if ($benchmarkExitCode -ne 0) {
        Get-Content -LiteralPath $logPath -Tail 80 | Write-Host
        throw "$Library BenchmarkDotNet run failed with exit code $benchmarkExitCode. Full log retained at $logPath"
    }

    $latestPath = Join-Path $resultsDirectory $latestName
    $metadataPath = [IO.Path]::ChangeExtension($latestPath, ".metadata.json")
    $metadata = Get-Content -LiteralPath $metadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($metadata.Project -cne $projectName -or
        [DateTimeOffset]::Parse([string]$metadata.GeneratedUtc).UtcDateTime -lt $startedUtc) {
        throw "$Library benchmark did not publish a fresh, matching latest report."
    }

    Write-Host "Benchmark complete; comparing against the other library's latest compatible report."
    & $assessmentScript
    if (-not $?) {
        throw "Benchmark completed, but the latest reports could not be compared. Ensure both use the same job and case set."
    }
    $assessmentSucceeded = $true
}
finally {
    $env:YAMLLIB_BENCHMARK_DATA = $previousDataDirectory
    if ($assessmentSucceeded -and (Test-Path -LiteralPath $logPath)) {
        Remove-Item -LiteralPath $logPath -Force
    }
    elseif (Test-Path -LiteralPath $logPath) {
        Write-Host "Benchmark output log retained at $logPath"
    }
}
