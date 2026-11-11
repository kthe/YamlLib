param(
    [ValidateSet('All', 'Typed', 'Configuration')]
    [string]$Scenario = 'All',
    [string]$DotnetExe = $(if (Test-Path -LiteralPath 'C:\temp77\dotnet11\dotnet.exe') {
        'C:\temp77\dotnet11\dotnet.exe'
    } else {
        'dotnet'
    }),
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $PSScriptRoot 'YamlLib.PackageBenchmarks\YamlLib.PackageBenchmarks.csproj'
$nugetConfig = Join-Path $PSScriptRoot 'NuGet.Config'
$dotnet = (Get-Command $DotnetExe -ErrorAction Stop).Source
$fixture = 'C:\temp77\perf\appsettings-large.yaml'
$lockPath = 'C:\temp77\perf\benchmark.lock'

if ($Scenario -ne 'Typed' -and -not (Test-Path -LiteralPath $fixture)) {
    throw "Configuration benchmark fixture is missing: $fixture"
}

if (-not $OutputDirectory) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $OutputDirectory = Join-Path $repo "artifacts\package-benchmarks-$stamp"
}
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$logPath = Join-Path $OutputDirectory 'run.log'

& $dotnet restore $project --configfile $nugetConfig --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw 'Package benchmark restore failed.' }
& $dotnet build $project -c Release --no-restore --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw 'Package benchmark build failed.' }

$filter = switch ($Scenario) {
    'Typed' { '*TypedPackageBenchmarks*' }
    'Configuration' { '*ConfigurationPackageBenchmarks*' }
    default { '*PackageBenchmarks*' }
}

New-Item -ItemType Directory -Path (Split-Path $lockPath) -Force | Out-Null
$lock = $null
for ($attempt = 0; $attempt -lt 60 -and $null -eq $lock; $attempt++) {
    try {
        $lock = [System.IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
    } catch [System.IO.IOException] {
        Start-Sleep -Seconds 1
    }
}
if ($null -eq $lock) { throw "Could not acquire benchmark lock: $lockPath" }

try {
    & $dotnet run --project $project -c Release -f net11.0 --no-build --no-restore -- `
        --filter $filter --runtimes net48 net10.0 net11.0 `
        --warmupCount 2 --iterationCount 5 --iterationTime 200 `
        --cli $dotnet --artifacts $OutputDirectory *> $logPath
    if ($LASTEXITCODE -ne 0) {
        Get-Content -LiteralPath $logPath -Tail 60
        throw 'Package benchmark failed.'
    }

    $expected = @{}
    if ($Scenario -in @('All', 'Typed')) { $expected['TypedPackageBenchmarks'] = 24 }
    if ($Scenario -in @('All', 'Configuration')) { $expected['ConfigurationPackageBenchmarks'] = 6 }
    foreach ($entry in $expected.GetEnumerator()) {
        $csv = Join-Path $OutputDirectory "results\$($entry.Key)-report.csv"
        if (-not (Test-Path -LiteralPath $csv)) { throw "Benchmark report is missing: $csv" }
        $count = @(Import-Csv -LiteralPath $csv).Count
        if ($count -ne $entry.Value) {
            throw "Expected $($entry.Value) rows in $csv; found $count."
        }
        Write-Output $csv
    }
} finally {
    $lock.Dispose()
}

Write-Output "Benchmark log: $logPath"
