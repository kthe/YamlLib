# YamlLib performance and allocation report

**Recorded run: `2026-12-03-short`. This report uses saved measurements; generating it does not rerun benchmarks.**

## What the evidence shows

- YamlLib has lower mean elapsed time and lower managed allocation than YamlDotNet on all 12 typed workload/runtime pairs measured here. Their reported timing intervals are separate in these typed comparisons.
- Against System.Text.Json on .NET 11, JSON reads the small and 32-record payloads faster; YamlLib reads the text payload faster. All three serialization timing comparisons have overlapping intervals, so this run does not resolve their ranking.
- YamlLib allocates less than JSON on five of six typed operations on each runtime. Record serialization allocates 6,264 B versus JSON's 5,664 B, about 10.6% more.
- These results describe the tested models and options on one machine. They do not prove universal YAML superiority, full feature equivalence, or a fresh comparison of the original Lib1 and Lib2 repositories.

The overview chart uses a fixed YamlDotNet-on-.NET-10 reference of 100 for both runtimes. Its indices are ratios multiplied by 100; detailed speed ratios below retain the × notation. The tables here compare within each runtime, so their ratios can differ from the chart while using the same absolute measurements.

## What was measured

Three warmups and three measured iterations per case (one launch). Times are elapsed wall time per operation, including GC effects. `± Error` is BenchmarkDotNet's reported half-width of its 99.9% confidence interval. Large Error values are shown rather than hidden.

The interval check below is a conservative descriptive screen: separate intervals support a direction in this run; overlap is marked unresolved. It is not a formal paired significance test. Ratios and percentage changes are calculated from means and have no separately estimated confidence interval.

| Metric | Available evidence | Interpretation |
| --- | --- | --- |
| Elapsed time | Mean, Error, StdDev in reports | Measured per operation; lower is better. |
| Managed allocation | BenchmarkDotNet MemoryDiagnoser | Bytes allocated per operation, including returned results. Not retained heap or peak memory. |
| CPU model | AMD Ryzen 5 5600X 3.70GHz, 1 CPU, 12 logical and 6 physical cores | Environment identification, not CPU utilization. |
| CPU utilization / CPU time | Not recorded | No claim about CPU load, CPU-seconds, idle time, energy use or core saturation can be made. |
| Peak process memory / working set | Not recorded | Allocation reductions cannot be interpreted as the same reduction in peak RAM. |
| GC counts | Gen0/Gen1/Gen2 columns where emitted | Available in archived source CSVs; not a measurement of pause time. |

## Run identity and environment


| Item | Recorded value |
| --- | --- |
| Repository / branch | `C:\Code\1003-yaml-publish` / `perf/typed-yaml-throughput` |
| Source snapshot associated with the measurements | `44726dbe6e8efa9a1c5db381513a59ace81ae709` |
| Provenance limit | The earlier dashboard recorded this commit after measurement. No before-run binary manifest was captured; exact binary-to-commit identity is not proven. |
| Configured package version | 0.1.0-preview.5 (source project reference, not a downloaded published package) |
| Baseline package | 0.1.0-preview.4; local package, loaded in an isolated assembly context |
| OS / SDK | Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2) / SDK 11.0.100 |
| Measured runtimes | .NET 10.0.15, .NET 11.0.0 |
| System.Text.Json | Framework assemblies; exact version not captured in this snapshot |
| YamlDotNet | 18.1.0 |
| BenchmarkDotNet | 0.15.8, 0.16.0-preview.2 |
| Report timestamp range | 2026-12-03T17:41:12.781968+01:00 through 2026-12-03T18:36:45.053268+01:00 |
| Measurements | 306 rows from 15 complete exports; no missing Mean/Error/allocation values. Includes repeated corpus runs, not 306 unique workloads. |
| Run data SHA-256 | `3069c057f3418359a89bcaebcaba50b3f6d8b0ddce9139da7219f1637e217b90` |

The generated source reports include GC mode. CPU frequency, temperature and background-system load were not continuously recorded. Modern runtime results do not measure the .NET Standard or .NET Framework package assets.

