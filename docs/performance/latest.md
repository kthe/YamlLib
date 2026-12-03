# YamlLib performance

**Six tasks. Three libraries. .NET 10 and 11.**

| Input | YAML size (UTF-8) | Equivalent JSON size | Mixed records |
| --- | ---: | ---: | ---: |
| Small | 768 B | 770 B | 2 |
| Medium | 4,096 B | 4,010 B | 16 |
| Large | 262,144 B | 255,674 B | 1,024 |

Each record contains whole numbers, a large integer, a decimal, a fraction, an on/off value, text and a nullable text value. Every size uses the same structure; extra text is spread across the records. **KB = 1,024 bytes; MB = 1,048,576 bytes.**

**Speed: higher is better.** YamlDotNet .NET 10 = **1** for each task. A value of **7.7** means 7.7 times its throughput.

![Read and write speed for small, medium and large mixed data](summary-speed.png)

**Allocated memory: lower is better.** Bars show a percentage of the same reference; actual allocated amounts are aligned on the right.

![Allocated memory for small, medium and large mixed data](summary-allocation.png)

**Quick comparison, not a precision ranking.** Five short measurements per task. Close or variable timings can change between runs; exact timings and uncertainty are kept in the evidence. Both runtimes use optimized JIT from startup (tiered compilation disabled).

Read = text to app data. Write = app data to text. File I/O is excluded. Both YAML readers receive identical text; JSON represents the same values. Allocation means managed bytes per operation, not peak RAM. CPU utilization was not measured.

Run `quick-20261203-204133-821` · [Exact measurements and provenance](quick-runs/quick-20261203-204133-821/REPORT.md) · [Earlier broad tests](details.md)

Run the complete quick comparison: `./tools/Run-QuickPerformance.ps1`. The runner enforces a 30-second budget, including build, both runtimes and report generation. Initial dependency installation may need a separate preparation build.

Previous quick run: `quick-20261203-203831-776`. Matching inputs and settings; YamlLib changes are in the evidence.
