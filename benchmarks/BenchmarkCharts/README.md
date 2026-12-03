# Performance comparison

The default comparison has exactly three inputs and six tasks: read and write
small (768 bytes), medium (4,096 bytes) and large (262,144 bytes) mixed-type YAML.
Each input contains a list of records with integers, long integers, decimals,
doubles, booleans, strings and nullable strings. Text includes Unicode, escaping
and line breaks. Extra text is distributed across all records. The equivalent
JSON contains exactly the same values; its encoded size is recorded separately.

Both YAML readers receive the same UTF-8 YAML. Both writers' output is read by
both YAML libraries and compared with the complete original model before timing.
Correctness checks, input generation and disk I/O are excluded from timings.

## Run

Prerequisites: PowerShell 7, .NET 11 SDK, .NET 10 and 11 runtimes, Python with
Matplotlib. Prepare dependencies once if necessary:

```powershell
python -m pip install matplotlib
dotnet build benchmarks/YamlLib.SizeBenchmarks -c Release
```

Run from the repository root:

```powershell
./tools/Run-QuickPerformance.ps1
```

This builds incrementally, runs BenchmarkDotNet in two runtime processes, and
writes [the report](../../docs/performance/latest.md). It enforces a 30-second
wall-clock budget, including build, benchmarks and chart generation. If the
budget expires, it stops the process tree, retains logs and does not report a
completed new run. Initial restore, missing prerequisites or a busy machine can
prevent completion within that budget.

For Python libraries installed in another directory, pass `-PythonLibraryPath`
or set `YAMLLIB_PYTHON_LIBRARY_PATH`. On the current development machine:

```powershell
./tools/Run-QuickPerformance.ps1 -PythonLibraryPath C:\temp77\pydeps
```

The quick job uses the in-process toolchain, two warmup iterations and five
10 ms target iterations. BenchmarkDotNet adapts the number of operations to the
input size; large operations can exceed the target time. All measured samples
are retained. MemoryDiagnoser reports managed allocation per operation. Tiered
compilation is disabled equally for both runtime processes to avoid measuring
JIT transitions in a short screen. This is not a measurement of default-tiering
application startup, nor a precise ranking of small differences.

## Read

The overview contains two charts, each with the same six groups. Each group has
a heading above its bars and a library/runtime label beside every bar.

- Speed: YamlDotNet .NET 10 = **1** for each task. **7.7** means 7.7 times its
  throughput. Higher is better. Labels contain only ratios.
- Memory: bars show the percentage of that same reference's allocation. Actual
  allocated B/KB/MB are right-aligned in one column. Lower is better.
- Allocation is not peak RAM; CPU utilization is not measured. The report keeps
  uncertainty and absolute timings in the expandable tables below the charts.

## Regenerate and compare

```powershell
./tools/Write-PerformanceReport.ps1
```

This verifies the latest snapshot's payload and export hashes and regenerates
the two charts without running benchmarks. Use the same `-PythonLibraryPath`
option if needed.

Each completed quick run gets a unique directory under
`docs/performance/quick-runs/` containing all 36 measurements, exact fixtures,
BenchmarkDotNet exports, chart values, source/binary/input hashes, environment and
working-tree status. Run IDs cannot overwrite existing evidence. Regeneration
keeps the archived measurements unchanged.

The overview embeds PNGs using content-hashed filenames in `generated/` rather
than a stable image name that a preview can cache. SVG versions are also saved.
`report-manifest.json` binds those exact images, chart values, comparison data
and Markdown to the selected run and snapshot hash. Report generation verifies
that the two embedded paths match the manifest and that chart values agree with
the snapshot. Use the independent check without Matplotlib or new benchmarks:

```powershell
python benchmarks/BenchmarkCharts/report_assets.py
```

Below the charts, expand **Exact values and comparison with the previous run**.
The read and write tables contain all 36 measurements, using mean ns/op, 99.9%
interval half-width ns/op, and allocated B/op. The third table contains 12 YamlLib
comparisons with previous/current actual values, signed changes and interval
evidence. `run-comparison.json` retains unrounded before/after values for all
three libraries; `results.json` retains the source measurements and provenance.
For AI comparison, join operation + size + library + runtime. Identical binaries
mean run-to-run variation, not evidence of a code improvement.

Focused generator checks run without starting BenchmarkDotNet:

```powershell
python -m unittest discover -s benchmarks/BenchmarkCharts -p test_quick_report.py -v
```

A fresh run automatically compares with the previous quick run. An explicit
comparison can be selected:

```powershell
./tools/Run-QuickPerformance.ps1 -Compare docs/performance/quick-runs/RUN_ID/results.json
```

The evidence table shows YamlLib time and allocation changes. Changes are ranked
only when inputs, benchmark configuration, machine and runtime patches match;
overlapping intervals are identified. Source revisions can differ, which is the
purpose of comparing changes. The working tree and file hashes identify any
uncommitted source used in a measurement.

## Longer validation

For close timings, run the same three-size fixture using normal out-of-process
BenchmarkDotNet defaults (this intentionally exceeds 30 seconds):

```powershell
dotnet run --project benchmarks/YamlLib.SizeBenchmarks -c Release -f net11.0 -- --thorough --filter '*SizeBenchmarks*' --artifacts artifacts/size-thorough-net11
```

Repeat with `-f net10.0` for .NET 10. Normal runtime tiering applies to these
longer runs unless explicitly configured otherwise. They are separate evidence
and must not be mixed into quick-run ratios.

Earlier broad measurements remain in [the technical appendix](../../docs/performance/details.md).
To explicitly regenerate that historical matrix, use
`./tools/Write-PerformanceReport.ps1 -RunId 2026-12-03-short`. Once quick-run
results exist, historical generation updates only its appendix and leaves the
current quick-run overview, charts and manifest unchanged. No library correctness,
conformance, security, or packaging tests have been removed.
