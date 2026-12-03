# YamlLib: strengths and trade-offs

**For the YAML workloads we measured, YamlLib takes less time and allocates fewer bytes than YamlDotNet. It does not beat JSON on every task.**

| What you need | What these tests say |
| --- | --- |
| Read and write YAML efficiently | A strength across the measured settings, large documents and sample YAML files. |
| Fast reads of configuration with 9 or 195 values | JSON was faster on .NET 11. |
| Low allocation | YamlLib allocates less than JSON in 5 of 6 typed tasks; JSON allocates less when writing 195 values. |
| A guaranteed .NET 11 speed improvement | Not established for YamlLib by this short run. |

## One column of grouped bars

**The reference is fixed: YamlDotNet on .NET 10 = 100 for each scenario.** Both .NET versions use that same reference. The legend names each library and runtime; bars follow that same order in every group.

- **Speed index ↑:** 100 = the reference. 1600 = 16× the throughput. Higher is better.
- **Allocation:** the bytes printed at the end of each bar; fewer bytes are better. This is not peak RAM.
- **~** marks a rough timing estimate. Large-file and sample-file results show .NET 10 only because .NET 11 was not measured.

For the 128.7 MiB read, the bars show approximately **100 · 2,935.59 ms** for YamlDotNet and **765 · 383.70 ms** for YamlLib. The index is about 7.7 times the reference; this read timing was particularly variable.

Each bar shows **times faster/slower · allocated memory relative to the reference**. For example, **16× faster · 2% allocated** means 16 times the reference throughput while allocating 2% as many bytes. These are point estimates; ~ flags noisy or unresolved timings. Absolute times and byte counts are in the expandable table below. Both .NET versions are on the same figure; a missing version means it was not measured.

![One continuous grouped bar chart with left-aligned scenario labels, times faster/slower and allocated-memory percentages on every bar, and a bottom library/runtime legend](comparison.png)

<details>
<summary>Show actual times, faster/slower comparisons and memory allocation</summary>

