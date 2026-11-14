# Measured YAML performance — 14 November 2026

BenchmarkDotNet ShortRun measured 238 cases across five suites, with three warmup
and three measured iterations per case. Each number below is a mean **per operation**,
not a full batch time. Setup, input generation, semantic checks, and first-use type
metadata compilation were outside the timed code. The run used BenchmarkDotNet
0.16.0-preview.2 on Windows 11 with an AMD Ryzen 5 5600X (6 physical, 12 logical
cores). These are directional results, not a cross-machine guarantee. The raw reports retain
BenchmarkDotNet error estimates and allocation values for every case.

| Suite | Cases | Runtime | CSV | Charts |
| --- | ---: | --- | --- | --- |
| Shared YAML DOM corpus | 60 | .NET 10 | [Results](shared-corpus.csv) | [Time](shared-corpus-time.png) · [allocation](shared-corpus-allocation.png) |
| Typed serializers | 36 | .NET 10 and 11 | [Results](typed-serialization.csv) | [Time](typed-serialization-time.png) · [allocation](typed-serialization-allocation.png) |
| Real-world and stress YAML | 80 | .NET 10 and 11 | [Results](real-world-yaml.csv) | [Time](real-world-yaml-time.png) · [allocation](real-world-yaml-allocation.png) |
| Generated large typed YAML | 24 | .NET 10 and 11 | [Results](large-typed-yaml.csv) | [Time](large-typed-yaml-time.png) · [allocation](large-typed-yaml-allocation.png) |

The other 38 measured cases cover matched package baseline, metadata, and runtime
snapshots. Their raw local outputs are under `artifacts/performance-run-20261114/`.
They are diagnostic history rather than part of the public library comparison.

## What the measurements show

Values below 1 mean YamlLib used less time than YamlDotNet. Each median is computed
from the **per-file or per-scenario mean ratios**; it is not a pooled throughput score.

| Operation | .NET 10 median YamlLib / YamlDotNet | .NET 11 median |
| --- | ---: | ---: |
| Shared corpus, 15 DOM parse scenarios | 0.132× | — |
| Shared corpus, 15 DOM emit scenarios | 0.074× | — |
| Real-world corpus, 10 DOM parse files | 0.117× | 0.117× |
| Real-world corpus, 10 DOM emit files | 0.074× | 0.063× |

For a **32-record typed object**, on .NET 10, YamlLib deserialized in 20.56 µs and
allocated 4,296 B per operation; YamlDotNet took 297.56 µs and allocated 258,364 B.
Serialization was 7.74 µs / 6,264 B for YamlLib and 239.64 µs / 153,463 B for
YamlDotNet. System.Text.Json is in the CSV as a cross-format reference with different
input/output syntax and escaping rules.

The generated typed inputs contain 4,604, 18,416, and 36,832 records. Their exact
UTF-8 sizes are 16,843,188, 67,461,742, and 134,999,224 bytes. The largest input is
128.745 MiB (about 135 MB). For that input:

![Large typed YAML time by runtime and operation](large-typed-yaml-time.png)

![Large typed YAML managed allocation by runtime and operation](large-typed-yaml-allocation.png)

| Runtime and operation | YamlLib mean / allocated MB | YamlDotNet mean / allocated MB |
| --- | ---: | ---: |
| .NET 10 deserialize | 392.98 ms / 294.13 MB | 3,006.46 ms / 1769.52 MB |
| .NET 10 serialize | 123.69 ms / 294.32 MB | 3,460.84 ms / 1128.25 MB |
| .NET 11 deserialize | 357.25 ms / 294.13 MB | 2,983.97 ms / 1743.13 MB |
| .NET 11 serialize | 121.58 ms / 294.32 MB | 3,747.19 ms / 1131.08 MB |

The real-world inputs range from 184 to 1,187 UTF-8 bytes. Each name and byte size
appears in the charts and each operation is measured independently. The generator and
cross-reader checks are described in [the reproduction guide](../../performance.md).

The results compare YamlLib with YamlDotNet 18.1.0 for these workloads. They do not
establish the fastest C# YAML library overall or equal feature coverage. Several small
cases have broad error intervals, so inspect the CSV before ranking close results.
