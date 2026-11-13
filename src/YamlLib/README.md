# YamlLib

YAML parsing, a mutable document model, a forward-only writer, and object serialization for .NET.

```csharp
using YamlLib;

var node = YamlNode.Parse("server:
  port: 8080
");
var yaml = node?.ToYaml();

var serializer = new YamlSerializer();
var text = serializer.Serialize(new { Name = "example", Port = 8080 });
```

The package contains `netstandard2.0`, `net10.0`, and `net11.0` assets. The `netstandard2.0` asset uses compatibility code and does not directly recognize `Int128`, `UInt128`, `Half`, `DateOnly`, or `TimeOnly` as scalar types. The modern assets have optimized span and lookup paths.

The writer emits block style. The document writer does not currently preserve comments or emit tags, anchors, aliases, and complex mapping keys. Check whether these limits fit your use case before relying on round trips for arbitrary YAML.

Parsing defaults to a maximum depth of 256 and 16 Mi UTF-16 characters. `YamlSerializerOptions` exposes lower `MaxDepth` and `MaxInputLength` limits for untrusted input. The character limit applies after decoding, so limit bytes at the transport or file boundary too.

See the repository compatibility, migration, security, and support documents before adopting a preview release.

## Performance and runtime limits

Reuse a `YamlSerializer` instance so it can cache type metadata and compiled accessors. First use includes setup costs; steady-state benchmarks do not measure them. Object accessors use runtime expression compilation. NativeAOT and trimming compatibility have not been validated.

Typed deserialization rejects recursive aliases. Compatible aliases can share an already materialized object; aliases requested as a different CLR type may require another conversion. Input and depth limits bound some costs but do not establish a total-work budget for alias conversions.
