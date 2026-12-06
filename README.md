# YamlLib

YamlLib is a .NET library for parsing YAML, reading and writing C# objects, and
editing YAML documents. Use the serializer for C# models, the document model for
editing, or the event parser to process YAML without building a document tree.

[![Build and tests](https://github.com/kthe/YamlLib/actions/workflows/ci.yml/badge.svg)](https://github.com/kthe/YamlLib/actions/workflows/ci.yml)
[![Benchmark report](https://github.com/kthe/YamlLib/actions/workflows/benchmark-report.yml/badge.svg)](https://github.com/kthe/YamlLib/actions/workflows/benchmark-report.yml)

YamlLib targets **.NET Standard 2.0 and 2.1, .NET 10, and .NET 11**.

## Fast YAML with resource limits

YamlLib combines typed serialization and document editing with configurable
input, depth, and alias limits. Typed deserialization rejects recursive
aliases, and strict generated mode rejects missing contracts instead of silently
falling back to reflection. Limits are not a substitute for application-level
request size limits; see [Know the limits](#know-the-limits).

The charts compare YamlLib, YamlDotNet, and System.Text.Json across runtime and
generated paths, input sizes, and .NET versions. Longer speed bars are better;
shorter allocation bars are better. Each case uses YamlDotNet on .NET 10 as its
reference. YAML and JSON contain the same model values but are different formats
and do different work.

![Read and write speed with measured time per operation](docs/performance/speed.svg)

![Read and write memory with allocated bytes per operation](docs/performance/allocation.svg)

Reference: Windows x64, Ryzen 5 5600X, .NET 10.0.15 and 11.0.0, 2026-12-05;
modified worktree, five measured iterations per case. Confidence intervals
can be wide. [See the exact results, repeat runs, and methodology](docs/performance.md)
and [run the comparison yourself](#run-the-performance-comparison).

## Start with a fresh clone

Install the **.NET 11 SDK**. The quick start runs on Windows, Linux, and macOS.

```sh
git clone https://github.com/kthe/YamlLib.git
cd YamlLib
dotnet run --project samples/YamlLib.QuickStart -c Release
```

The [demo](samples/YamlLib.QuickStart/Program.cs) reads YAML into a C# object, serializes it back to YAML, and edits the resulting document.

## Install a published package

After `YamlLib` is published to your NuGet source, add it to your project:

```sh
dotnet add package YamlLib
```

To build a local package before publication, see [Build the local NuGet package](#build-the-local-nuget-package).

## Read and write C# objects

```csharp
using YamlLib;

var serializer = new YamlSerializer();
var yaml = serializer.Serialize(new ServiceSettings
{
    Name = "Orders API",
    Port = 8080
});

var settings = serializer.Deserialize<ServiceSettings>(yaml);
Console.WriteLine(settings?.Port); // 8080

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

Reuse the serializer for repeated operations so it can cache type metadata and
compiled accessors. Object keys use camel case by default; configure naming,
unknown-property handling, null omission, and input limits with
`YamlSerializerOptions`.

For documents without a fixed C# model, use `YamlNode.Parse` and work with `YamlMapping`, `YamlSequence`, and `YamlScalar`. Write the edited document with `ToYaml()`. For parser events, use `YamlParser.Parse` with an `IYamlEventHandler`.

## Source-generated serialization

For models known at compile time, declare a context to generate contracts and
typed writers instead of discovering members and compiling accessors at runtime:

```csharp
using YamlLib;

var serializer = new YamlSerializer(new YamlSerializerOptions
{
    TypeInfoResolver = new ServiceContext(),
    RequireGeneratedTypes = true
});

var yaml = serializer.Serialize(new ServiceSettings { Name = "Orders API", Port = 8080 });
var settings = serializer.Deserialize<ServiceSettings>(yaml);

[YamlSerializable(typeof(ServiceSettings))]
internal partial class ServiceContext : YamlSerializerContext;

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

The generator lives in this repository and ships **inside the same YamlLib NuGet
package**, not as a separately installed library. Its compiler DLL is an analyzer
asset, isolated from the runtime DLL so applications do not load Roslyn compiler
dependencies. It requires Roslyn 4.14 or newer (.NET SDK 9.0.300+).
Consuming the package requires no PowerShell dependency and works with the
standard .NET SDK on Windows, Linux, and macOS.
When referencing the library project
instead of the package, also reference `YamlLib.SourceGeneration` as an analyzer,
as shown in the [size benchmark project](benchmarks/YamlLib.SizeBenchmarks/YamlLib.SizeBenchmarks.csproj).
`RequireGeneratedTypes` rejects missing contracts rather than silently using
reflection. Omit the resolver to keep the existing runtime serialization path.

Generation supports mutable classes with a parameterless constructor, scalar
values, arrays, and `List<T>`/`Dictionary<TKey, TValue>` collections. Unsupported
shapes produce the `YAMLGEN001` compiler diagnostic. This is not a promise of
Native AOT or trimming compatibility.

### Comparison with System.Text.Json

The architecture is similar: attributes register model roots on a partial
serializer context, a compiler analyzer generates contracts, and a resolver
selects those contracts. Both YAML read and write paths use the generated
metadata; generation does not introduce a different parser or bypass safety
limits.

This is not complete `JsonSerializerContext` API or feature parity. YamlLib
currently uses `new ServiceContext()` with `TypeInfoResolver`, rather than
generated `Default` and per-model convenience properties. Its supported model
shapes are narrower, and unsupported shapes produce a compiler diagnostic instead
of an implicit reflection fallback in strict mode.

Source generation is not currently presented as a steady-state throughput
optimization. It replaces reflection and expression compilation for cached
contracts, while both modes continue through the same warmed YAML parser,
materializer, writer, and safety pipeline. See the
[performance methodology](docs/performance.md#interpreting-source-generation)
before comparing runtime/generated timings.

## Run the performance comparison

Compare **YamlLib runtime, YamlLib source-generated, YamlDotNet, System.Text.Json
runtime, and System.Text.Json source-generated**
on your own machine. The benchmark reads and writes the same mixed records at
three sizes: 768 bytes, 4 KiB, and 256 KiB of YAML, with equivalent JSON input.

From the repository root, with **PowerShell 7** and the **.NET 11 SDK**:

```sh
pwsh -File tools/Run-QuickPerformance.ps1
```

Open `artifacts/quick-performance/report.html` in your browser. The report
explains the workload and method and shows measured read/write times, managed
allocations, and the exact values. The quick run measures .NET 11 by default;
use `-Runtime 10,11` to compare both supported runtimes. It targets around 30
seconds per runtime with cached dependencies.

- [Reference charts and benchmark method](docs/performance.md)
- [GitHub Actions runs and HTML downloads for Windows, Linux, and macOS](https://github.com/kthe/YamlLib/actions/workflows/benchmark-report.yml)
- [Broader YAML document allocation results](artifacts/performance-20261203.csv)

## Build the local NuGet package

From the repository root:

```sh
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
```

The command writes `YamlLib.1.0.0.nupkg` to `artifacts/packages`. Add that directory
as a local NuGet source and keep your regular NuGet source for dependencies. The
[package README](src/YamlLib/README.md) has the package reference and API notes.

## Contributing and code quality

[AGENTS.md](AGENTS.md) describes repository safety, compatibility, documentation,
formatting, and verification requirements for AI-assisted contributions.

```sh
dotnet build YamlLib.slnx -c Release
pwsh -File tools/Format-YamlLib.ps1
dotnet run --project tools/YamlLib.CodeQuality -c Release -- .
dotnet test YamlLib.slnx -c Release
```

The audit includes private/internal methods and inactive .NET Standard branches;
the compiler alone only enforces public documentation. It also checks the
800-line file limit, branch-comment presence, named return values, argument
layout, and separate statements/mutations in maintained library and generator
source. Comment quality and semantic grouping still require review.
CI and `tools/Test-YamlLib.ps1` also verify formatting separately for every
target framework.

## Know the limits

- The document writer emits block style and rewrites formatting. Comments, tags, anchors, aliases, and complex mapping keys are outside its output support.
- The parser and serializer enforce input and nesting limits. The document model and object deserializer also bound alias use. Use lower limits for untrusted input and cap the encoded byte size before decoding.
- Evaluate runtime object serialization before using it with aggressive trimming or Native AOT.

For YAML app settings, use the companion
[`YamlLib.Configuration`](https://github.com/kthe/YamlLib.Configuration) package.

[Changelog](CHANGELOG.md) · [MIT license](LICENSE) · [Report an issue](https://github.com/kthe/YamlLib/issues)
