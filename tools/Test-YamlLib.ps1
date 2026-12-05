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
    Invoke-Check "dotnet" @("test", "YamlLib.slnx", "-c", "Release", "--no-restore")

    if ($Legacy) {
        Invoke-Check "dotnet" @("test", "tests/YamlLib.FallbackTests/YamlLib.FallbackTests.csproj", "-c", "Release")
    }

    Invoke-Check "dotnet" @("build", "YamlLib.slnx", "-c", "Release")
    & (Join-Path $PSScriptRoot "Format-YamlLib.ps1")
    Invoke-Check "dotnet" @("run", "--project", "tools/YamlLib.CodeQuality", "-c", "Release", "--", ".")
    Invoke-Check "dotnet" @("run", "--project", "tools/YamlLib.CodeQuality", "-c", "Release", "--no-build", "--", "--self-test")
    Invoke-Check "dotnet" @("pack", "src/YamlLib/YamlLib.csproj", "-c", "Release", "-o", "$artifactRoot/packages")

    if ($Conformance) {
        Invoke-Check "pwsh" @("-File", "tools/Run-YamlTestSuite.ps1")
    }

    if ($Benchmarks) {
        Invoke-Check "pwsh" @("-File", "tools/Run-Public-Benchmarks.ps1", "-Job", "Short")
        Invoke-Check "pwsh" @("-File", "tools/Run-QuickPerformance.ps1")
    }
}
finally {
    Pop-Location
}

Write-Host "Verification complete. Generated output: $artifactRoot" -ForegroundColor Green
