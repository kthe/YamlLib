# YamlLib performance

**Six tasks. Three libraries. .NET 10 and 11.**

| Input | YAML size (UTF-8) | Equivalent JSON size | Mixed records |
| --- | ---: | ---: | ---: |
| Small | 768 B | 770 B | 2 |
| Medium | 4,096 B | 4,010 B | 16 |
| Large | 262,144 B | 255,674 B | 1,024 |

Each record contains whole numbers, a large integer, a decimal, a fraction, an on/off value, text and a nullable text value. Every size uses the same structure; extra text is spread across the records. **KB = 1,024 bytes; MB = 1,048,576 bytes.**

**Speed: higher is better.** YamlDotNet .NET 10 = **1** for each task. A value of **7.7** means 7.7 times its throughput.

![Read and write speed for small, medium and large mixed data](generated/summary-speed-79d79a3c327127ec.png)

**Allocated memory: lower is better.** Bars show a percentage of the same reference; actual allocated amounts are aligned on the right.

![Allocated memory for small, medium and large mixed data](generated/summary-allocation-423873868939731b.png)

**Quick comparison, not a precision ranking.** Five short measurements per task. Close or variable timings can change between runs; exact timings and uncertainty are kept in the evidence. Both runtimes use optimized JIT from startup (tiered compilation disabled).

Read = text to app data. Write = app data to text. File I/O is excluded. Both YAML readers receive identical text; JSON represents the same values. Allocation means managed bytes per operation, not peak RAM. CPU utilization was not measured.

Run `quick-20261203-204133-821` · [Exact measurements and provenance](quick-runs/quick-20261203-204133-821/REPORT.md) · [Earlier broad tests](details.md)

Run the complete quick comparison: `./tools/Run-QuickPerformance.ps1`. The runner enforces a 30-second budget, including build, both runtimes and report generation. Initial dependency installation may need a separate preparation build.

Previous quick run: `quick-20261203-203831-776`. Matching inputs and settings; YamlLib changes are in the evidence.

<details>
<summary>Exact values and comparison with the previous run</summary>

Current measured run: `quick-20261203-204133-821`. Measured source: `ac76c4e8bbc73c2995dd404887cf0ba9a38c64b7`. These are saved measurements; regenerating this page does not measure new performance.

**Units:** time is **ns/op** (1,000 ns = 1 µs); allocation is **B/op**. Error is the 99.9% interval half-width. Values have three decimal places; unrounded numbers are in the snapshot. Each row represents one read or write, not a whole batch.

The measured working tree contained uncommitted changes. Source and binary hashes in the snapshot identify the measured inputs; the commit alone is insufficient.

### Actual read values

| Size | Runtime | Library | Mean (ns/op) | Error ± (ns/op) | Allocated (B/op) |
| --- | --- | --- | --- | --- | --- |
| Small | .NET 10 | YamlDotNet | 61261.667 | 15050.526 | 36232 |
| Small | .NET 11 | YamlDotNet | 60482.381 | 9450.062 | 35496 |
| Small | .NET 10 | YamlLib | 3679.539 | 1439.704 | 1440 |
| Small | .NET 11 | YamlLib | 3300.257 | 590.368 | 1440 |
| Small | .NET 10 | System.Text.Json | 3435.013 | 534.631 | 1912 |
| Small | .NET 11 | System.Text.Json | 4055.107 | 1634.288 | 1912 |
| Medium | .NET 10 | YamlDotNet | 339295.000 | 30962.903 | 179760 |
| Medium | .NET 11 | YamlDotNet | 338459.375 | 30414.680 | 175382 |
| Medium | .NET 10 | YamlLib | 19048.154 | 1476.606 | 7128 |
| Medium | .NET 11 | YamlLib | 19236.213 | 3502.909 | 7128 |
| Medium | .NET 10 | System.Text.Json | 19591.706 | 1573.328 | 7600 |
| Medium | .NET 11 | System.Text.Json | 26575.197 | 26461.655 | 7600 |
| Large | .NET 10 | YamlDotNet | 21817472.500 | 2187779.289 | 10565902 |
| Large | .NET 11 | YamlDotNet | 21844812.500 | 2794324.379 | 10295358 |
| Large | .NET 10 | YamlLib | 1341922.500 | 592246.194 | 440456 |
| Large | .NET 11 | YamlLib | 1227212.500 | 304774.149 | 440456 |
| Large | .NET 10 | System.Text.Json | 1289170.000 | 327925.614 | 440928 |
| Large | .NET 11 | System.Text.Json | 1214087.500 | 95850.523 | 440928 |


