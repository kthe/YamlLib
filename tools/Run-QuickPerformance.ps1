#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet(10, 11)]
    [int[]]$Runtime,
    [string]$OutputDirectory,
    [switch]$Reference
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ($OutputDirectory) {
    $OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
} else {
    $OutputDirectory = Join-Path $root 'artifacts/quick-performance'
}
$timer = [Diagnostics.Stopwatch]::StartNew()
$startedUtc = [DateTimeOffset]::UtcNow
$scratch = [IO.Directory]::CreateTempSubdirectory('yamllib-benchmark-').FullName

Push-Location -LiteralPath $root
try {
    $installed = & dotnet --list-runtimes
    if ($LASTEXITCODE -ne 0) { throw 'Could not list installed .NET runtimes.' }
    $available = @(10, 11 | Where-Object { $installed -match "^Microsoft\.NETCore\.App $_\.0\." })
    if (-not $Runtime) { $Runtime = if ($Reference) { @(10, 11) } else { @(11) } }
    $Runtime = @($Runtime | Sort-Object -Unique)
    if (-not $Runtime -or @($Runtime | Where-Object { $_ -notin $available }).Count -gt 0) {
        throw 'Install each requested .NET runtime (10.0 or 11.0) for the architecture of the dotnet command.'
    }
    if ($Reference -and $Runtime.Count -ne 2) { throw 'The repository reference uses both .NET 10 and .NET 11.' }

    $commit = 'Unavailable'
    $sourceState = 'Unavailable'
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $revision = & git rev-parse --verify HEAD 2>$null
        if ($LASTEXITCODE -eq 0) {
            $commit = $revision
            $changes = & git status --porcelain -- src/YamlLib src/YamlLib.SourceGeneration benchmarks/YamlLib.SizeBenchmarks tools/Run-QuickPerformance.ps1 Directory.Build.props global.json
            if ($LASTEXITCODE -eq 0) { $sourceState = if ($changes) { 'Modified' } else { 'Clean' } }
        }
    }

    $project = 'benchmarks/YamlLib.SizeBenchmarks/YamlLib.SizeBenchmarks.csproj'
    Write-Host 'Building the benchmark in Release…'
    & dotnet build $project -c Release --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark build failed. See the build output above (the repository uses the .NET 11 SDK).' }
    $buildSeconds = $timer.Elapsed.TotalSeconds

    $previousTiering = $env:DOTNET_TieredCompilation
    $previousFixtures = $env:YAMLLIB_SIZE_FIXTURES
    try {
        $env:DOTNET_TieredCompilation = '0'
        foreach ($major in $Runtime) {
            $run = Join-Path $scratch "net$major"
            [void][IO.Directory]::CreateDirectory($run)
            $env:YAMLLIB_SIZE_FIXTURES = Join-Path $run 'fixtures'
            $dll = "benchmarks/YamlLib.SizeBenchmarks/bin/Release/net$major.0/YamlLib.SizeBenchmarks.dll"

            Write-Host "Measuring 30 read/write cases on .NET $major…"
            $log = Join-Path $run 'benchmark.log'
            & dotnet exec --roll-forward LatestPatch $dll --filter '*SizeBenchmarks*' --artifacts $run *> $log
            if ($LASTEXITCODE -ne 0) {
                Get-Content -LiteralPath $log -Tail 70 | Write-Host
                throw "BenchmarkDotNet failed on .NET $major. Full log: $log"
            }
        }
    } finally {
        $env:DOTNET_TieredCompilation = $previousTiering
        $env:YAMLLIB_SIZE_FIXTURES = $previousFixtures
    }
    @{
        StartedUtc = $startedUtc.ToString('u')
        Commit = $commit
        SourceState = $sourceState
        RuntimeMajors = @($Runtime)
        BuildSeconds = $buildSeconds
        ElapsedSeconds = $timer.Elapsed.TotalSeconds
        IsReference = [bool]$Reference
    } | ConvertTo-Json | Set-Content -Encoding utf8 -LiteralPath (Join-Path $scratch 'run.json')

    & dotnet exec --roll-forward LatestPatch $dll --render-report $scratch $OutputDirectory
    if ($LASTEXITCODE -ne 0) { throw "Report generation failed. Benchmark output: $scratch" }
    Write-Host ('Completed {0} measurements and generated the report in {1:F1} seconds.' -f (30 * $Runtime.Count), $timer.Elapsed.TotalSeconds)
    # The scratch folder was created by this invocation and contains only its intermediate files.
    $resolvedScratch = (Resolve-Path -LiteralPath $scratch).Path
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if ([IO.Path]::GetDirectoryName($resolvedScratch) -eq [IO.Path]::TrimEndingDirectorySeparator($tempRoot) -and
        [IO.Path]::GetFileName($resolvedScratch).StartsWith('yamllib-benchmark-', [StringComparison]::Ordinal)) {
        Remove-Item -LiteralPath $resolvedScratch -Recurse -Force
    }
    Write-Output (Join-Path $OutputDirectory 'report.html')
} finally {
    Pop-Location
}
