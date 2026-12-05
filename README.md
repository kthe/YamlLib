# YamlLib

Read and write YAML as C# objects, edit documents, or process parser events.
YamlLib offers runtime and source-generated serialization with configurable
resource limits.

[![Build and tests](https://github.com/kthe/YamlLib/actions/workflows/ci.yml/badge.svg)](https://github.com/kthe/YamlLib/actions/workflows/ci.yml)
[![Benchmark report](https://github.com/kthe/YamlLib/actions/workflows/benchmark-report.yml/badge.svg)](https://github.com/kthe/YamlLib/actions/workflows/benchmark-report.yml)

**Targets:** .NET Standard 2.0 and 2.1, .NET 10, and .NET 11.

## Key features

- **Typed serialization:** read and write C# models.
- **Document editing:** work with mappings, sequences, and scalars.
- **Event parsing:** process YAML without building a document tree.
- **Source generation:** opt in to generated contracts and strict mode.
- **Resource limits:** configure input length, nesting, and alias limits.

## Get started

Once YamlLib is published to your NuGet source:

```sh
dotnet add package YamlLib
```

Before publication, [build a local package](#build-and-contribute).

```csharp
using System;
using YamlLib;

var serializer = new YamlSerializer();
var settings = serializer.Deserialize<ServiceSettings>("name: Orders API\nport: 8080\n")
    ?? throw new InvalidOperationException("The YAML document has no service settings.");

settings.Port = 9090;
var yaml = serializer.Serialize(settings);
Console.WriteLine(yaml);

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

Reuse the serializer for repeated operations: it caches type metadata and
compiled accessors. See the [quick-start sample](samples/YamlLib.QuickStart/Program.cs)
for object serialization and document editing.

## Performance and memory

These are measured read and write results for **YamlLib runtime**, **YamlLib
source-generated**, **YamlDotNet**, and **System.Text.Json runtime and
source-generated**. Each chart compares small, medium, and large inputs on
.NET 10 and .NET 11.

**Speed:** longer bars are better. **Managed allocations:** shorter bars are
better. Each case uses YamlDotNet on .NET 10 as its reference.

![Read and write speed comparison for YamlLib, YamlDotNet, and System.Text.Json](docs/performance/speed.svg)

![Read and write managed allocation comparison for YamlLib, YamlDotNet, and System.Text.Json](docs/performance/allocation.svg)

In this snapshot, YamlLib uses less time and managed memory than YamlDotNet for
the tested inputs. Generated YamlLib is not consistently faster than runtime
YamlLib; generated System.Text.Json is faster on some writes. These results are
not a universal ranking.

The YAML and JSON inputs contain the same model values, but the formats do
different work. Measurements are warmed, exclude file I/O, and come from one
Windows x64 Ryzen 5 5600X machine on 2026-12-05 using .NET 10.0.15 and
11.0.0, with five measured iterations per case and a modified worktree. Some
confidence intervals are wide.

[Results and methodology](docs/performance.md) ·
[Run the comparison on Windows, Linux, or macOS](docs/performance.md)

## Source-generated serialization

The YamlLib package includes its source generator; no separate generator package
is needed. It requires Roslyn 4.14 or newer (.NET SDK 9.0.300+).

```csharp
using System;
using YamlLib;

var serializer = new YamlSerializer(new YamlSerializerOptions
{
    TypeInfoResolver = new ServiceContext(),
    RequireGeneratedTypes = true
});

var yaml = serializer.Serialize(new ServiceSettings { Name = "Orders API", Port = 8080 });
var settings = serializer.Deserialize<ServiceSettings>(yaml);
Console.WriteLine(settings?.Name);

[YamlSerializable(typeof(ServiceSettings))]
internal partial class ServiceContext : YamlSerializerContext;

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

Strict mode rejects missing generated contracts instead of falling back to
reflection. Supported shapes include mutable parameterless classes, scalars,
arrays, and `List<T>`/`Dictionary<TKey, TValue>`; unsupported shapes produce
the `YAMLGEN001` diagnostic. Generation avoids runtime contract discovery, but
does not guarantee faster steady-state operations. Native AOT and trimming
compatibility are not guaranteed.

When referencing the library project rather than the NuGet package, also
reference the generator project as an analyzer, as in the
[benchmark project](benchmarks/YamlLib.SizeBenchmarks/YamlLib.SizeBenchmarks.csproj).
See [source-generation performance notes](docs/performance.md#interpreting-source-generation).

## Limits and compatibility

Input length, nesting, and alias limits help bound resource use; typed
deserialization rejects recursive aliases. For untrusted data, set appropriate
limits and cap encoded bytes before decoding.

The document writer emits block-style YAML and does not preserve comments,
original formatting, tags, anchors, aliases, or complex mapping keys. The
.NET Standard assets do not directly bind `Int128`, `UInt128`, `Half`,
`DateOnly`, or `TimeOnly`.

## Related package

For YAML app settings with `Microsoft.Extensions.Configuration`, use
[`YamlLib.Configuration`](https://github.com/kthe/YamlLib.Configuration).

## Build and contribute

Developing the repository requires the .NET 11 SDK. To build a local package
before publication:

```sh
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
```

Add `artifacts/packages` as a NuGet source, keeping your usual source for
dependencies. The [performance guide](docs/performance.md) covers benchmark
reproduction; [AGENTS.md](AGENTS.md) describes contribution checks.

[Changelog](CHANGELOG.md) · [MIT license](LICENSE) · [Report an issue](https://github.com/kthe/YamlLib/issues)
