[CmdletBinding()]
param(
    [string]$RunId = '2026-12-03-short',
    [string]$Compare,
    [string]$PythonExe = 'python',
    [string]$PythonLibraryPath
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$reportArgs = @((Join-Path $root 'benchmarks\BenchmarkCharts\write_markdown_report.py'), '--repo', $root, '--run-id', $RunId)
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
