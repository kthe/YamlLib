[CmdletBinding()]
param(
    [switch]$Rebuild,
    [switch]$Open,
    [string]$PythonExe = 'python',
    [string]$PythonLibraryPath
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$dashboard = Join-Path $root 'artifacts\performance-dashboard\index.html'
if ($Rebuild -or -not (Test-Path -LiteralPath $dashboard)) {
    $previousPythonPath = $env:PYTHONPATH
    try {
        if ($PythonLibraryPath) {
            $env:PYTHONPATH = $PythonLibraryPath
            if ($previousPythonPath) { $env:PYTHONPATH += [IO.Path]::PathSeparator + $previousPythonPath }
        }
        & $PythonExe (Join-Path $root 'benchmarks\BenchmarkCharts\build_dashboard.py') --repo $root
        if ($LASTEXITCODE -ne 0) { throw 'Dashboard generation failed. See the chart README for dependencies and required reports.' }
    } finally {
        $env:PYTHONPATH = $previousPythonPath
    }
}
Write-Output $dashboard
if ($Open) { Start-Process -FilePath $dashboard -WindowStyle Hidden }
