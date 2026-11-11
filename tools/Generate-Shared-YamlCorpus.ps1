[CmdletBinding()]
param(
    [string]$DataDirectory = "C:\temp77\perf"
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$previousDataDirectory = $env:YAMLLIB_BENCHMARK_DATA
$env:YAMLLIB_BENCHMARK_DATA = $DataDirectory

try {
    Push-Location -LiteralPath $root
    try {
        & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --generate-shared-corpus $DataDirectory
        if ($LASTEXITCODE -ne 0) {
            throw "Could not generate the shared YAML benchmark corpus at $DataDirectory."
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    $env:YAMLLIB_BENCHMARK_DATA = $previousDataDirectory
}
