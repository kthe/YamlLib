# YamlLib performance

## Reference results

The charts below include runtime and source-generated YamlLib and were generated on the machine listed in the [reference report](performance/report.html). Download that HTML file to open the full report in your browser. The [exact CSV](performance/measurements.csv) is also checked in. Your local measurements will reflect your hardware, runtime patches, and system load.

**Speed.** Read and write are side by side for each input size. YamlDotNet
.NET 10 is 1× for each case; longer bars mean higher throughput. The values on
the right of each card show the measured average time per operation.

![Read and write speed with measured time per operation](performance/speed.svg)

**Allocated memory.** YamlDotNet .NET 10 is 100% for each case; shorter bars
mean fewer managed bytes allocated. The values show the measured amount per
operation. The dashed line marks the reference in both charts.

![Read and write memory with allocated bytes per operation](performance/allocation.svg)

### Latest reference results

This snapshot is the Windows x64 run from **2026-12-05 18:16 UTC** on an AMD
Ryzen 5 5600X, using .NET 10.0.15 and .NET 11.0.0. The source worktree was
modified. Times are mean microseconds per operation, with the BenchmarkDotNet
**99.9% confidence-interval half-width**; bytes are managed allocations per
operation. The charts above show all 60 cases. The
[HTML report](performance/report.html) includes the machine details, input
fingerprints, and unrounded values; the [CSV](performance/measurements.csv)
contains the unrounded measurements.

| Component | Reference version |
| --- | --- |
| YamlLib runtime and source-generated | 1.0.0 source checkout; revision `1a14eb9b1e31ec8cc072a1bbbca840230464e9a8`, modified |
| YamlDotNet | 18.1.0 |
| System.Text.Json runtime and source-generated | 10.0.15 on .NET 10; 11.0.0 on .NET 11, supplied by the shared framework |
| BenchmarkDotNet | 0.16.0-preview.2 |
| .NET SDK | 11.0.100 |

The reference measures source-built YamlLib, not the published NuGet package.
YamlDotNet's assembly compatibility version, `18.0.0.0`, is not its package
version. New runs capture actual assembly informational versions alongside the
fixtures and include concise versions in both charts and full versions in the
HTML report. Rendering historical raw results without this metadata requires a
new benchmark run; the renderer does not substitute its own installed versions.

**What looks good:** for these inputs, YamlLib uses substantially less time and
managed memory than YamlDotNet. For large writes, generated System.Text.Json
also has a lower mean than its runtime path on both runtimes in this snapshot.

**What needs care:** generated YamlLib is not consistently faster than runtime
YamlLib; in particular, its large-write mean is higher here. Some intervals are
wide, and .NET 11 does not win every case. These are measurements of one
synthetic workload, not universal library or runtime rankings. YAML and JSON
carry the same model values but are different formats and do different work.

### Investigating large writes and .NET versions

In the reference run, generated YamlLib took 7.7% longer than runtime YamlLib
on .NET 10 and 8.2% longer on .NET 11 for large writes. Their reported 99.9%
intervals overlap substantially. Four additional complete quick runs per
runtime, alternating runtime order, showed a higher generated mean in all eight
large-write comparisons. The median of those four run means for YamlLib
runtime/generated was 889.16/932.70 µs on .NET 10 and 880.24/941.54 µs on
.NET 11. For System.Text.Json runtime/generated it was 947.25/781.15 µs on
.NET 10 and 1,079.82/884.03 µs on .NET 11.

This suggests a repeatable pattern on this machine, not a proven general
regression: each run has only five measured iterations, and the measurements
are noisy. The generated writer and the runtime expression-compiled writer both
use typed scalar calls and the shared YAML pipeline. They are not identical:
generated writers look up member names in an array and check null-omission
options, while the runtime compiler embeds names and specializes omission.
The generated contract is also adapted through another delegate. These are
possible overhead sources, **not an identified cause**. Profiling and a
controlled benchmark are needed before attributing the difference or changing
the writer.

The reference does **not** show .NET 11 being slower in general: its mean was
lower in 13 of the 30 paired cases and higher in 17, including noise-sensitive
comparisons. Large-write runtime YamlLib was nearly the same on both; the JSON
paths were slower on .NET 11 in the reference and all four additional runs.
Those normal runs use separately built `net10.0` and `net11.0` assemblies.

