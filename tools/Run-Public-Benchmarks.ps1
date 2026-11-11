[CmdletBinding()]
param(
    [ValidateSet("Dry", "Short", "Default")]
    [string]$Job = "Dry",
    [string]$Filter = "*"
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$dataDirectory = Join-Path $root "artifacts\public-benchmark-data"
$artifactsDirectory = Join-Path $root "artifacts\public-benchmarks"
$previousDataDirectory = $env:YAMLFORGE_BENCHMARK_DATA

try {
    Push-Location -LiteralPath $root
    try {
        & dotnet run -c Release --project benchmarks\YamlForge.Benchmarks -- --generate-shared-corpus $dataDirectory
        if ($LASTEXITCODE -ne 0) {
            throw "Could not generate the deterministic benchmark corpus."
        }

        $env:YAMLFORGE_BENCHMARK_DATA = $dataDirectory
        $arguments = @("--filter", $Filter, "--artifacts", $artifactsDirectory)
        if ($Job -eq "Dry") {
            $arguments += @("--job", "dry", "-i")
        }
        elseif ($Job -eq "Short") {
            $arguments += @("--job", "short")
        }

        & dotnet run -c Release --project benchmarks\YamlForge.Benchmarks -- @arguments
        if ($LASTEXITCODE -ne 0) {
            throw "BenchmarkDotNet failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    $env:YAMLFORGE_BENCHMARK_DATA = $previousDataDirectory
}

Write-Host "Benchmark reports: $artifactsDirectory\results"
if ($Job -eq "Dry") {
    Write-Host "Dry is a functional smoke run only; do not use it as timing evidence."
}
