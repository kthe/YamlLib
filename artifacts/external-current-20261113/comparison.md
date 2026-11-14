# Current typed-library comparison — 13 November 2026

![Exact per-operation serialization and deserialization times](typed-comparison-time.png)

![Managed allocation per serialization and deserialization operation](typed-comparison-allocation.png)

[Raw CSV](results/TypedThroughputBenchmarks-report.csv) contains all 36 cases. [Generated report](results/TypedThroughputBenchmarks-report-github.md) includes means, errors, and the machine environment. Measurements use BenchmarkDotNet 0.16.0-preview.2, three warmups and eight measured iterations of 250 ms, sequentially under the shared benchmark lock. This is one Windows/Ryzen 5 5600X machine, not a cross-platform performance guarantee.

The candidate is current uncommitted YamlLib source on perf/typed-yaml-throughput. YamlDotNet is 18.1.0. The run log confirms System.Text.Json 10.0.15 on .NET 10 and 11.0.0 on .NET 11. Serializers/options are reused; setup and first-use compilation are outside these steady-state measurements. See ../matched-lazy-setters-metadata-20261113 for first-use evidence.

## Workloads and fairness

Small contains one record in an envelope; Records contains 32 records; Text contains one record whose text field repeats an escaped Unicode payload 80 times. Each record includes strings, signed integers, decimal, double and Boolean members. Each plotted value is the mean time or allocated bytes for one operation. Every case ran 3 warmup iterations and 8 measured iterations of 250 ms each; setup and serializer first-use are excluded. Serializers/options are reused. Both YAML readers receive identical YAML. All serializers receive equivalent CLR values. Setup compares the full model and independently reads generated YAML with YamlDotNet. JSON uses the framework's default escaping policy and camelCase naming, with no source generation. YAML and JSON output lengths and escaping rules differ; Text results especially reflect this difference. JSON is a cross-format reference, not a YAML implementation.

## .NET 11 results

Times below are microseconds per operation; allocation is managed bytes per operation.

| Operation | YamlLib time / bytes | YamlDotNet time / bytes | JSON time / bytes |
| --- | ---: | ---: | ---: |
| Read small | 0.931 / 304 | 16.800 / 21242 | 0.655 / 776 |
| Read records | 19.348 / 4296 | 284.645 / 253125 | 10.450 / 4768 |
| Read text | 3.818 / 6528 | 48.049 / 36308 | 12.355 / 7000 |
| Write small | 0.399 / 336 | 16.249 / 20995 | 0.453 / 608 |
| Write records | 8.280 / 6264 | 241.039 / 153304 | 7.017 / 5664 |
| Write text | 5.266 / 8480 | 74.201 / 45695 | 5.212 / 12272 |

YamlLib is faster and allocates less than this YamlDotNet setup on all six measured .NET 11 operations. JSON reads small and record payloads faster. YamlLib uses less allocation on five of six operations versus JSON; record serialization allocates more. Text write times against JSON overlap within reported error and should not be ranked. See the raw report for .NET 10 results and uncertainty; the chart uses logarithmic axes.

This does not establish general feature equivalence or a fastest-library claim. No Lib1 comparison was run here. Arbitrary YAML conformance, streaming, anchors/tags emission, NativeAOT/trimming, and secure total-resource budgets remain separate work. Configuration-provider performance is not measured by these typed workloads.

## Reproduction

Run `benchmarks/YamlLib.TypedBenchmarks/Run-Benchmarks.ps1` with
`-Filter '*TypedThroughputBenchmarks*'` and the desired `-DotnetExe` and
`-OutputDirectory`. Render with `benchmarks/BenchmarkCharts/plot_benchmarks.py`,
using the reusable `typed-serialization.json` config. The generated time image shows
per-operation means with BenchmarkDotNet error bars and exact labels; the allocation
image shows managed bytes per operation. The generic renderer rejects missing,
duplicate, or unexpected cases rather than silently charting partial data.