To separate the build target from the runtime, three further paired runs used
the **same `net10.0` assembly** on .NET 10.0.15 and 11.0.0, again alternating
order. For large writes, JSON runtime was 13.2%–15.9% slower on .NET 11 and
generated JSON was 12.2%–16.4% slower in those pairs; runtime YamlLib ranged
from 3.9% faster to 2.7% slower. This points to a runtime/framework-dependent
effect for this JSON workload on this machine, but does not identify whether
the cause is library code, JIT behavior, or another factor. It does not prove a
general .NET 11 regression. A longer, isolated, multi-process benchmark and
profiling across machines and platforms are needed to investigate further.

Each input contains records with integers, decimals, fractional values, booleans, text, and optional values. The YAML inputs are 768 bytes, 4 KiB, and 256 KiB. YamlLib runtime, YamlLib source-generated, and YamlDotNet receive the same YAML input; runtime and source-generated System.Text.Json use equivalent JSON. Reads convert text to objects and writes convert objects to text. File I/O is outside the measurement.

The current runner measures **30 cases per runtime**: read and write at three sizes
for five paths. The generated serializers use `SizeBenchmarkContext` and
`JsonBenchmarkContext` with strict generated contracts. Before timing, every
reader must preserve all values, every YAML reader must accept every YAML
writer's output, and generated/runtime output must be identical for YamlLib and
System.Text.Json. This prevents measuring a reflection fallback or a different
workload as source generation.

### Allocation and comparison scope

Allocation is the cumulative managed bytes created during one read or write,
including temporary parser objects and the returned model or string. It is not
retained memory, peak memory, or input size. For the 4,096-byte YAML input with
16 records, the reference reports 179,815 B/op (175.6 KiB) for YamlDotNet on
.NET 10 and 7,128 B/op for runtime and generated YamlLib. The chart divides bytes
by 1,024 for KiB; the eight-call batch is already normalized by BenchmarkDotNet.

The YAML fixture is produced by YamlDotNet, then given unchanged to all three
YAML readers. Serializer construction, contract warmup, fixture creation, and
value verification are outside timing. YamlDotNet uses reused camel-case
serializer/deserializer builders, with write aliases disabled; reads use its
standard runtime deserializer. This does not compare a generated or statically
configured YamlDotNet path.

The workload deliberately includes escaped, non-ASCII, multiline strings and
several numeric types. It is a fair comparison of these configured APIs on these
inputs, not a complete comparison of either library's features or all YAML
documents. Plain scalars, aliases, other model shapes, cold start, other
platforms, and longer isolated runs would need separate measurements.

## Interpreting source generation

Do not use this report as a claim that YamlLib source generation should accelerate
an already-warmed serializer. YamlLib's reflection path compiles and caches
member accessors, while generated mode supplies equivalent generated delegates.
After that first-use metadata work, both modes deliberately use the same YAML
parser, token recorder, object materializer, writer, safety checks, and recursive
type dispatch. The report measures that shared steady-state path and excludes
first-use metadata construction.

Similar YamlLib runtime/generated timings therefore mean the generated contract
has replaced metadata construction, not the parser or serializer engine. A
generated contract still provides compile-time model diagnostics and strict
`RequireGeneratedTypes` behavior. It is not currently evidence of a steady-state
speed or allocation improvement, Native AOT support, or trimming safety.

System.Text.Json is not the same architecture: its generated metadata can select
generated converters and property access paths inside its hot serialization
pipeline. Its generated write improvement is not automatically transferable to a
YAML implementation that shares parser and writer engines between both modes.

## Run the comparison yourself

On Windows, Linux, or macOS, use **PowerShell 7** and the **.NET 11 SDK**:

```powershell
git clone https://github.com/kthe/YamlLib.git
cd YamlLib
pwsh -File tools/Run-QuickPerformance.ps1
```

Open `artifacts/quick-performance/report.html` in a browser. The self-contained
report includes the machine, .NET versions, input hashes, charts, and exact
values. It measures the installed .NET 10 and 11 runtimes; install the .NET 10
runtime alongside the SDK to include both. To select one runtime, use
`./tools/Run-QuickPerformance.ps1 -Runtime 11`. The runner targets about 30
seconds once packages are restored; slower machines may take longer.

For a fast correctness-only check without timing, run:

```sh
dotnet run --project benchmarks/YamlLib.SizeBenchmarks -c Release -f net11.0 -- --verify-fixtures
```

The quick job uses two warmups and five measured iterations per case with tiered compilation disabled. It checks that all values round trip before measuring. Serializer contracts are warmed; this measures steady-state operations, not compilation cost, first-use latency, or Native AOT. Use the confidence intervals in the report to interpret close timings. A run with one runtime uses YamlDotNet on that runtime as its reference.