## Typed object comparison

Small contains one record in an envelope; Records contains 32; Text contains one record with repeated escaped Unicode text. YAML readers receive the same YAML; JSON receives JSON for equivalent CLR values. Serializers/options are reused and setup is excluded. JSON default escaping and output sizes differ, particularly for Unicode text. Setup checks the full returned model and verifies YAML output with YamlDotNet.

**All times in the following tables are µs per operation, shown as mean ± reported Error.**

### .NET 10: elapsed time


| Operation / shape | YamlLib µs | YamlDotNet µs | JSON µs | YDN / YamlLib mean time | Timing vs JSON |
| --- | --- | --- | --- | --- | --- |
| Deserialize / Small | 1.0203 ± 1.04573 | 16.8572 ± 9.52517 | 0.7006 ± 0.26565 | 16.52× | Intervals overlap; ranking unresolved |
| Deserialize / Records | 21.2941 ± 6.99283 | 320.4218 ± 55.00369 | 11.5426 ± 8.08155 | 15.05× | Intervals overlap; ranking unresolved |
| Deserialize / Text | 4.0796 ± 1.15072 | 45.3411 ± 5.78854 | 12.9034 ± 0.97089 | 11.11× | YamlLib lower; intervals separate |
| Serialize / Small | 0.4119 ± 0.04636 | 16.252 ± 0.75128 | 0.4839 ± 0.2406 | 39.46× | Intervals overlap; ranking unresolved |
| Serialize / Records | 7.7013 ± 1.99376 | 253.7329 ± 49.89514 | 7.9293 ± 0.53773 | 32.95× | Intervals overlap; ranking unresolved |
| Serialize / Text | 5.108 ± 1.1214 | 77.0093 ± 9.73266 | 8.0784 ± 0.35787 | 15.08× | YamlLib lower; intervals separate |

### .NET 10: managed allocation

All values are bytes per operation. Percentage changes are YamlLib relative to the named comparator; negative means lower allocation.

| Operation / shape | YamlLib | YamlDotNet | JSON | vs YamlDotNet | vs JSON |
| --- | --- | --- | --- | --- | --- |
| Deserialize / Small | 304 B | 21,522 B | 776 B | -98.6% | -60.8% |
| Deserialize / Records | 4,296 B | 267,524 B | 4,768 B | -98.4% | -9.9% |
| Deserialize / Text | 6,528 B | 36,108 B | 7,000 B | -81.9% | -6.7% |
| Serialize / Small | 336 B | 21,155 B | 608 B | -98.4% | -44.7% |
| Serialize / Records | 6,264 B | 156,104 B | 5,664 B | -96.0% | +10.6% |
| Serialize / Text | 8,480 B | 45,775 B | 12,272 B | -81.5% | -30.9% |


### .NET 11: elapsed time


| Operation / shape | YamlLib µs | YamlDotNet µs | JSON µs | YDN / YamlLib mean time | Timing vs JSON |
| --- | --- | --- | --- | --- | --- |
| Deserialize / Small | 0.9699 ± 0.11624 | 16.5472 ± 1.28367 | 0.6636 ± 0.14145 | 17.06× | JSON lower; intervals separate |
| Deserialize / Records | 19.1366 ± 3.39284 | 317.3335 ± 44.96238 | 10.8619 ± 0.81391 | 16.58× | JSON lower; intervals separate |
| Deserialize / Text | 3.9964 ± 1.51411 | 43.0147 ± 12.3409 | 12.6845 ± 4.18004 | 10.76× | YamlLib lower; intervals separate |
| Serialize / Small | 0.3887 ± 0.03109 | 16.757 ± 8.63808 | 0.4789 ± 0.11457 | 43.11× | Intervals overlap; ranking unresolved |
| Serialize / Records | 8.2154 ± 1.78351 | 259.0582 ± 42.89384 | 7.3398 ± 0.28493 | 31.53× | Intervals overlap; ranking unresolved |
| Serialize / Text | 5.293 ± 2.08842 | 73.8836 ± 29.36535 | 5.4483 ± 0.97577 | 13.96× | Intervals overlap; ranking unresolved |

