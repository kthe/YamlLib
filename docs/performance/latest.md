# YamlLib: strengths and trade-offs

**For the YAML workloads we measured, YamlLib takes less time and allocates fewer bytes than YamlDotNet. It does not beat JSON on every task.**

| What you need | What these tests say |
| --- | --- |
| Read and write YAML efficiently | A strength across the measured settings, large documents and sample YAML files. |
| Fast reads of configuration with 9 or 195 values | JSON was faster on .NET 11. |
| Low allocation | YamlLib allocates less than JSON in 5 of 6 typed tasks; JSON allocates less when writing 195 values. |
| A guaranteed .NET 11 speed improvement | Not established for YamlLib by this short run. |

## One figure: reading and writing, speed and allocation

**The reference is fixed: YamlDotNet on .NET 10 = 100 for each scenario.** Both .NET versions use that same reference. Every bar names its library and runtime.

- **Speed index ↑:** 100 = the reference. 1600 = 16× the throughput. Higher is better.
- **Allocation index ↓:** 100 = the reference allocation. 50 = half as many allocated bytes. Lower is better.
- **~** marks a rough timing estimate. Large-file and sample-file results show .NET 10 only because .NET 11 was not measured.

For the 128.7 MiB read, the bars show approximately **100 · 2,935.59 ms** for YamlDotNet and **765 · 383.70 ms** for YamlLib. The index is about 7.7 times the reference; this read timing was particularly variable.

Every speed bar also shows the **actual time** in µs or ms. Every allocation bar also shows the **actual bytes or MiB**. Both .NET versions are on the same figure; a missing version means it was not measured.

[![Horizontal bar charts with explicit input descriptions, speed and allocation together, and each library and .NET version named on its bars](comparison.png)](comparison.svg)

[Open the full-size PNG](comparison.png) · [Open the scalable SVG](comparison.svg)

Read means converting text to app data. Write means producing text from app data. Disk reads and writes are excluded. The chart includes JSON for the three app-data scenarios; JSON uses different syntax and escaping.

## What was actually tested

| Chart scenario | Concrete input |
| --- | --- |
| Configuration: 9 values | Five numbers, two on/off values and two text values. Examples include a port number, a price, an active flag and a name. |
| Configuration: 195 values | The larger configuration model: 129 numbers, 33 on/off values and 33 text values. |
| Configuration + 3,120 text characters | The one-worker settings, with a 39-character sample repeated 80 times in its text field. Includes quotes, accents, Japanese text, tabs and line breaks. This is the message length before YAML/JSON escaping, not the whole file size. |
| 16.1 / 64.3 / 128.7 MiB YAML | Generated documents with 4,604 / 18,416 / 36,832 records, including dates, lists and nested values. MiB means 1,048,576 bytes. |
| Kubernetes samples | Four adapted ConfigMap, Deployment, scaled Deployment and Service files; each is 184–398 bytes. |
| Other file samples | Adapted Azure Pipelines and AppVeyor files, plus two explicitly synthetic stress files. Exact byte sizes are printed in the chart. |

## Limits that matter

- These are saved short-run measurements from one machine. Large-file read timings were particularly variable, so exact speed multipliers are rough estimates.
- The large-file and sample-file runs cover .NET 10 only. Their .NET 11 cells are blank because they were not measured.
- CPU utilization, CPU time and peak RAM were not measured. Fewer allocated bytes do not prove an equal reduction in total RAM.
- Speed does not establish feature coverage. This preview does not emit comments, tags or anchors and has a smaller customization surface than established YAML libraries. See [compatibility](../compatibility.md).

Run `2026-12-03-short` · [Exact values and uncertainty](details.md) · [All 306 exported measurements](runs/2026-12-03-short/measurements.md)

Regenerate this page and its cached chart without rerunning benchmarks: `./tools/Write-PerformanceReport.ps1`.