| Input / action | Library / runtime | Actual time | Relative to reference | Allocated bytes |
| --- | --- | --- | --- | --- |
| Configuration · 9 values / Read | YamlDotNet .NET 10 | 16.86 µs | Reference | 21,522 B |
| Configuration · 9 values / Read | YamlDotNet .NET 11 | 16.55 µs | ~1.02× faster | 21,242 B |
| Configuration · 9 values / Read | YamlLib .NET 10 | 1.02 µs | ~16.52× faster | 304 B |
| Configuration · 9 values / Read | YamlLib .NET 11 | 0.97 µs | ~17.38× faster | 304 B |
| Configuration · 9 values / Read | JSON .NET 10 | 0.70 µs | ~24.06× faster | 776 B |
| Configuration · 9 values / Read | JSON .NET 11 | 0.66 µs | ~25.40× faster | 776 B |
| Configuration · 9 values / Write | YamlDotNet .NET 10 | 16.25 µs | Reference | 21,155 B |
| Configuration · 9 values / Write | YamlDotNet .NET 11 | 16.76 µs | ~1.03× slower | 20,995 B |
| Configuration · 9 values / Write | YamlLib .NET 10 | 0.41 µs | ~39.46× faster | 336 B |
| Configuration · 9 values / Write | YamlLib .NET 11 | 0.39 µs | ~41.81× faster | 336 B |
| Configuration · 9 values / Write | JSON .NET 10 | 0.48 µs | ~33.59× faster | 608 B |
| Configuration · 9 values / Write | JSON .NET 11 | 0.48 µs | ~33.94× faster | 608 B |
| Configuration · 195 values / Read | YamlDotNet .NET 10 | 320.42 µs | Reference | 267,524 B |
| Configuration · 195 values / Read | YamlDotNet .NET 11 | 317.33 µs | ~1.01× faster | 262,284 B |
| Configuration · 195 values / Read | YamlLib .NET 10 | 21.29 µs | ~15.05× faster | 4,296 B |
| Configuration · 195 values / Read | YamlLib .NET 11 | 19.14 µs | 16.74× faster | 4,296 B |
| Configuration · 195 values / Read | JSON .NET 10 | 11.54 µs | ~27.76× faster | 4,768 B |
| Configuration · 195 values / Read | JSON .NET 11 | 10.86 µs | 29.50× faster | 4,768 B |
| Configuration · 195 values / Write | YamlDotNet .NET 10 | 253.73 µs | Reference | 156,104 B |
| Configuration · 195 values / Write | YamlDotNet .NET 11 | 259.06 µs | ~1.02× slower | 155,944 B |
| Configuration · 195 values / Write | YamlLib .NET 10 | 7.70 µs | ~32.95× faster | 6,264 B |
| Configuration · 195 values / Write | YamlLib .NET 11 | 8.22 µs | ~30.89× faster | 6,264 B |
| Configuration · 195 values / Write | JSON .NET 10 | 7.93 µs | ~32.00× faster | 5,664 B |
| Configuration · 195 values / Write | JSON .NET 11 | 7.34 µs | ~34.57× faster | 5,664 B |
| 9-value config + one 3,120-character string / Read | YamlDotNet .NET 10 | 45.34 µs | Reference | 36,108 B |
| 9-value config + one 3,120-character string / Read | YamlDotNet .NET 11 | 43.01 µs | ~1.05× faster | 36,308 B |
| 9-value config + one 3,120-character string / Read | YamlLib .NET 10 | 4.08 µs | 11.11× faster | 6,528 B |
| 9-value config + one 3,120-character string / Read | YamlLib .NET 11 | 4.00 µs | 11.35× faster | 6,528 B |
| 9-value config + one 3,120-character string / Read | JSON .NET 10 | 12.90 µs | 3.51× faster | 7,000 B |
| 9-value config + one 3,120-character string / Read | JSON .NET 11 | 12.68 µs | 3.57× faster | 7,000 B |
| 9-value config + one 3,120-character string / Write | YamlDotNet .NET 10 | 77.01 µs | Reference | 45,775 B |
| 9-value config + one 3,120-character string / Write | YamlDotNet .NET 11 | 73.88 µs | ~1.04× faster | 45,695 B |
| 9-value config + one 3,120-character string / Write | YamlLib .NET 10 | 5.11 µs | 15.08× faster | 8,480 B |
| 9-value config + one 3,120-character string / Write | YamlLib .NET 11 | 5.29 µs | ~14.55× faster | 8,480 B |
| 9-value config + one 3,120-character string / Write | JSON .NET 10 | 8.08 µs | 9.53× faster | 12,272 B |
| 9-value config + one 3,120-character string / Write | JSON .NET 11 | 5.45 µs | ~14.13× faster | 12,272 B |
| 16.1 MiB YAML / Read | YamlDotNet .NET 10 | 371.74 ms | Reference | 227.61 MiB |
| 16.1 MiB YAML / Read | YamlLib .NET 10 | 47.80 ms | ~7.78× faster | 36.77 MiB |
| 16.1 MiB YAML / Write | YamlDotNet .NET 10 | 409.33 ms | Reference | 141.33 MiB |
| 16.1 MiB YAML / Write | YamlLib .NET 10 | 12.46 ms | 32.85× faster | 36.73 MiB |
| 64.3 MiB YAML / Read | YamlDotNet .NET 10 | 1,495.27 ms | Reference | 884.72 MiB |
| 64.3 MiB YAML / Read | YamlLib .NET 10 | 187.72 ms | 7.97× faster | 147.07 MiB |
| 64.3 MiB YAML / Write | YamlDotNet .NET 10 | 1,758.68 ms | Reference | 566.44 MiB |
| 64.3 MiB YAML / Write | YamlLib .NET 10 | 56.98 ms | 30.86× faster | 147.11 MiB |
| 128.7 MiB YAML / Read | YamlDotNet .NET 10 | 2,935.59 ms | Reference | 1,769.53 MiB |
| 128.7 MiB YAML / Read | YamlLib .NET 10 | 383.70 ms | ~7.65× faster | 294.14 MiB |
| 128.7 MiB YAML / Write | YamlDotNet .NET 10 | 3,331.76 ms | Reference | 1,133.87 MiB |
| 128.7 MiB YAML / Write | YamlLib .NET 10 | 111.77 ms | 29.81× faster | 294.32 MiB |
| Kubernetes · ConfigMap / Read | YamlDotNet .NET 10 | 8.20 µs | Reference | 15,976 B |
| Kubernetes · ConfigMap / Read | YamlLib .NET 10 | 0.88 µs | 9.30× faster | 1,208 B |
| Kubernetes · ConfigMap / Write | YamlDotNet .NET 10 | 3.41 µs | Reference | 4,456 B |
| Kubernetes · ConfigMap / Write | YamlLib .NET 10 | 0.26 µs | 12.96× faster | 296 B |
| Kubernetes · Deployment / Read | YamlDotNet .NET 10 | 17.66 µs | Reference | 29,800 B |
| Kubernetes · Deployment / Read | YamlLib .NET 10 | 2.08 µs | 8.51× faster | 2,688 B |
| Kubernetes · Deployment / Write | YamlDotNet .NET 10 | 7.08 µs | Reference | 8,576 B |
| Kubernetes · Deployment / Write | YamlLib .NET 10 | 0.58 µs | ~12.28× faster | 680 B |
| Kubernetes · scaled Deployment / Read | YamlDotNet .NET 10 | 17.09 µs | Reference | 29,800 B |
| Kubernetes · scaled Deployment / Read | YamlLib .NET 10 | 2.08 µs | 8.24× faster | 2,688 B |
| Kubernetes · scaled Deployment / Write | YamlDotNet .NET 10 | 7.51 µs | Reference | 8,576 B |
| Kubernetes · scaled Deployment / Write | YamlLib .NET 10 | 0.58 µs | ~12.98× faster | 680 B |
| Kubernetes · Service / Read | YamlDotNet .NET 10 | 10.40 µs | Reference | 19,896 B |
| Kubernetes · Service / Read | YamlLib .NET 10 | 1.23 µs | ~8.47× faster | 1,696 B |
| Kubernetes · Service / Write | YamlDotNet .NET 10 | 4.42 µs | Reference | 5,488 B |
| Kubernetes · Service / Write | YamlLib .NET 10 | 0.32 µs | 13.65× faster | 376 B |
| AppVeyor configuration / Read | YamlDotNet .NET 10 | 39.26 µs | Reference | 45,168 B |
| AppVeyor configuration / Read | YamlLib .NET 10 | 4.18 µs | 9.40× faster | 5,152 B |
| AppVeyor configuration / Write | YamlDotNet .NET 10 | 19.91 µs | Reference | 16,616 B |
| AppVeyor configuration / Write | YamlLib .NET 10 | 1.09 µs | 18.21× faster | 2,256 B |
| Azure Pipelines · .NET build / Read | YamlDotNet .NET 10 | 21.44 µs | Reference | 32,064 B |
| Azure Pipelines · .NET build / Read | YamlLib .NET 10 | 2.62 µs | ~8.18× faster | 3,504 B |
| Azure Pipelines · .NET build / Write | YamlDotNet .NET 10 | 12.09 µs | Reference | 10,464 B |
| Azure Pipelines · .NET build / Write | YamlLib .NET 10 | 0.90 µs | ~13.36× faster | 1,152 B |
| Azure Pipelines · minimal / Read | YamlDotNet .NET 10 | 7.66 µs | Reference | 15,280 B |
| Azure Pipelines · minimal / Read | YamlLib .NET 10 | 0.83 µs | 9.27× faster | 1,136 B |
| Azure Pipelines · minimal / Write | YamlDotNet .NET 10 | 3.50 µs | Reference | 4,368 B |
| Azure Pipelines · minimal / Write | YamlLib .NET 10 | 0.20 µs | 17.55× faster | 296 B |
| Azure Pipelines · multiple stages / Read | YamlDotNet .NET 10 | 33.82 µs | Reference | 48,176 B |
| Azure Pipelines · multiple stages / Read | YamlLib .NET 10 | 4.03 µs | 8.40× faster | 5,464 B |
| Azure Pipelines · multiple stages / Write | YamlDotNet .NET 10 | 15.44 µs | Reference | 14,712 B |
| Azure Pipelines · multiple stages / Write | YamlLib .NET 10 | 1.08 µs | 14.24× faster | 1,872 B |
| Synthetic · nested lists / Read | YamlDotNet .NET 10 | 32.35 µs | Reference | 49,784 B |
| Synthetic · nested lists / Read | YamlLib .NET 10 | 4.47 µs | 7.24× faster | 4,752 B |
| Synthetic · nested lists / Write | YamlDotNet .NET 10 | 12.63 µs | Reference | 15,008 B |
| Synthetic · nested lists / Write | YamlLib .NET 10 | 1.09 µs | 11.54× faster | 1,664 B |
| Synthetic · wide settings map / Read | YamlDotNet .NET 10 | 33.03 µs | Reference | 41,616 B |
| Synthetic · wide settings map / Read | YamlLib .NET 10 | 4.20 µs | ~7.87× faster | 5,224 B |
| Synthetic · wide settings map / Write | YamlDotNet .NET 10 | 15.26 µs | Reference | 12,872 B |
| Synthetic · wide settings map / Write | YamlLib .NET 10 | 0.82 µs | ~18.72× faster | 1,600 B |