### Actual write values

| Size | Runtime | Library | Mean (ns/op) | Error ± (ns/op) | Allocated (B/op) |
| --- | --- | --- | --- | --- | --- |
| Small | .NET 10 | YamlDotNet | 53831.848 | 8181.071 | 24613 |
| Small | .NET 11 | YamlDotNet | 53855.217 | 5183.772 | 24464 |
| Small | .NET 10 | YamlLib | 2504.049 | 245.592 | 1672 |
| Small | .NET 11 | YamlLib | 2461.958 | 303.976 | 1672 |
| Small | .NET 10 | System.Text.Json | 2529.044 | 220.239 | 1880 |
| Small | .NET 11 | System.Text.Json | 3438.787 | 594.710 | 1880 |
| Medium | .NET 10 | YamlDotNet | 286258.125 | 49868.964 | 98408 |
| Medium | .NET 11 | YamlDotNet | 297253.125 | 59033.125 | 98048 |
| Medium | .NET 10 | YamlLib | 13487.952 | 1318.143 | 8816 |
| Medium | .NET 11 | YamlLib | 13409.474 | 1662.523 | 8816 |
| Medium | .NET 10 | System.Text.Json | 16965.718 | 20963.459 | 8360 |
| Medium | .NET 11 | System.Text.Json | 19438.857 | 1457.081 | 8360 |
| Large | .NET 10 | YamlDotNet | 17183592.500 | 361015.414 | 4970205 |
| Large | .NET 11 | YamlDotNet | 18156792.500 | 1289199.583 | 4954176 |
| Large | .NET 10 | YamlLib | 873987.500 | 78519.093 | 561498 |
| Large | .NET 11 | YamlLib | 896045.000 | 82127.399 | 561540 |
| Large | .NET 10 | System.Text.Json | 988180.000 | 279934.002 | 512326 |
| Large | .NET 11 | System.Text.Json | 1178960.000 | 140241.379 | 512368 |


### YamlLib changes between runs

Previous run: `quick-20261203-203831-776`. Current run: `quick-20261203-204133-821`.

**The measured library and benchmark binaries are identical. These differences describe run-to-run variation, not a code improvement.**

Matching payload hashes, benchmark settings, machine, OS and runtime versions. Negative changes mean less time or allocation. Overlapping intervals do not establish an improvement.

| Task | Runtime | Previous ns/op | Current ns/op | Time change | Previous B/op | Current B/op | Allocation change | Timing evidence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Read small | .NET 10 | 3339.115 | 3679.539 | +10.2% | 1440 | 1440 | +0.0% | Intervals overlap |
| Read small | .NET 11 | 3263.284 | 3300.257 | +1.1% | 1440 | 1440 | +0.0% | Intervals overlap |
| Read medium | .NET 10 | 19097.096 | 19048.154 | -0.3% | 7128 | 7128 | +0.0% | Intervals overlap |
| Read medium | .NET 11 | 19185.323 | 19236.213 | +0.3% | 7128 | 7128 | +0.0% | Intervals overlap |
| Read large | .NET 10 | 1338670.000 | 1341922.500 | +0.2% | 440456 | 440456 | +0.0% | Intervals overlap |
| Read large | .NET 11 | 1205812.500 | 1227212.500 | +1.8% | 440456 | 440456 | +0.0% | Intervals overlap |
| Write small | .NET 10 | 2499.951 | 2504.049 | +0.2% | 1672 | 1672 | +0.0% | Intervals overlap |
| Write small | .NET 11 | 2428.823 | 2461.958 | +1.4% | 1672 | 1672 | +0.0% | Intervals overlap |
| Write medium | .NET 10 | 13608.457 | 13487.952 | -0.9% | 8816 | 8816 | +0.0% | Intervals overlap |
| Write medium | .NET 11 | 13503.298 | 13409.474 | -0.7% | 8816 | 8816 | +0.0% | Intervals overlap |
| Write large | .NET 10 | 888837.500 | 873987.500 | -1.7% | 561498 | 561498 | +0.0% | Intervals overlap |
| Write large | .NET 11 | 901195.000 | 896045.000 | -0.6% | 561540 | 561540 | +0.0% | Intervals overlap |


For AI analysis: [unrounded measurements and provenance](quick-runs/quick-20261203-204133-821/results.json), [all-library run comparison](run-comparison.json), and [report/image hashes](report-manifest.json). Join rows by operation + size + library + runtime; keep the two runtimes separate.

These quick measurements do not measure CPU utilization or peak RAM, and do not establish feature coverage.

</details>
