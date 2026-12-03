[CmdletBinding()]
param(
    [string]$RunId = '2026-12-03-short',
    [string]$Compare,
    [string]$PythonExe = 'python'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$reportArgs = @((Join-Path $root 'benchmarks\BenchmarkCharts\write_markdown_report.py'), '--repo', $root, '--run-id', $RunId)
if ($Compare) { $reportArgs += @('--compare', (Resolve-Path -LiteralPath $Compare).Path) }
& $PythonExe @reportArgs
if ($LASTEXITCODE -ne 0) { throw 'Markdown report generation failed. No benchmarks were started.' }
