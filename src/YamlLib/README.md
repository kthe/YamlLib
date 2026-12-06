# YamlLib

**Read and write YAML as C# objects, edit documents, or process parser events.**
YamlLib gives you a choice of runtime or source-generated contracts in one
package, with configurable limits for untrusted input.

- **Work with your models:** serialize and deserialize typed C# objects.
- **Choose your level:** edit a YAML document tree or handle parser events.
- **Generate contracts:** opt in to compile-time contracts and strict mode.
- **Control resource use:** configure input, nesting, and alias limits.

Targets .NET Standard 2.0/2.1, .NET 10, and .NET 11.

## Performance and safety

The charts compare YamlLib, YamlDotNet, and System.Text.Json across runtime and
generated paths, input sizes, and .NET versions. Longer speed bars are better;
shorter allocation bars are better. Each case uses YamlDotNet on .NET 10 as its
reference. YAML and JSON contain the same model values but are different formats
and do different work.

![Read and write speed with measured time per operation](../../docs/performance/speed.svg)

![Read and write memory with allocated bytes per operation](../../docs/performance/allocation.svg)

Reference: Windows x64, Ryzen 5 5600X, .NET 10.0.15 and 11.0.0, 2026-12-05;
modified worktree, five measured iterations per case. This is a warmed synthetic
workload, not a universal ranking; confidence intervals can be wide. Source
generation provides strict contracts but is not a guaranteed throughput
improvement. Repository-hosted charts update once reference assets reach the
linked branch.

YamlLib enforces configurable input, nesting, and alias limits. Typed
deserialization rejects recursive aliases, and strict generated mode rejects
missing contracts rather than silently falling back to reflection. For
untrusted input, also cap encoded bytes before decoding; see
[Limits and compatibility](#limits-and-compatibility).

[Explore the exact results, repeat runs, and methodology](https://github.com/kthe/YamlLib/blob/main/docs/performance.md),
or run the comparison yourself on Windows, Linux, or macOS.

## Get started

Install from a NuGet source that contains YamlLib:

```powershell
dotnet add package YamlLib --version 1.0.0
```

Deserialize, modify, and serialize a model:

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
compiled accessors. See the [complete quick-start example](https://github.com/kthe/YamlLib/tree/main/samples/YamlLib.QuickStart)
for document editing as well as object serialization.

## Generate contracts at compile time

The same YamlLib package includes an incremental generator as a compiler analyzer.
It is maintained in the YamlLib repository; its separate compiler DLL keeps Roslyn
dependencies out of the runtime DLL. No separate generator package is required.
The compiler requires Roslyn 4.14 or newer (.NET SDK 9.0.300+). Consuming the
package requires no PowerShell dependency and works with the standard .NET SDK
on Windows, Linux, and macOS.
Register model roots on a
partial serializer context:

```csharp
using YamlLib;

[YamlSerializable(typeof(ServiceSettings))]
internal partial class ServiceContext : YamlSerializerContext;

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

Use the context for both serialization and deserialization:

```csharp
var serializer = new YamlSerializer(new YamlSerializerOptions
{
    TypeInfoResolver = new ServiceContext(),
    RequireGeneratedTypes = true
});
var text = serializer.Serialize(new ServiceSettings { Name = "example", Port = 8080 });
var model = serializer.Deserialize<ServiceSettings>(text);
```

Strict generated mode rejects unregistered contracts rather than silently using
runtime reflection. Existing serializers without a resolver retain their current
behavior. Generated and runtime paths use the same parser, scalar resolution,
duplicate-key handling, and input/depth/alias limits.

Supported shapes include mutable parameterless classes, scalar values, arrays,
and `List<T>`/`Dictionary<TKey, TValue>`. Unsupported shapes produce the
`YAMLGEN001` compiler diagnostic. Native AOT and trimming compatibility are not
guaranteed.

The design resembles System.Text.Json source generation: root attributes,
partial serializer contexts, generated contracts, and a resolver. It does not
yet match the complete `JsonSerializerContext` API or supported model shapes:
use `new ServiceContext()` rather than generated `Default`/per-type convenience
properties. Generation shares the runtime YAML parser and resolution rules.

## Limits and compatibility

The writer produces block-style YAML. It does not preserve comments, original
formatting, tags, anchors, aliases, or complex mapping keys.

The event parser and document model default to a nesting limit of 256. Object
serialization/deserialization defaults to 64 levels. The default input limit is
16 Mi UTF-16 characters, and the document model and object deserializer default
to 1,024 aliases per stream. The event parser reports aliases without resolving
or counting them. Typed deserialization rejects recursive aliases; compatible
aliases can share an already materialized object.

Lower limits for untrusted input using `YamlSerializerOptions` or document
parse limits. Also limit encoded request or file bytes before decoding. The
.NET Standard assets use compatibility code and do not directly bind `Int128`,
`UInt128`, `Half`, `DateOnly`, or `TimeOnly`. Native AOT and trimming safety are
not guaranteed.

## Feedback

Report issues or request features at
[github.com/kthe/YamlLib/issues](https://github.com/kthe/YamlLib/issues).
