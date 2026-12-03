# YamlLib repository workflow

Work in the current Git checkout of `https://github.com/kthe/1003-yaml`.
`src/YamlLib` is the YAML library and `src/YamlLib.Configuration` is the additive
configuration provider. Use the actual branch/worktree shown by `git status`;
never assume an old local folder or another branch is current. Preserve unrelated
uncommitted work and avoid broad staging. Production code must not depend on an
existing YAML library. YamlDotNet is a benchmark/test reference.

## Default performance comparison

Use `benchmarks/YamlLib.SizeBenchmarks`, not the historical Lib1/Lib2 competition
scripts or `C:\temp77\perf\results\lib*_latest.csv`. Historical competition method
names do not establish that both original libraries were freshly benchmarked.

The default has exactly three mixed-type inputs:

| Input | YAML UTF-8 bytes | Mixed records |
| --- | ---: | ---: |
| Small | 768 (under 1,024) | 2 |
| Medium | 4,096 (4 KB) | 16 |
| Large | 262,144 (256 KB) | 1,024 |

Each record includes integers, a long integer, decimal, double, boolean, string
and nullable string. Text includes Unicode, escaping and line breaks. Extra text
is distributed across records. Both YAML readers receive identical text. JSON
represents the same values; record its actual encoded size separately. Preserve
full-model correctness checks for both readers and both YAML writers.

Measure read and write for each size using YamlLib, YamlDotNet and
System.Text.Json on .NET 10 and 11: **36 measurements**, six task groups. Setup,
fixture generation, validation and file I/O are excluded from operation timings.

## Commands

Prerequisites: PowerShell 7, .NET 11 SDK, both .NET 10/11 runtimes, Python with
Matplotlib. Install dependencies or perform the initial restore/build separately
if needed. From the repository root:

```powershell
# New measurements, both runtimes, charts and Markdown; 30-second total budget.
./tools/Run-QuickPerformance.ps1

# Regenerate the latest saved run only; do not rerun benchmarks.
./tools/Write-PerformanceReport.ps1

# Compare a fresh run against a particular recorded run.
./tools/Run-QuickPerformance.ps1 -Compare docs/performance/quick-runs/RUN_ID/results.json
```

Both scripts accept `-PythonLibraryPath` for dependencies installed separately.
They also honor `YAMLLIB_PYTHON_LIBRARY_PATH`. On the current development machine,
use `-PythonLibraryPath C:\temp77\pydeps`; do not bake that machine-specific path
into production code. See [the benchmark guide](../benchmarks/BenchmarkCharts/README.md).

The default quick runner enforces **30 seconds total**, including incremental
build, both runtime processes and report generation. Keep it bounded. If it
fails or times out, retain logs and report the failure; never present an older
run as a fresh completion. Do not silently drop cases or runtimes to fit the
budget. Report total elapsed time when running fresh benchmarks.

Quick settings: BenchmarkDotNet in-process, two warmup iterations, five measured
iterations targeting 10 ms each, adaptive invocation counts, batches of eight,
no outlier removal and MemoryDiagnoser. Both runtime processes disable tiered
compilation to avoid JIT transitions. This is a quick regression screen, not
normal-tiering application startup or a precision ranking of close results.

For a performance implementation change, capture a fresh baseline before editing
and a fresh candidate after editing with the same matrix. Keep both snapshots;
regenerating saved data is not evidence that a code change improved performance.
For report or instruction changes alone, use the saved results.

For close differences, explicitly run the same fixtures with `--thorough` using
the documented out-of-process BenchmarkDotNet workflow. It exceeds 30 seconds;
keep its evidence separate. Do not run the old full matrix for a report-only
request. Retain correctness, conformance, security and packaging tests.

## What to generate

The reader entry point is **`docs/performance/latest.md`**. Keep exactly two
embedded horizontal bar charts in one column, one speed chart and one allocation
chart. Both contain the same groups in this order: read small, read medium, read
large, write small, write medium, write large.

- Put a left-aligned task/size heading above each group.
- Label each bar with its library and runtime on the left. No separate legend.
- Speed: fixed YamlDotNet **.NET 10 = 1** for each task, shared by both runtimes.
  Compute `reference mean / measured mean`. Print only the number on each bar,
  e.g. `1` or `7.7`; no `~`, `x faster`, absolute timings or ms labels.
- Memory: bar length is `measured allocated / reference allocated * 100`.
  Align actual B/KB/MB amounts in one right-hand column. Lower is better.
- KB = 1,024 bytes; MB = 1,048,576 bytes. Allocation is per operation, not peak RAM.
- Do not add a title banner, additional panels, multiple chart columns or a
  combined speed/memory score. Do not invent missing measurements.
- Embed PNG images with Markdown image syntax, not plain links or outer link
  wrappers. Keep the SVG versions available. Use the generator's content-hashed
  image paths so previews cannot reuse a stale image under a stable filename.

Below the charts, keep an expandable section with three generated tables:
actual read values, actual write values, and YamlLib changes between runs.
Current-value tables must include all 36 measurements across the two runtimes,
using mean ns/op, 99.9% interval half-width ns/op, and allocated B/op. The change
table must include previous/current actual times and bytes, signed percentage
changes, run IDs and interval evidence. Keep unrounded machine-readable data.

## Evidence and comparisons

`docs/performance/quick-latest.json` selects the measured snapshot. Each fresh run
gets its own immutable `quick-runs/RUN_ID/` directory with exact fixtures, source
exports, measurements, source/binary/input hashes, environment and working-tree
status. Do not relabel an old measurement with the current commit. Regeneration
must not alter archived measurements or imply that new timings were collected.

Publish `run-comparison.json` for all libraries and `report-manifest.json` linking
the selected run, snapshot hash, chart-value hash and exact generated image paths
and hashes. Markdown embeds, the manifest and chart values must identify that
same run. Preserve archived source bytes and hashes across Git checkouts.

Join comparison rows by **operation + size + library + runtime**. Compare changes
only when payload hashes, benchmark settings, machine, OS and runtime patches
match. Source revisions may differ. Mark incompatible runs explicitly; do not
rank them. If measured binaries are identical, describe changes as run-to-run
variation rather than a code improvement. Overlapping timing intervals do not
establish an improvement. Check competitor/control variation before claiming a
small gain. Do not invent CPU utilization, peak RAM, YAML feature parity, or a
universal fastest-library claim from these tests.

## Verification before reporting completion

Regenerate from the selected snapshot, then verify every embedded image exists
and matches `report-manifest.json`; chart values, displayed tables and comparison
values must agree with the archived BenchmarkDotNet exports. Check there are two
images and six groups per chart, with all library/runtime labels. Regenerate
again and confirm stable outputs and unchanged archived evidence. For layout
changes, visually inspect both PNGs. For generator changes, test compatible,
incompatible and missing-previous-run comparisons and stale-image detection.
Only run fresh benchmarks when the task needs fresh measurements or the timed
runner itself changes. Stage only the intended changes.
