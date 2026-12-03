# Performance report

Open [the Markdown overview](../../docs/performance/latest.md). Its graph is embedded directly as a PNG, generated together with an SVG. It is one continuous horizontal bar chart: no title, no section headers, no separate panels. Scenario labels are left-aligned and the library/runtime legend is at the bottom.

## Read it

- Bar length is relative speed. For each task, YamlDotNet on .NET 10 is the fixed speed index 100 for both runtime versions.
- Bar labels show times faster/slower and allocated bytes as a percentage of that same reference. `16× faster · 2% allocated` means 16 times the reference throughput while allocating 2% as many bytes.
- `~` flags noisy or unresolved timings. A missing runtime is omitted, not estimated.
- Actual times and byte counts are in an expandable table immediately beneath the graph. CPU utilization and peak RAM were not measured.

Inputs are defined explicitly. The text test is a nine-value configuration containing one 3,120-character string; it is not a standalone-string benchmark. A single YAML scalar and OpenShift-specific Route/BuildConfig files were not measured. Kubernetes examples are labeled as Kubernetes, not OpenShift.

## Regenerate saved results

```powershell
./tools/Write-PerformanceReport.ps1
```

This never reruns benchmarks. It reads the saved results, validates them, and generates the Markdown, SVG, PNG and machine-readable chart values. Matplotlib renders a changed chart in about two seconds. An unchanged chart is cached, so regeneration takes about 0.05 seconds without loading Matplotlib.

Python with Matplotlib is required only when the chart changes. If those libraries are installed in a separate directory, use:

```powershell
./tools/Write-PerformanceReport.ps1 -PythonLibraryPath C:\temp77\pydeps
```

## Compare completed runs

After a new complete measurement run has populated the same `artifacts/current-*` paths:

```powershell
./tools/Write-PerformanceReport.ps1 -RunId RUN_ID -Compare docs/performance/runs/2026-12-03-short/results.json
```

An existing run ID cannot be overwritten with different inputs. Matching cases are compared in [the technical appendix](../../docs/performance/details.md). The same saved inputs are labeled regeneration, not fresh measurements. Immutable snapshots include all values, source exports and hashes.

The manifest in `benchmark_results.py` currently expects 15 exports / 306 measurements. The graph shows the 88 typed, large-input and real-world measurements; repeated corpus and prior-package checks remain in the appendix. Large-file and sample-file .NET 11 results were not measured.

`build_dashboard.py` / `Show-PerformanceResults.ps1` provide a separate interactive technical dashboard; the Markdown overview is the reader entry point.