### .NET 11: managed allocation

All values are bytes per operation. Percentage changes are YamlLib relative to the named comparator; negative means lower allocation.

| Operation / shape | YamlLib | YamlDotNet | JSON | vs YamlDotNet | vs JSON |
| --- | --- | --- | --- | --- | --- |
| Deserialize / Small | 304 B | 21,242 B | 776 B | -98.6% | -60.8% |
| Deserialize / Records | 4,296 B | 262,284 B | 4,768 B | -98.4% | -9.9% |
| Deserialize / Text | 6,528 B | 36,308 B | 7,000 B | -82.0% | -6.7% |
| Serialize / Small | 336 B | 20,995 B | 608 B | -98.4% | -44.7% |
| Serialize / Records | 6,264 B | 155,944 B | 5,664 B | -96.0% | +10.6% |
| Serialize / Text | 8,480 B | 45,695 B | 12,272 B | -81.4% | -30.9% |

## .NET 10 to .NET 11

This compares separate jobs on the same machine, not a controlled attribution of a JIT/runtime change. Allocation is unchanged for YamlLib and JSON on these typed cases. Percentages describe the measured means; the interval column limits the timing conclusion.
### YamlLib


| Operation / shape | .NET 10 µs | .NET 11 µs | Time change | Interval check |
| --- | --- | --- | --- | --- |
| Deserialize / Small | 1.0203 ± 1.04573 | 0.9699 ± 0.11624 | -4.9% | Intervals overlap; ranking unresolved |
| Deserialize / Records | 21.2941 ± 6.99283 | 19.1366 ± 3.39284 | -10.1% | Intervals overlap; ranking unresolved |
| Deserialize / Text | 4.0796 ± 1.15072 | 3.9964 ± 1.51411 | -2.0% | Intervals overlap; ranking unresolved |
| Serialize / Small | 0.4119 ± 0.04636 | 0.3887 ± 0.03109 | -5.6% | Intervals overlap; ranking unresolved |
| Serialize / Records | 7.7013 ± 1.99376 | 8.2154 ± 1.78351 | +6.7% | Intervals overlap; ranking unresolved |
| Serialize / Text | 5.108 ± 1.1214 | 5.293 ± 2.08842 | +3.6% | Intervals overlap; ranking unresolved |

### System.Text.Json


| Operation / shape | .NET 10 µs | .NET 11 µs | Time change | Interval check |
| --- | --- | --- | --- | --- |
| Deserialize / Small | 0.7006 ± 0.26565 | 0.6636 ± 0.14145 | -5.3% | Intervals overlap; ranking unresolved |
| Deserialize / Records | 11.5426 ± 8.08155 | 10.8619 ± 0.81391 | -5.9% | Intervals overlap; ranking unresolved |
| Deserialize / Text | 12.9034 ± 0.97089 | 12.6845 ± 4.18004 | -1.7% | Intervals overlap; ranking unresolved |
| Serialize / Small | 0.4839 ± 0.2406 | 0.4789 ± 0.11457 | -1.0% | Intervals overlap; ranking unresolved |
| Serialize / Records | 7.9293 ± 0.53773 | 7.3398 ± 0.28493 | -7.4% | Intervals overlap; ranking unresolved |
| Serialize / Text | 8.0784 ± 0.35787 | 5.4483 ± 0.97577 | -32.6% | NET 11 lower; intervals separate |

## Large typed YAML: .NET 10

Generated targets are 16, 64 and 128 MiB (actual UTF-8 input sizes: 16,843,188; 67,461,742; 134,999,224 bytes). The models include nested objects, lists, dictionaries, enums, dates, GUIDs and nullable scalar values. Setup checks cross-library round trips. Input limits are raised explicitly for these cases.

Times below are **ms/op**; allocations are **MiB/op**. BenchmarkDotNet labels these allocation values MB but uses 1,048,576 bytes per MB. Allocation values are rounded by the source export; expanded byte counts would imply false precision.

