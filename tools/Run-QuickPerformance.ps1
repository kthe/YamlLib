#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$PythonExe = 'python',
    [string]$PythonLibraryPath = $env:YAMLLIB_PYTHON_LIBRARY_PATH,
    [string]$Compare
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runId = 'quick-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
$run = Join-Path $root "artifacts\$runId"
New-Item -ItemType Directory -Path $run | Out-Null
$timer = [Diagnostics.Stopwatch]::StartNew()

function Invoke-Bounded([string]$Executable, [string[]]$ProcessArguments, [string]$LogPath, [switch]$Benchmark) {
    $remaining = 30000 - [int]$timer.ElapsedMilliseconds
    if ($remaining -le 0) { throw 'The 30-second budget expired. No completed report was published.' }
    $start = [Diagnostics.ProcessStartInfo]::new($Executable)
    $start.WorkingDirectory = $root
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in $ProcessArguments) { $start.ArgumentList.Add($argument) }
    if ($Benchmark) {
        # Avoid measuring tier-0 -> tier-1 transitions in this short screen.
        # Both runtime processes receive exactly the same setting.
        $start.Environment['DOTNET_TieredCompilation'] = '0'
        $start.Environment['YAMLLIB_SIZE_FIXTURES'] = Join-Path (Split-Path $LogPath) 'fixtures'
    }
    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $start
    try {
        if (-not $process.Start()) { throw "Could not start $Executable" }
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $finished = $process.WaitForExit($remaining)
        if (-not $finished) {
            $process.Kill($true)
            $process.WaitForExit()
        }
        $text = $stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult()
        [IO.File]::WriteAllText($LogPath, $text)
        if (-not $finished) { throw 'The 30-second budget expired. No completed report was published. Logs are retained; first restore or a busy machine can exceed the budget.' }
        if ($process.ExitCode -ne 0) {
            Write-Host ($text -split "`n" | Select-Object -Last 15 | Out-String)
            throw "Process failed ($($process.ExitCode)); see $LogPath"
        }
    } finally { $process.Dispose() }
}

$previousPythonPath = $env:PYTHONPATH
try {
    if ($PythonLibraryPath) {
        $env:PYTHONPATH = $PythonLibraryPath
        if ($previousPythonPath) { $env:PYTHONPATH += [IO.Path]::PathSeparator + $previousPythonPath }
    }
    Invoke-Bounded $PythonExe @('-c', 'import matplotlib') (Join-Path $run 'python.log')
    Write-Host 'Building the three-size benchmark...'
    Invoke-Bounded 'dotnet' @('build', 'benchmarks/YamlLib.SizeBenchmarks/YamlLib.SizeBenchmarks.csproj', '-c', 'Release', '--verbosity', 'quiet', '-p:NuGetAudit=false') (Join-Path $run 'build.log')
    foreach ($major in @(10, 11)) {
        $destination = Join-Path $run "net$major"
        New-Item -ItemType Directory -Path $destination | Out-Null
        Write-Host "Measuring small / 4 KB / 256 KB on .NET $major..."
        $dll = Join-Path $root "benchmarks/YamlLib.SizeBenchmarks/bin/Release/net$major.0/YamlLib.SizeBenchmarks.dll"
        Invoke-Bounded 'dotnet' @($dll, '--filter', '*SizeBenchmarks*', '--artifacts', $destination) (Join-Path $destination 'run.log') -Benchmark
    }
    $manifest = [ordered]@{
        run_id = $runId
        utc = [DateTime]::UtcNow.ToString('O')
        benchmark_seconds = $timer.Elapsed.TotalSeconds
        budget_seconds = 30
        tiered_compilation = $false
        cpu = [Environment]::GetEnvironmentVariable('PROCESSOR_IDENTIFIER')
        os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
    }
    $manifest | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $run 'manifest.json')
    Write-Host 'Writing the two-chart report...'
    $reportArgs = @((Join-Path $root 'benchmarks/BenchmarkCharts/write_quick_report.py'), '--run', $run)
    if ($Compare) { $reportArgs += @('--compare', (Resolve-Path -LiteralPath $Compare).Path) }
    Invoke-Bounded $PythonExe $reportArgs (Join-Path $run 'report.log')
    $manifest['total_seconds'] = $timer.Elapsed.TotalSeconds
    $manifest | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $run 'manifest.json')
    Write-Host ('Completed 36 measurements and both charts in {0:N2} seconds.' -f $timer.Elapsed.TotalSeconds)
    Write-Output (Join-Path $root 'docs/performance/latest.md')
} finally { $env:PYTHONPATH = $previousPythonPath }
