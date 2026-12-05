# YamlLib

YamlLib is a high-performance YAML library for .NET and an alternative to
YamlDotNet. It combines C# object serialization, optional source generation,
and configurable safety limits.

**Targets:** .NET Standard 2.0 and 2.1, .NET 10, and .NET 11.

## Key features

- **Typed serialization:** read and write C# models.
- **Document editing:** work with mappings, sequences, and scalars.
- **Event parsing:** process YAML without building a document tree.
- **Source generation:** opt in to generated contracts and strict mode.
- **Resource limits:** configure input length, nesting, and alias limits.

## Get started

Install YamlLib from NuGet:

```sh
dotnet add package YamlLib
```

```csharp
using System;
using System.Collections.Generic;
using YamlLib;

var serializer = new YamlSerializer();
var service = new Service
{
    Name = "Orders",
    Port = 8080,
    Tags = new List<string> { "api", "production" }
};

var yaml = serializer.Serialize(service);
Console.WriteLine(yaml);

var result = serializer.Deserialize<Service>(yaml);
Console.WriteLine($"{result?.Name}: {result?.Port}");

public sealed class Service
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
    public List<string> Tags { get; set; } = new();
}
```

Reuse the serializer for repeated operations: it caches type metadata and
compiled accessors. See the [quick-start sample](https://github.com/kthe/YamlLib/tree/main/samples/YamlLib.QuickStart)
for object serialization and document editing.

## Performance and memory

These are measured read and write results for **YamlLib runtime**, **YamlLib
source-generated**, **YamlDotNet**, and **System.Text.Json runtime and
source-generated**. Each chart compares small, medium, and large inputs on
.NET 10 and .NET 11.

In this warmed workload, YamlLib's read/write times and managed allocations are
closer to System.Text.Json than to YamlDotNet. This describes these measured
models, not JSON compatibility or a universal performance guarantee.

**Speed:** longer bars are better. **Managed allocations:** shorter bars are
better. Each case uses YamlDotNet on .NET 10 as its reference.

![Read and write speed comparison for YamlLib, YamlDotNet, and System.Text.Json](../../docs/performance/speed.svg)

![Read and write managed allocation comparison for YamlLib, YamlDotNet, and System.Text.Json](../../docs/performance/allocation.svg)

In this snapshot, YamlLib uses less time and managed memory than YamlDotNet for
the tested inputs. Generated YamlLib is not consistently faster than runtime
YamlLib; generated System.Text.Json is faster on some writes. These results are
not a universal ranking.

The YAML and JSON inputs contain the same model values, but the formats do
different work. Measurements are warmed, exclude file I/O, and come from one
Windows x64 Ryzen 5 5600X machine on 2026-12-05 using .NET 10.0.15 and
11.0.0, with five measured iterations per case and a modified worktree. Some
confidence intervals are wide.

Reference versions: **YamlLib 1.0.0 source checkout** (not the published package),
**YamlDotNet 18.1.0**, **System.Text.Json 10.0.15 / 11.0.0** (runtime and
generated), **BenchmarkDotNet 0.16.0-preview.2**, and **.NET SDK 11.0.100**.

[Results, methodology, and reproduction](https://github.com/kthe/YamlLib/blob/main/docs/performance.md)

## Source-generated serialization

The YamlLib package includes its source generator; no separate generator package
is needed. It requires Roslyn 4.14 or newer (.NET SDK 9.0.300+).

```csharp
using System;
using YamlLib;

var context = new ServiceContext();
var options = new YamlSerializerOptions
{
    TypeInfoResolver = context,
    RequireGeneratedTypes = true
};
var serializer = new YamlSerializer(options);
var service = new ServiceSettings
{
    Name = "Orders API",
    Port = 8080
};

var yaml = serializer.Serialize(service);
Console.WriteLine(yaml);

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

## Safety and limitations

For untrusted data, configure input length, nesting, and alias limits, and cap
encoded bytes before decoding. Typed deserialization rejects recursive aliases.

- The document writer emits block-style YAML and does not preserve comments,
  original formatting, tags, anchors, aliases, or complex mapping keys.
- Source generation supports a subset of model shapes and reports unsupported
  shapes with `YAMLGEN001`. Native AOT and trimming compatibility are not
  guaranteed.
- The .NET Standard assets do not directly bind `Int128`, `UInt128`, `Half`,
  `DateOnly`, or `TimeOnly`.

## YAML application configuration

Use **YamlLib.Configuration** to load `appsettings.yaml`, environment-specific
YAML files, or custom `.yaml`/`.yml` files into `IConfiguration` in ASP.NET Core
and other .NET applications. It adds `AddYamlFile` and `AddYamlAppSettings`,
supports reload-on-change, and preserves configuration-provider precedence.

```shell
dotnet add package YamlLib.Configuration --version 1.0.0
```

[Download from NuGet](https://www.nuget.org/packages/YamlLib.Configuration/1.0.0) ·
[Configuration examples](https://github.com/kthe/YamlLib.Configuration#use-yaml-configuration) ·
[Source repository](https://github.com/kthe/YamlLib.Configuration)

Use YamlLib itself for typed model serialization, source generation, and YAML
document editing; the Configuration package is the file-provider integration.

## Feedback

[Repository](https://github.com/kthe/YamlLib) ·
[Report an issue](https://github.com/kthe/YamlLib/issues) ·
[MIT license](https://github.com/kthe/YamlLib/blob/main/LICENSE)