| Operation / target | YamlLib ms | YamlDotNet ms | YamlLib allocation | YamlDotNet allocation | YDN / YamlLib mean time | Interval check |
| --- | --- | --- | --- | --- | --- | --- |
| Deserialize / 16 MiB | 47.8 ± 19.405 | 371.74 ± 186.257 | 36.77 MiB | 227.61 MiB | 7.78× | YamlLib lower; intervals separate |
| Deserialize / 64 MiB | 187.72 ± 34.926 | 1,495.27 ± 433.244 | 147.07 MiB | 884.72 MiB | 7.97× | YamlLib lower; intervals separate |
| Deserialize / 128 MiB | 383.7 ± 559.778 | 2,935.59 ± 728.706 | 294.14 MiB | 1769.53 MiB | 7.65× | YamlLib lower; intervals separate |
| Serialize / 16 MiB | 12.46 ± 0.632 | 409.33 ± 84.845 | 36.73 MiB | 141.33 MiB | 32.85× | YamlLib lower; intervals separate |
| Serialize / 64 MiB | 56.98 ± 18.625 | 1,758.68 ± 302.23 | 147.11 MiB | 566.44 MiB | 30.86× | YamlLib lower; intervals separate |
| Serialize / 128 MiB | 111.77 ± 35.024 | 3,331.76 ± 213.456 | 294.32 MiB | 1133.87 MiB | 29.81× | YamlLib lower; intervals separate |

No .NET 11 large-input measurement is present. In particular, the 128 MiB YamlLib deserialization interval is very wide (383.70 ± 559.778 ms). Its point estimate must not be presented as a precisely established speed ratio.

## Previous local package versus this source version

The matched cases compare `0.1.0-preview.4` with the source build on the same runtime/model/delegate boundary. Setup requires identical emitted YAML and equivalent deserialized values. Negative changes mean lower time or allocation. Error intervals are retained even where they swamp a small mean difference.

| Runtime | Operation / shape | Previous µs | Current µs | Time change | Allocation | Alloc change | Interval check |
| --- | --- | --- | --- | --- | --- | --- | --- |
| .NET 10 | Deserialize / Small | 1.1758 ± 0.16902 | 1.0058 ± 0.0919 | -14.5% | 656 B → 304 B | -53.7% | Intervals overlap; ranking unresolved |
| .NET 10 | Deserialize / Records | 25.1167 ± 5.54091 | 20.8978 ± 1.93538 | -16.8% | 8,616 B → 4,296 B | -50.1% | Intervals overlap; ranking unresolved |
| .NET 10 | Deserialize / Text | 3.8259 ± 0.52642 | 3.9288 ± 1.02554 | +2.7% | 6,880 B → 6,528 B | -5.1% | Intervals overlap; ranking unresolved |
| .NET 10 | Serialize / Small | 0.5226 ± 0.04249 | 0.4113 ± 0.15805 | -21.3% | 816 B → 336 B | -58.8% | Intervals overlap; ranking unresolved |
| .NET 10 | Serialize / Records | 9.8197 ± 0.23355 | 8.1385 ± 1.26547 | -17.1% | 10,856 B → 6,264 B | -42.3% | YamlLib lower; intervals separate |
| .NET 10 | Serialize / Text | 5.2882 ± 0.61803 | 5.1566 ± 0.7194 | -2.5% | 9,104 B → 8,480 B | -6.9% | Intervals overlap; ranking unresolved |
| .NET 11 | Deserialize / Small | 1.2201 ± 0.30826 | 0.9866 ± 0.23833 | -19.1% | 656 B → 304 B | -53.7% | Intervals overlap; ranking unresolved |
| .NET 11 | Deserialize / Records | 22.8563 ± 7.12176 | 19.8334 ± 17.49238 | -13.2% | 8,616 B → 4,296 B | -50.1% | Intervals overlap; ranking unresolved |
| .NET 11 | Deserialize / Text | 4.0423 ± 0.68373 | 4.1065 ± 1.82616 | +1.6% | 6,880 B → 6,528 B | -5.1% | Intervals overlap; ranking unresolved |
| .NET 11 | Serialize / Small | 0.5374 ± 0.007 | 0.4078 ± 0.21383 | -24.1% | 816 B → 336 B | -58.8% | Intervals overlap; ranking unresolved |
| .NET 11 | Serialize / Records | 10.2729 ± 2.6979 | 7.8736 ± 0.52185 | -23.4% | 10,856 B → 6,264 B | -42.3% | Intervals overlap; ranking unresolved |
| .NET 11 | Serialize / Text | 5.4458 ± 1.84813 | 5.2496 ± 0.78263 | -3.6% | 9,104 B → 8,480 B | -6.9% | Intervals overlap; ranking unresolved |

