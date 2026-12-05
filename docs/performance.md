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

This snapshot is the Windows x64 run from **2026-12-05 22:46 UTC** on an AMD
Ryzen 5 5600X, using .NET 10.0.15 and .NET 11.0.0, from a clean source checkout.
Times are mean microseconds per operation, with the BenchmarkDotNet
**99.9% confidence-interval half-width**; bytes are managed allocations per
operation. The charts above show all 60 cases. The
[HTML report](performance/report.html) includes the machine details, input
fingerprints, and unrounded values; the [CSV](performance/measurements.csv)
contains the unrounded measurements.

| Component | Reference version |
| --- | --- |
| YamlLib runtime and source-generated | 1.0.1 source checkout; revision `5deb8f4dfac08b56c6e434a95521422310bf5b63`, clean |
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

For these inputs, YamlLib uses less time and managed memory than YamlDotNet.
For every runtime/generated YamlLib case, both its mean time and allocated bytes
are numerically closer to the corresponding System.Text.Json mode than to
YamlDotNet on the same runtime: **48 of 48 comparisons** across reads, writes,
three sizes, and two runtimes. This is a workload-specific observation, not
format compatibility or a universal performance guarantee.

Generated YamlLib is not consistently faster than runtime YamlLib. Generated
System.Text.Json has lower write means than its runtime path in this snapshot.
Some confidence intervals are wide; close timings do not establish a general
library or runtime ranking. Profiling and longer isolated runs across multiple
machines are needed before attributing differences to implementation details.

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
16 records, the reference reports 179,760 B/op (175.5 KiB) for YamlDotNet on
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

In particular, the benchmark does not exercise document editing or complex
mapping keys. YamlDotNet's representation model supports sequence/mapping nodes
as keys; YamlLib's current document writer accepts only scalar keys and throws
`NotSupportedException` for complex keys. Nested mappings/sequences as values
are supported. Performance comparisons do not imply writer feature equivalence
or API interchangeability.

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
