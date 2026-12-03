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