### First-use cost

Each matched operation creates a serializer and performs the first serialization inside an already warmed process. This includes metadata/delegate setup, but does not measure process launch or application startup. Allocations here are KiB/op.

| Runtime | Previous ms | Current ms | Time change | Allocation | Alloc change | Interval check |
| --- | --- | --- | --- | --- | --- | --- |
| .NET 10 | 2.824 ± 0.3845 | 3.095 ± 3.632 | +9.6% | 126.25 KiB → 77.33 KiB | -38.7% | Intervals overlap; ranking unresolved |
| .NET 11 | 2.724 ± 3.2779 | 2.935 ± 0.6486 | +7.7% | 126.25 KiB → 76.87 KiB | -39.1% | Intervals overlap; ranking unresolved |

The current mean first-use time is higher while allocation is about 39% lower. Because the intervals overlap, this run does not precisely establish the size of the startup time penalty. Expression compilation is part of the current implementation; steady-state improvements do not remove its first-use cost.

## Parser, real-world files and runtime snapshot

These suites use the current YamlLib project reference. `ParseYamlLib1` and `WriteYamlLib1` are historical method names; they do not mean this run loaded the old Lib1 repository. Semantic checks run before timing. Each workload differs in structure and size, so there is no single honest average speedup across them.

| Runtime | 4,439-byte AppSettings fixture | YamlLib µs | YamlDotNet µs | YamlLib allocation | YamlDotNet allocation | YDN / YamlLib mean time |
| --- | --- | --- | --- | --- | --- | --- |
| .NET 10 | Parse YAML | 25.968 ± 12.7005 | 192.248 ± 46.3854 | 22.68 KiB | 246.45 KiB | 7.40× |
| .NET 10 | Emit YAML | 6.441 ± 0.793 | 86.226 ± 12.6569 | 9.04 KiB | 77.25 KiB | 13.39× |
| .NET 11 | Parse YAML | 26.5 ± 13.297 | 194.779 ± 26.119 | 22.68 KiB | 246.45 KiB | 7.35× |
| .NET 11 | Emit YAML | 6.341 ± 1.559 | 95.066 ± 32.109 | 9.04 KiB | 77.22 KiB | 14.99× |

All 306 exported measurements, including every individual corpus and real-world sample, are in [the complete readable tables](runs/2026-12-03-short/measurements.md). No CSV reading is required. The earlier corpus run is kept separate from later runtime reruns; repeats are not averaged.

## Comparing future runs

Run snapshots are immutable. Reusing an ID with different measurement inputs is rejected. Reusing the same saved inputs produces the same data hash; it is not evidence that a fresh benchmark ran.

For a future completed run, use a new run ID and supply this snapshot to compare matching cases:

```powershell
./tools/Write-PerformanceReport.ps1 -RunId RUN_ID -Compare docs/performance/runs/2026-12-03-short/results.json
```

The command only reads saved results and writes Markdown. Comparison keys are suite, runtime, operation, workload and implementation. Added/removed cases are reported separately. The comparison preserves each run’s environment, runtime and source information; a numerical difference alone does not establish that the code change caused it.

## Image review

