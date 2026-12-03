# Performance reports

Start with [the reader overview](../../docs/performance/latest.md). It contains one combined horizontal-bar figure, embedded as PNG for reliable Markdown display, with a scalable SVG version.

## Read the graph

For each input, **YamlDotNet on .NET 10 is the fixed index 100** in both runtime comparisons.

- Speed: higher is better. Index 1600 means 16 times the reference throughput. Each label also shows the actual time.
- Allocation: lower is better. Index 50 means half the reference allocation. Each label also shows actual B or MiB.
- Both .NET versions are named on their bars. Large-file and sample-file .NET 11 results were not measured and are not invented.
- `~` flags noisy or unresolved timings. JSON is a cross-format reference; memory allocation is not peak RAM.

Inputs are described by their actual contents or size: configuration with 9 or 195 values, a 3,120-character text value, generated YAML documents of 16.1/64.3/128.7 MiB, and named Kubernetes/pipeline samples.

The full technical appendix is [details.md](../../docs/performance/details.md); immutable run snapshots include all 306 measurements, archived exports and source hashes.

## Regenerate saved results

From the repository root:

```powershell
./tools/Write-PerformanceReport.ps1
```

This never runs benchmarks. It generates Markdown, `comparison.svg`, a cached `comparison.png`, and machine-readable chart values. The first changed chart needs Chrome, Edge or Chromium in headless mode to render the PNG; an unchanged cached chart needs no browser. Report regeneration uses only Python's standard library. Typical time is under one second for a changed chart and about 0.05 seconds when cached.

The reader report uses one image; `large-files.md` and `yaml-samples.md` point to it rather than maintaining different graph sets.

## Compare completed runs

After another complete measurement run has populated the same `artifacts/current-*` paths:

```powershell
./tools/Write-PerformanceReport.ps1 -RunId RUN_ID -Compare docs/performance/runs/2026-12-03-short/results.json
```

An existing run ID cannot be overwritten with different measurement inputs. Identical inputs are labeled regeneration. Comparisons match suite/runtime/operation/input/library and preserve added/removed cases, timing uncertainty, environment and source information. The detailed delta table goes in the technical appendix.

The current matrix expects 15 exports / 306 measurements; new benchmark cases require a manifest update in `benchmark_results.py`. The figure shows the 88 measurements from typed, large-input and real-world comparisons; repeated corpus and prior-package checks remain in the appendix. No CPU utilization, CPU time or peak-process-memory measurements were recorded.

## Other tools

`build_dashboard.py` and `Show-PerformanceResults.ps1` provide an optional interactive technical dashboard. They require Matplotlib and NumPy to regenerate its older chart templates. They do not replace the main Markdown report.
