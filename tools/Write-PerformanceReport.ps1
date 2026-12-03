[CmdletBinding()]
param(
    [string]$RunId = '2026-12-03-short',
    [string]$Compare,
    [string]$PythonExe = 'python',
    [string]$PythonLibraryPath = $env:YAMLLIB_PYTHON_LIBRARY_PATH
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$quickIndex = Join-Path $root 'docs/performance/quick-latest.json'
if (-not $PSBoundParameters.ContainsKey('RunId') -and (Test-Path -LiteralPath $quickIndex)) {
    $snapshot = (Get-Content -LiteralPath $quickIndex -Raw | ConvertFrom-Json).snapshot
    $reportArgs = @((Join-Path $root 'benchmarks/BenchmarkCharts/write_quick_report.py'), '--snapshot', (Join-Path $root "docs/performance/$snapshot"))
} else {
    $reportArgs = @((Join-Path $root 'benchmarks/BenchmarkCharts/write_markdown_report.py'), '--repo', $root, '--run-id', $RunId)
    if (Test-Path -LiteralPath $quickIndex) { $reportArgs += '--appendix-only' }
}
if ($Compare) { $reportArgs += @('--compare', (Resolve-Path -LiteralPath $Compare).Path) }
$previousPythonPath = $env:PYTHONPATH
try {
    if ($PythonLibraryPath) {
        $env:PYTHONPATH = $PythonLibraryPath
        if ($previousPythonPath) { $env:PYTHONPATH += [IO.Path]::PathSeparator + $previousPythonPath }
    }
    & $PythonExe @reportArgs
    if ($LASTEXITCODE -ne 0) { throw 'Markdown report generation failed. No benchmarks were started.' }
} finally {
    $env:PYTHONPATH = $previousPythonPath
}
