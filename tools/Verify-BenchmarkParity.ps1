[CmdletBinding()]
param(
    [switch]$SourceOnly
)

$ErrorActionPreference = "Stop"
$yamlLib1Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$yamlLib2Root = (Resolve-Path (Join-Path $yamlLib1Root "..\yaml_lib2")).Path
$roots = @($yamlLib1Root, $yamlLib2Root)
$labels = @("YAMLLIB1", "YAMLLIB2")
$sharedFiles = @("BenchmarkCorpus.cs", "BenchmarkCases.cs", "Program.cs")
$dataDirectory = "C:\temp77\perf"
$manifestPath = Join-Path $dataDirectory "manifest.tsv"
$previousDataDirectory = $env:YAMLLIB_BENCHMARK_DATA
$env:YAMLLIB_BENCHMARK_DATA = $dataDirectory

try {
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        throw "Shared YAML corpus not found at $manifestPath. Run tools\Generate-Shared-YamlCorpus.ps1."
    }

    foreach ($index in 0..1) {
        $projectFile = Join-Path $roots[$index] "benchmarks\YamlLib.Benchmarks\YamlLib.Benchmarks.csproj"
        if ((Get-Content -LiteralPath $projectFile -Raw) -notmatch "<DefineConstants>.*$($labels[$index])") {
            throw "$($labels[$index]) label is not configured in $projectFile"
        }

        foreach ($file in $sharedFiles) {
            $left = Join-Path $roots[0] "benchmarks\YamlLib.Benchmarks\$file"
            $right = Join-Path $roots[1] "benchmarks\YamlLib.Benchmarks\$file"
            if ((Get-FileHash -LiteralPath $left -Algorithm SHA256).Hash -ne
                (Get-FileHash -LiteralPath $right -Algorithm SHA256).Hash) {
                throw "Shared benchmark source differs: $file"
            }
        }
    }

    if ($SourceOnly) {
        Write-Output "PASS: shared benchmark source, labels, and shared YAML corpus path match."
        return
    }

    $manifests = @()
    foreach ($root in $roots) {
        $project = Join-Path $root "benchmarks\YamlLib.Benchmarks\YamlLib.Benchmarks.csproj"
        & dotnet build $project -c Release --nologo
        if ($LASTEXITCODE -ne 0) {
            throw "Benchmark project failed to build: $project"
        }

        Push-Location -LiteralPath $root
        try {
            $manifest = & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks --no-build -- --corpus-manifest
            if ($LASTEXITCODE -ne 0) {
                throw "Could not verify the shared YAML corpus in $project"
            }
            $manifests += ,($manifest -join "`n")
        }
        finally {
            Pop-Location
        }
    }

    if ($manifests[0] -cne $manifests[1]) {
        throw "YamlLib1 and YamlLib2 did not read the same YAML fixture manifest."
    }

    Write-Output "PASS: benchmark sources match and both builds verified the same 15 YAML fixture files and SHA-256 hashes."
}
finally {
    $env:YAMLLIB_BENCHMARK_DATA = $previousDataDirectory
}
