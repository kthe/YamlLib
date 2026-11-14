# YamlLib

YAML parsing, a mutable document model, a forward-only writer, and object serialization for .NET.

```csharp
using YamlLib;

var node = YamlNode.Parse("server:\n  port: 8080\n");
var yaml = node?.ToYaml();

var serializer = new YamlSerializer();
var text = serializer.Serialize(new { Name = "example", Port = 8080 });
```

The package contains `netstandard2.0`, `net10.0`, and `net11.0` assets. The
`netstandard2.0` asset is the compatibility fallback for .NET Framework 4.8 and
other supported .NET consumers without a dedicated asset. A `netstandard2.1`
asset is not needed for this code path: the optimized span and lookup paths use
newer runtime APIs. The fallback does not directly recognize `Int128`, `UInt128`,
`Half`, `DateOnly`, or `TimeOnly` as scalar types.

The writer emits block style. The document writer does not currently preserve comments or emit tags, anchors, aliases, and complex mapping keys. Check whether these limits fit your use case before relying on round trips for arbitrary YAML.

Parsing defaults to a maximum depth of 256 and 16 Mi UTF-16 characters. `YamlSerializerOptions` exposes lower `MaxDepth` and `MaxInputLength` limits for untrusted input. The character limit applies after decoding, so limit bytes at the transport or file boundary too.

See the [compatibility report](https://github.com/kthe/1003-yaml/blob/main/docs/compatibility.md),
[migration guide](https://github.com/kthe/1003-yaml/blob/main/docs/migration-from-yamldotnet.md),
[security guidance](https://github.com/kthe/1003-yaml/blob/main/SECURITY.md), and
[support policy](https://github.com/kthe/1003-yaml/blob/main/SUPPORT.md) before adopting
a preview release.

## Measured performance

The [public benchmark report](https://github.com/kthe/1003-yaml/blob/main/docs/performance/2026-11-14/report.md)
compares YamlLib with YamlDotNet 18.1.0 on .NET 10 and 11. It includes workload sizes,
operation counts, times, allocations, and raw CSVs. The largest generated typed YAML
input was 134,999,224 UTF-8 bytes. Results are directional BenchmarkDotNet ShortRun
measurements from one machine; see the report for method and feature limits.

## Performance and runtime limits

Reuse a `YamlSerializer` instance so it can cache type metadata and compiled accessors. First use includes setup costs; steady-state benchmarks do not measure them. Object accessors use runtime expression compilation. NativeAOT and trimming compatibility have not been validated.

Typed deserialization rejects recursive aliases. Compatible aliases can share an already materialized object; aliases requested as a different CLR type may require another conversion. Input and depth limits bound some costs but do not establish a total-work budget for alias conversions.