The previous two chart images contain values consistent with the exports, but logarithmic axes compress the differences and timing bars overlap some labels. They are unsuitable as the sole evidence of a winning implementation. This report uses explicit units and values, computed ratios, visible uncertainty and source fingerprints. No new image generation is necessary.

## Limits of the conclusion

- The results do not measure CPU utilization, CPU time, peak/retained memory, power consumption, concurrency scalability or tail latency.
- These reports do not establish full YAML feature parity, a universal fastest-library claim, original Lib1-versus-Lib2 superiority, or performance of the configuration-file provider.
- JSON uses different syntax and escaping. The text-heavy comparison must not be described as a controlled parser-only comparison.
- Setup, fixture generation and most first-use work are excluded from throughput timings. First-use cost is reported separately.
- Three measured iterations and one launch are limited evidence for small percentage changes. A longer targeted run is needed before making precise claims about close results.
- Full performance measurement of this matrix cannot fit a 30-second budget: a single 128 MiB YamlDotNet operation takes about three seconds before warmups, repeated iterations, process builds and other cases. Regenerating this report from saved results takes seconds and runs no benchmarks.

## Auditable sources

[Normalized immutable run snapshot](runs/2026-12-03-short/results.json) contains all values and source hashes. Generated BenchmarkDotNet Markdown reports retain the environment and statistics. The source CSVs are archived for audit, but the complete readable tables above contain their relevant values.