</details>

Read means converting text to app data. Write means producing text from app data. Disk reads and writes are excluded. The chart includes JSON for the three app-data scenarios; JSON uses different syntax and escaping.

## What was actually tested

| Chart scenario | Concrete input |
| --- | --- |
| Configuration: 9 values | Five numbers, two on/off values and two text values. Examples include a port number, a price, an active flag and a name. |
| Configuration: 195 values | The larger configuration model: 129 numbers, 33 on/off values and 33 text values. |
| 9-value config + one 3,120-character string | The one-worker settings, with a 39-character sample repeated 80 times in its text field. Includes quotes, accents, Japanese text, tabs and line breaks. This is the message length before YAML/JSON escaping, not the whole file size. |
| 16.1 / 64.3 / 128.7 MiB YAML | Generated documents with 4,604 / 18,416 / 36,832 records, including dates, lists and nested values. MiB means 1,048,576 bytes. |
| Kubernetes samples | Four adapted ConfigMap, Deployment, scaled Deployment and Service files; each is 184–398 bytes. |
| Other file samples | Adapted Azure Pipelines and AppVeyor files, plus two explicitly synthetic stress files. Exact byte sizes are printed in the chart. |

## Limits that matter

- These are saved short-run measurements from one machine. Large-file read timings were particularly variable, so exact speed multipliers are rough estimates.
- The large-file and sample-file runs cover .NET 10 only. Their .NET 11 cells are blank because they were not measured.
- CPU utilization, CPU time and peak RAM were not measured. The memory percentages describe allocated bytes per operation, not total RAM.
- A single standalone YAML value and OpenShift-specific Route/BuildConfig files were not measured in these saved results. The chart includes Kubernetes examples; these must not be presented as OpenShift-specific measurements.
- Speed does not establish feature coverage. This preview does not emit comments, tags or anchors and has a smaller customization surface than established YAML libraries. See [compatibility](../compatibility.md).

Run `2026-12-03-short` · [Exact values and uncertainty](details.md) · [All 306 exported measurements](runs/2026-12-03-short/measurements.md)

Regenerate this page and its cached chart without rerunning benchmarks: `./tools/Write-PerformanceReport.ps1`.
