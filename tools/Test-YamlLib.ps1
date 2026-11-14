[CmdletBinding()]
param(
    [switch]$Conformance,
    [switch]$Benchmarks,
    [switch]$Legacy
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$artifactRoot = Join-Path $root "artifacts"

function Invoke-Check {
    param(
        [Parameter(Mandatory)] [string]$File,
        [Parameter(Mandatory)] [string[]]$Arguments
    )

    Write-Host "> $File $($Arguments -join ' ')" -ForegroundColor Cyan
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Command failed with exit code ${LASTEXITCODE}: $File $($Arguments -join ' ')"
    }
}

Push-Location -LiteralPath $root
try {
    Invoke-Check "dotnet" @("restore", "YamlLib.slnx")
    Invoke-Check "dotnet" @("test", "tests/YamlLib.Tests/YamlLib.Tests.csproj", "-c", "Release", "-f", "net10.0")
    Invoke-Check "dotnet" @("test", "tests/YamlLib.Tests/YamlLib.Tests.csproj", "-c", "Release", "-f", "net11.0")
    Invoke-Check "dotnet" @("test", "tests/YamlLib.PublicApi.Tests/YamlLib.PublicApi.Tests.csproj", "-c", "Release")

    if ($Legacy) {
        Invoke-Check "dotnet" @("test", "tests/YamlLib.FallbackTests/YamlLib.FallbackTests.csproj", "-c", "Release")
    }

    Invoke-Check "dotnet" @("build", "YamlLib.slnx", "-c", "Release")
    Invoke-Check "dotnet" @("pack", "src/YamlLib/YamlLib.csproj", "-c", "Release", "-o", "$artifactRoot/packages")
    Invoke-Check "dotnet" @("pack", "src/YamlLib.Configuration/YamlLib.Configuration.csproj", "-c", "Release", "-o", "$artifactRoot/packages")

    if ($Conformance) {
        Invoke-Check "pwsh" @("-File", "tools/Run-YamlTestSuite.ps1")
    }

    if ($Benchmarks) {
        Invoke-Check "pwsh" @("-File", "tools/Run-Public-Benchmarks.ps1", "-Job", "Short")
        Invoke-Check "dotnet" @("run", "--project", "benchmarks/YamlLib.TypedBenchmarks", "-c", "Release", "--", "--job", "short", "--runtimes", "net10.0", "net11.0", "--artifacts", "$artifactRoot/typed")
        Invoke-Check "dotnet" @("run", "--project", "benchmarks/YamlLib.ExternalBenchmarks", "-c", "Release", "--", "--filter", "*RealWorldYamlBenchmarks*", "--job", "short", "--runtimes", "net10.0", "net11.0", "--artifacts", "$artifactRoot/real-world")
        Invoke-Check "dotnet" @("run", "--project", "benchmarks/YamlLib.ExternalBenchmarks", "-c", "Release", "--", "--filter", "*LargeTypedYamlBenchmarks*", "--job", "short", "--runtimes", "net10.0", "net11.0", "--artifacts", "$artifactRoot/large-typed")
        Invoke-Check "dotnet" @("run", "--project", "benchmarks/YamlLib.RuntimeBenchmarks", "-c", "Release", "--", "--job", "short", "--runtimes", "net10.0", "net11.0", "--artifacts", "$artifactRoot/runtime")
    }
}
finally {
    Pop-Location
}

Write-Host "Verification complete. Generated output: $artifactRoot" -ForegroundColor Green