| Report | Cases | BDN | CSV SHA-256 | Raw source |
| --- | --- | --- | --- | --- |
| [artifacts/current-public/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv](runs/2026-12-03-short/sources/current-public/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report-github.md) | 60 | 0.15.8 | `e378c3b3cdbb7ff9ec529d1e8ea80791294d94f1fb42ce84eb122fcab0beef15` | [CSV](runs/2026-12-03-short/sources/current-public/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv) |
| [artifacts/current-realworld-net10/results/RealWorldYamlBenchmarks-report.csv](runs/2026-12-03-short/sources/current-realworld-net10/results/RealWorldYamlBenchmarks-report-github.md) | 40 | 0.16.0-preview.2 | `7caa0ec6a1422a99b31fadb3c45e42735fe9ebc634c3bd5e609fff92b1d61b56` | [CSV](runs/2026-12-03-short/sources/current-realworld-net10/results/RealWorldYamlBenchmarks-report.csv) |
| [artifacts/current-large-net10/results/LargeTypedYamlBenchmarks-report.csv](runs/2026-12-03-short/sources/current-large-net10/results/LargeTypedYamlBenchmarks-report-github.md) | 12 | 0.16.0-preview.2 | `7b83ceef6f2f6ce8f056477d27f326978b8e5518dc334251aea377f449416ec1` | [CSV](runs/2026-12-03-short/sources/current-large-net10/results/LargeTypedYamlBenchmarks-report.csv) |
| [artifacts/current-typed-net10/results/TypedThroughputBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net10/results/TypedThroughputBenchmarks-report-github.md) | 18 | 0.16.0-preview.2 | `62b207e86e61693bbe3a35f9bad6be3825456e1af4cf109bcb8853ca36dca85e` | [CSV](runs/2026-12-03-short/sources/current-typed-net10/results/TypedThroughputBenchmarks-report.csv) |
| [artifacts/current-typed-net10/results/MatchedThroughputBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net10/results/MatchedThroughputBenchmarks-report-github.md) | 12 | 0.16.0-preview.2 | `87dabc0946c7ed93cc341e8a66dcdc3e7101992ef7f27c05fb865b5b066b4914` | [CSV](runs/2026-12-03-short/sources/current-typed-net10/results/MatchedThroughputBenchmarks-report.csv) |
| [artifacts/current-typed-net10/results/MatchedMetadataBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net10/results/MatchedMetadataBenchmarks-report-github.md) | 2 | 0.16.0-preview.2 | `eef0cd5113c2c0dd88a9230c2e432f463aeb5cfda58c6a80d04b7186c5a8fc8c` | [CSV](runs/2026-12-03-short/sources/current-typed-net10/results/MatchedMetadataBenchmarks-report.csv) |
| [artifacts/current-typed-net10/results/SerializerMetadataBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net10/results/SerializerMetadataBenchmarks-report-github.md) | 1 | 0.16.0-preview.2 | `ffbf6456ab2de7cf464b92944cf90f5f549a1ab420f179ff11765c7d77fdbeb5` | [CSV](runs/2026-12-03-short/sources/current-typed-net10/results/SerializerMetadataBenchmarks-report.csv) |
| [artifacts/current-runtime-net10/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report.csv](runs/2026-12-03-short/sources/current-runtime-net10/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report-github.md) | 4 | 0.16.0-preview.2 | `5994a73faa06d09d3686c178f4068503c0bea47c452f828666df9e8fcb0a692f` | [CSV](runs/2026-12-03-short/sources/current-runtime-net10/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report.csv) |
| [artifacts/current-runtime-net10/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv](runs/2026-12-03-short/sources/current-runtime-net10/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report-github.md) | 60 | 0.16.0-preview.2 | `2c86901bba3746149b6b92c84cbd18fe22ecc942377a8e50bb3234e2bf157840` | [CSV](runs/2026-12-03-short/sources/current-runtime-net10/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv) |
| [artifacts/current-typed-net11/results/TypedThroughputBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net11/results/TypedThroughputBenchmarks-report-github.md) | 18 | 0.16.0-preview.2 | `023d6d62aa83f132b6fdcc8478b0b21875d35c7a437ae1a22b2fd6f6effcd5d1` | [CSV](runs/2026-12-03-short/sources/current-typed-net11/results/TypedThroughputBenchmarks-report.csv) |
| [artifacts/current-typed-net11/results/MatchedThroughputBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net11/results/MatchedThroughputBenchmarks-report-github.md) | 12 | 0.16.0-preview.2 | `44f7d8ea0fcf8b61e647b37a971968a3134149e46bf152b70d0e711f348eecf9` | [CSV](runs/2026-12-03-short/sources/current-typed-net11/results/MatchedThroughputBenchmarks-report.csv) |
| [artifacts/current-typed-net11/results/MatchedMetadataBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net11/results/MatchedMetadataBenchmarks-report-github.md) | 2 | 0.16.0-preview.2 | `6c13861a4503536c409aaa7c293172d1e5b01a4cbb3f363018d1f39bff722ec2` | [CSV](runs/2026-12-03-short/sources/current-typed-net11/results/MatchedMetadataBenchmarks-report.csv) |
| [artifacts/current-typed-net11/results/SerializerMetadataBenchmarks-report.csv](runs/2026-12-03-short/sources/current-typed-net11/results/SerializerMetadataBenchmarks-report-github.md) | 1 | 0.16.0-preview.2 | `0afe4986976d8be11267b25d1c3bcae2956724667bcfa6fd7b5b8bb0e983dbe3` | [CSV](runs/2026-12-03-short/sources/current-typed-net11/results/SerializerMetadataBenchmarks-report.csv) |
| [artifacts/current-runtime-net11/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report.csv](runs/2026-12-03-short/sources/current-runtime-net11/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report-github.md) | 4 | 0.16.0-preview.2 | `63bd7f828aa8ccbedd8e2d4dd2302afa7b5011a7d15295fd76285dcdc4a2c468` | [CSV](runs/2026-12-03-short/sources/current-runtime-net11/results/YamlLib.Benchmarks.RuntimeSnapshotBenchmarks-report.csv) |
| [artifacts/current-runtime-net11/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv](runs/2026-12-03-short/sources/current-runtime-net11/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report-github.md) | 60 | 0.16.0-preview.2 | `6d74b27312cc5b91034f0478ac701f781475570d4f04a4d300724bfe477917e0` | [CSV](runs/2026-12-03-short/sources/current-runtime-net11/results/YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv) |

The CSV hashes demonstrate which exported values were used and detect later changes. They are not independent certification of the benchmark implementation or a replacement for run-time binary provenance.
