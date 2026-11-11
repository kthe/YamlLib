# Benchmark comparison

When discussing or comparing YAML benchmark performance, use the latest independent BenchmarkDotNet reports from both projects:

- `C:\temp77\perf\results\lib1_latest.csv`
- `C:\temp77\perf\results\lib2_latest.csv`

Before and after a performance change, run `C:\Code\yaml_lib\tools\Run-Library-YamlPerfCheck.ps1 -Library Lib1` and read `C:\temp77\perf\results\latest-assessment.md`. This runs only Lib1, captures verbose benchmark output, and compares Lib1 with Lib2's latest compatible report plus Lib1's previous comparable run. The same script auto-detects the project when run from either repository directory. Use `-ShortRun` when timing evidence is needed. Both latest reports must use the same job, toolchain, and exact case set; ask the other team to refresh its report if needed. Never treat Dry results as evidence of a time or allocation improvement/regression. Read the separate timing and allocation tables; do not invent a weighted overall score. The raw paired CSV and run history are in the paths linked from the assessment.

Each project updates only its own latest report when a benchmark run completes. If either report is missing or stale, run that project with the same filter and job before comparing. See the [README](../README.md) for commands and details.
