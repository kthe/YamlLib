# Visual benchmark results

Use the offline dashboard to inspect all completed `artifacts/current-*` reports. It includes workload, runtime and operation filters, time/allocation views, a readable values table, links to BenchmarkDotNet reports and shareable PNG charts. It embeds its data and loads without a server or external JavaScript dependencies.

From the repository root:

```powershell
./tools/Show-PerformanceResults.ps1 -Open
```

To regenerate after a complete benchmark run:

```powershell
./tools/Show-PerformanceResults.ps1 -Rebuild -Open
```

Regeneration requires Python with Matplotlib and NumPy. If those libraries are in a separate directory, pass `-PythonLibraryPath PATH`; on the current machine that directory is `C:\temp77\pydeps`. `-PythonExe` selects another interpreter. No packages are installed by the script.

The default output is `artifacts/performance-dashboard/index.html`. Build directly with `python benchmarks/BenchmarkCharts/build_dashboard.py`; `--repo` and `--output` select alternative locations. This builder reuses `plot_benchmarks.py` and the existing JSON chart templates. Large-input memory charts display MiB; other memory charts display bytes.

The current manifest expects 15 reports / 306 measurements from the public, typed, real-world, large-input and runtime suites. It rejects missing reports, missing/duplicate rows, unrecognized methods, and non-finite measurements. New benchmark parameters or suites require an explicit manifest update. Historical and rerun corpus measurements stay separate. Current reports are ignored by Git; copy the current-* result folders as well if regenerating on a different machine.

Open `index.html?suite=large&metric=allocated&runtime=.NET%2010` to jump to the large-input allocation view. Runtime selection does not invent .NET 11 results for families measured only on .NET 10.

The page includes three-iteration timing uncertainty, allocation units, source CSV hashes and report dates. Measurements are directional. Managed allocation per operation does not measure peak process memory. JSON is a cross-format reference. Historical method names containing YamlLib1 use the current project reference, not a second competition repository.

## Repeatable Markdown report (no benchmark execution)

```powershell
./tools/Write-PerformanceReport.ps1
```

This standard-library Python command reads the existing `artifacts/current-*` exports, validates them, and generates `docs/performance/latest.md`, a complete `measurements.md` appendix, and an immutable `results.json` snapshot with copied source CSV and BenchmarkDotNet Markdown reports. It does not import Matplotlib or run .NET. Current generation takes about 0.12 seconds, not the time required to repeat the benchmark matrix.

For a future complete measurement run, keep the same expected report layout and archive it under a new ID:

```powershell
./tools/Write-PerformanceReport.ps1 -RunId RUN_ID -Compare docs/performance/runs/2026-12-03-short/results.json
```

Different measurements cannot overwrite an existing run ID. Comparing the same saved data is explicitly labeled regeneration. Matching cases are compared by suite, runtime, operation, workload and implementation; added/removed cases are listed. Time changes use `(new / old - 1) * 100`; allocation changes use the same formula. Timing interval overlap is shown, so a change in means is not automatically called an improvement.

The report provides exact exported values, mean/error, allocation units, version comparisons, source hashes and archived environment headers. The current snapshot is retrospective: a before-run binary manifest was not captured. CPU utilization and peak memory were not measured and cannot be inferred from elapsed time or allocated bytes. The entire recorded matrix cannot be reliably remeasured in 30 seconds; reporting existing measurements does fit that budget.

The main Markdown report at `docs/performance/latest.md` now uses simple hardware-style scores and embeds `relative-speed.svg` and `relative-allocation.svg`. YamlDotNet is 1.00 per task in the library comparison: speed is reference time divided by measured time (higher is better), while memory is measured allocation divided by reference allocation (lower is better). Each SVG prints the actual reference time or bytes for its task. Runtime and package-version comparisons state their own reference explicitly. Full absolute values and uncertainty remain in `docs/performance/details.md` and the archived run reports.

The simple overview also links to large-files.md (16/64/128 MiB typed YAML) and yaml-samples.md (all ten real-world/synthetic files). Large-file and Kubernetes speed/allocation charts are generated as SVGs. These saved families were measured on .NET 10 only; no .NET 11 results are inferred. Timing ratios with wide error are marked with a dagger.
