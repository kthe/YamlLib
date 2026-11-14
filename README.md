# YamlLib

A YAML parser, mutable document model, forward-only writer, object serializer, and
`Microsoft.Extensions.Configuration` provider for .NET.

YamlLib targets `netstandard2.0`, `netstandard2.1`, `net10.0`, and `net11.0`. It is being prepared
for a future public NuGet release; no package is published yet.

The `netstandard2.0` asset covers .NET Framework 4.8 and older runtimes. The
`netstandard2.1` asset is available to .NET Core 3.0+ and other compatible runtimes;
it uses the compatibility implementation. .NET 10 and 11 select optimized assets.

## Evaluate it

**Status:** preview source; NuGet packages are not published. The maintained runtime
test targets are .NET 10 (LTS) and .NET 11 (STS). .NET 8 reached end of Microsoft
support on November 10, 2026. This repository still runs a .NET 8 fallback test to
check the `netstandard2.0` asset, but does not claim .NET 8 as a supported runtime.

Start with the [capability gaps](#capability-gaps-and-trade-offs), then review the
[measured results and raw data](docs/performance/2026-11-14/report.md). To reproduce
the core checks from a clone, install the .NET 11 SDK and run:

```powershell
dotnet restore YamlLib.slnx
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net10.0
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net11.0
dotnet test tests/YamlLib.PublicApi.Tests/YamlLib.PublicApi.Tests.csproj -c Release
```

The full correctness, package, compatibility, and benchmark reproduction steps are
in the [evaluation guide](docs/performance.md) and the sections below.

## Why consider it?

- Single-pass event parser with span-based handler callbacks.
- DOM, writer, and object serialization in one package.
- YAML configuration files alongside normal JSON configuration.
- Explicit depth and input-size limits for untrusted input.
- No production dependency on another YAML library.
- Reproducible correctness, package, AOT, fuzz-smoke, and benchmark commands below.

```csharp
using YamlLib;

var serializer = new YamlSerializer();
var text = serializer.Serialize(new Settings { Name = "Example", Port = 8080 });
var settings = serializer.Deserialize<Settings>(text);

public sealed class Settings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

## Capability gaps and trade-offs

YamlLib is not a drop-in replacement for YamlDotNet. This table intentionally
emphasizes capabilities established libraries expose that YamlLib does not yet have.

| Capability | YamlLib | YamlDotNet | Status |
| --- | --- | --- | --- |
| Block/flow parsing, scalar styles, anchors, aliases, tags, directives, multi-document streams | Yes | Yes | Verified for YamlLib by the pinned YAML Test Suite command below |
| Object serialization/deserialization | Yes, fixed built-in conventions | Yes, extensively configurable | Partial |
| Custom scalar/type converters | No public converter extension API | `IYamlTypeConverter` and builder registration | Gap |
| Naming conventions | Camel case or unchanged names | Multiple built-in conventions and custom conventions | Gap |
| Custom object factories/type inspectors/node serializers | No public extension pipeline | Builder extension points | Gap |
| Tag-to-CLR type mappings | No | Builder tag mappings | Gap |
| Emit anchors, aliases, tags, and complex mapping keys | Low-level parser reads them; current writer does not emit them | Representation/event APIs can emit them | Gap |
| Preserve comments and original source formatting | No | Event APIs expose more syntax, but semantic serialization is not a full source-preserving editor | Limitation in both workflows |
| Configuration provider | Included in `YamlLib.Configuration` | Available through ecosystem packages | Different packaging |
| Native AOT/trimming | Parser and DOM smoke-tested; object serializer not claimed AOT-safe | Not evaluated by this repository | Partial/unverified |
| Ecosystem and production history | New preview | Mature and widely used | Gap |

Use YamlDotNet when its extension pipeline, tag mappings, converters, richer emitting,
or mature ecosystem are required. Use YamlLib only when its documented surface and
limitations fit the application.

## APIs

| Layer | Main API | Notes |
| --- | --- | --- |
| Events | `YamlParser.Parse` + `IYamlEventHandler` | Allocation-light callbacks over spans |
| DOM | `YamlNode`, `YamlMapping`, `YamlSequence`, `YamlScalar` | Ordered editable tree; aliases resolve to shared nodes |
| Writer | `YamlWriter` | Forward-only block-style writer |
| Objects | `YamlSerializer` | Cached metadata and compiled accessors |
| Configuration | `YamlFlattener` / `YamlLib.Configuration` | Flattens to `Section:Child:0` keys |

### Object serialization

The serializer supports classes, structs, records/constructor binding, public
properties and fields, primitives, `decimal`, enums, nullable types, `Guid`,
`DateTime(Offset)`, `DateOnly`/`TimeOnly`, `TimeSpan`, `Uri`, arrays, lists, sets,
dictionaries, common collection interfaces, `object`, and `YamlNode` members.

```csharp
var serializer = new YamlSerializer(new YamlSerializerOptions
{
    PropertyNamingPolicy = null,
    PropertyNameCaseInsensitive = true,
    MaxDepth = 64,
    MaxInputLength = 1024 * 1024,
});
```

Unknown properties and duplicate keys fail by default. Aliases preserve object
identity during deserialization. Serialization rejects cycles.

### DOM and event parsing

```csharp
var root = (YamlMapping)YamlNode.Parse(File.ReadAllText("app.yaml"))!;
root.Remove("obsolete");
((YamlSequence)root["hosts"]!).Add(new YamlScalar("example.com"));
File.WriteAllText("app.yaml", root.ToYaml());
```

The parser defaults to 256 nested levels and 16 Mi UTF-16 characters. Object
serialization defaults to 64 levels. Limit encoded bytes at the file/request boundary
as well; character limits apply after decoding.

### Configuration

```csharp
using Microsoft.Extensions.Configuration;
using YamlLib.Configuration;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddYamlFile("appsettings.yaml", optional: false, reloadOnChange: true)
    .AddEnvironmentVariables()
    .Build();
```

`AddYamlAppSettings(environmentName)` adds conventional base and environment YAML
files after matching JSON sources. Configuration input is limited to 64 levels and
4 Mi UTF-16 characters by default. The configuration dialect requires one mapping
document and rejects aliases, merge keys, complex/empty keys, and duplicate keys.

## Reproduce the checks

Run commands from the repository root. Building all target frameworks requires the
.NET 11 SDK. PowerShell scripts work with PowerShell 7 on Windows, Linux, and macOS.
Restore packages with `dotnet restore YamlLib.slnx` before running the checks.

### Unit, integration, and public API tests

```powershell
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net10.0
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net11.0
dotnet test tests/YamlLib.PublicApi.Tests/YamlLib.PublicApi.Tests.csproj -c Release
```

### .NET Standard fallback and YAML Test Suite

The .NET 8 fallback project consumes the `netstandard2.0` asset; the framework smoke
project also verifies the .NET Framework 4.8 consumer. The package itself builds
both `netstandard2.0` and `netstandard2.1` assets.

```powershell
dotnet test tests/YamlLib.FallbackTests/YamlLib.FallbackTests.csproj -c Release
dotnet build tests/YamlLib.FrameworkSmoke/YamlLib.FrameworkSmoke.csproj -c Release
```

### YAML Test Suite

```powershell
./tools/Run-YamlTestSuite.ps1
```

The script clones the pinned `yaml-test-suite` commit
`6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f`, runs every recursive `in.yaml`
case, and writes a per-case JSON report to
`artifacts/yaml-test-suite-results.local.json`. The checked-in
[latest result](artifacts/yaml-test-suite-results.json) contains 402 passes,
0 failures, and 0 unsupported parser cases. Stream markers and explicit document
marker flags are normalized because `IYamlEventHandler` exposes document events,
not those two presentation details. Writer and configuration limitations are
separate from this parser suite.

### Fuzz smoke and full fuzzing

```powershell
dotnet build fuzz/YamlLib.Fuzz/YamlLib.Fuzz.csproj -c Release
dotnet fuzz/YamlLib.Fuzz/bin/Release/net11.0/YamlLib.Fuzz.dll fuzz/seeds/mapping.yaml
```

For coverage-guided fuzzing, install `SharpFuzz.CommandLine` and AFL++ and follow
[SECURITY.md](SECURITY.md). A successful seed smoke is not a fuzz-coverage claim.

### Trimming and Native AOT

```powershell
dotnet publish tests/YamlLib.AotSmoke/YamlLib.AotSmoke.csproj -c Release -r win-x64
./tests/YamlLib.AotSmoke/bin/Release/net11.0/win-x64/publish/YamlLib.AotSmoke.exe
```

Use `linux-x64` or `osx-x64` on those platforms. This validates parser and DOM paths,
not arbitrary object serialization.

### Package validation

```powershell
dotnet build YamlLib.slnx -c Release
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
dotnet pack src/YamlLib.Configuration/YamlLib.Configuration.csproj -c Release -o artifacts/packages
dotnet list YamlLib.slnx package --vulnerable --include-transitive
```

Pack creates local `.nupkg` and `.snupkg` files with package validation enabled.
The manual **Prepare release packages** workflow performs the same preparation and
uploads artifacts for inspection. It does not publish to NuGet.

## Performance evidence

[Measured results from 14 November 2026](docs/performance/2026-11-14/report.md)
compare YamlLib with YamlDotNet 18.1.0 on shared YAML, Azure Pipelines,
Kubernetes, AppVeyor, and generated typed inputs up to 134,999,224 UTF-8 bytes.
The report shows exact input sizes and record counts, operations, runtimes,
per-operation means and allocations, iteration counts, charts, and raw CSVs.

On the 128.745 MiB typed input under .NET 10, YamlLib deserialized in 393.0 ms
with 294.13 MB allocated versus YamlDotNet at 3,006.5 ms with 1769.52 MB allocated
(BenchmarkDotNet's reported units).
Serialization was 123.7 ms versus 3,460.8 ms, respectively. Both libraries'
outputs were read by both libraries and checked against the original typed data.

These are directional BenchmarkDotNet ShortRun results from one Windows machine
(three warmups and three measured iterations per case). They establish an
advantage for the measured workloads, not a fastest-library claim across all
C# YAML implementations. [Reproduction commands, chart template, and
methodology](docs/performance.md) are available for rerunning the comparison.
## Current limitations

- The writer emits block style only.
- The DOM writer does not emit tags, anchors, aliases, or complex mapping keys.
- Comments and original formatting are not preserved.
- File writes overwrite existing files and are not atomic.
- Parsing and emitting are synchronous; async helpers only make file I/O asynchronous.
- The `netstandard2.0` and `netstandard2.1` assets do not directly bind newer scalar types such as
  `Int128`, `UInt128`, `Half`, `DateOnly`, and `TimeOnly`.

See [security guidance](SECURITY.md), [support policy](SUPPORT.md),
[compatibility/versioning](docs/compatibility.md),
[YamlDotNet migration guidance](docs/migration-from-yamldotnet.md), and the
[non-publishing release process](docs/releasing.md).
