# YamlLib

This repository contains the release-preparation snapshot of YamlLib. The
[release readiness report](artifacts/release-readiness-20261111.md) records the
measured package comparison and remaining public-release work.

A YAML 1.2 parser, writer, and serializer with an additive YAML file provider for
.NET configuration. The packages target `netstandard2.0`, `net10.0`, and `net11.0`.
The .NET Standard asset is the fallback for .NET Framework 4.8; the two modern
targets provide runtime-specific builds.

| Project | Purpose |
| --- | --- |
| `src/YamlLib` | Native YAML parser, writer, DOM, object serializer, and configuration flattener |
| `src/YamlLib.Configuration` | `Microsoft.Extensions.Configuration` YAML file provider |
| `samples/YamlLib.Demo` | Console app using the generic host, YAML options, serializer and DOM |
| `tests/YamlLib.Tests` | Unit and integration tests, including physical file reload |
| `benchmarks/YamlLib.Benchmarks` | BenchmarkDotNet parsing, writing, and configuration benchmarks |

Building all targets requires the .NET 11 SDK. The production libraries do not
reference a third-party YAML parser. The `netstandard2.0` asset uses compatibility
packages including `System.Text.Json`; modern assets use the framework libraries.
YamlDotNet, SharpYaml, and NetEscapades.Configuration.Yaml are comparison dependencies
of benchmark consumers only.

## Architecture

| Layer | Type | Notes |
| --- | --- | --- |
| Events | `YamlParser.Parse(text, ref handler)` + `IYamlEventHandler` | Single-pass recursive-descent parser over a `string`; struct handlers are specialized by the JIT, values are passed as spans, and nothing is allocated per event |
| DOM | `YamlNode`, `YamlMapping`, `YamlSequence`, `YamlScalar` | Ordered, editable tree; anchors/aliases resolve to shared nodes |
| Writer | `YamlWriter` | Forward-only block-style writer on a pooled buffer; picks plain, quoted or literal styles so output round-trips |
| Objects | `YamlSerializer` | Records events into a pooled token buffer, then binds with compiled, cached accessors |
| Configuration | `YamlFlattener` | Streams events straight into the `App:Hosts:0` configuration dictionary |

### Conformance

The repository's historical release-preparation notes report a run against
[yaml-test-suite](https://github.com/yaml/yaml-test-suite) release
`data-2022-01-17`, but the original machine-readable result is not committed.
Treat the old 308-valid/94-invalid count as unverified until the compatibility
report is regenerated. [Compatibility status](docs/compatibility.md) separates
verified unit-test evidence, known limitations, and the remaining suite work.
Errors are `YamlException` (a `FormatException`) with a 1-based `Line` and
`Column`.

Supported: block and flow collections, all scalar styles (plain, single/double quoted
with every escape, literal/folded with chomping and indentation indicators), anchors
and aliases, tags (`!`, `!!`, `!<â€¦>`, `%TAG` handles), complex/explicit keys,
multiple documents, `%YAML`/`%TAG` directives, comments, BOM, CRLF. Plain scalars
are resolved with the YAML 1.2 core schema (`null`/`~`, `true`/`false`, decimal,
`0x`/`0o` integers, floats, `.inf`/`.nan`). Nesting depth is limited (default 256 for
the parser, 64 for objects and configuration).

## General YAML

```csharp
using YamlLib;

var yaml = new YamlSerializer(); // Reuse: type metadata is cached per instance.
var text = yaml.Serialize(new Settings { Name = "Example", Port = 8080 });
var settings = yaml.Deserialize<Settings>(text);
await yaml.WriteFileAsync("settings.yaml", settings);
var loaded = await yaml.ReadFileAsync<Settings>("settings.yaml");
var many = yaml.DeserializeAll<Settings>("name: a\n---\nname: b\n");

public sealed class Settings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

The serializer supports classes, structs, records/constructor binding, public
properties and fields, primitives, `decimal`, enums (including `[Flags]`), nullable
types, `Guid`, `DateTime(Offset)`, `DateOnly`/`TimeOnly`, `TimeSpan`, `Uri`, arrays,
lists, sets, dictionaries, the common collection interfaces, `object` (untyped
`Dictionary<string, object?>`/`List<object?>`/scalars) and `YamlNode` members.
Aliases keep object identity when deserializing; cycles are rejected when serializing.

`YamlSerializerOptions` controls `PropertyNamingPolicy` (camel-case by default),
`PropertyNameCaseInsensitive`, `IgnoreUnknownProperties`, `OmitNullValues` and
`MaxDepth`. `MaxInputLength` defaults to 16 Mi UTF-16 characters.
`[YamlPropertyName("...")]` and `[YamlIgnore]` override per member.
Duplicate keys and unknown properties are errors by default. Reader/writer
overloads leave the supplied reader/writer open. Empty/null documents deserialize
to null for reference types.

### DOM and low-level APIs

```csharp
var root = (YamlMapping)YamlNode.Parse(File.ReadAllText("app.yaml"))!;
root.Remove("obsolete");
((YamlSequence)root["hosts"]!).Add(new YamlScalar("example.com"));
File.WriteAllText("app.yaml", root.ToYaml());

using var writer = new YamlWriter(Console.Out);
writer.WriteStartMapping();
writer.WritePropertyName("port");
writer.WriteNumberValue(8080);
writer.WriteEndMapping();
```

For maximum throughput implement `IYamlEventHandler` on a struct and call
`YamlParser.Parse(text, ref handler)`.

Limitations: the writer emits block style only, and the DOM writer does not emit
tags, anchors or non-scalar keys (shared alias nodes are written out in full).
Comments and formatting are not preserved; this is semantic serialization, not a
round-trip editor.

File writes overwrite existing files; they are not atomic. Async helpers perform
asynchronous file I/O but buffer the document as a string; YAML parsing/emitting
itself is synchronous. File, parsing, and cancellation errors propagate to callers.

`YamlFlattener.Flatten(TextReader)` also exposes the configuration-oriented streaming
mapping reader without requiring the configuration library.

## YAML configuration files alongside JSON

```yaml
# appsettings.yaml
App:
  Name: Example
  Port: 8080
  Hosts:
    - localhost
    - example.com
```

```csharp
using Microsoft.Extensions.Configuration;
using YamlLib.Configuration;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddYamlAppSettings("Development", optional: false)
    .AddEnvironmentVariables()
    .AddCommandLine(args)
    .Build();

Console.WriteLine(configuration["App:Hosts:0"]);
```

`AddYamlAppSettings` adds `appsettings.yaml` and optional
`appsettings.{Environment}.yaml`. It leaves JSON sources in place. When matching JSON
appsettings sources already exist, each YAML source is inserted after its JSON
counterpart, leaving environment variables and command-line sources later in the
precedence order. The base YAML file is optional by default; pass `optional: false`
to require it. Reload-on-change defaults to true.

For any file name, use `AddYamlFile` exactly as you would use `AddJsonFile` or
`AddIniFile`. Both `.yaml` and `.yml` work:

```csharp
builder.Configuration.AddYamlFile("app.config.yaml", optional: true, reloadOnChange: true);
builder.Configuration.AddYamlFile("config.local.yml", optional: true, reloadOnChange: true);
```

`AddYamlFile` appends a provider, so a later provider wins on duplicate keys. Custom
file providers and source configuration callbacks are supported. Options binding,
`IOptionsMonitor<T>`, and ASP.NET Core use the standard .NET configuration APIs.

Ensure settings are copied/published with your app:

```xml
<ItemGroup>
  <None Update="appsettings*.yaml;app.config.yaml;config.local.yml"
        CopyToOutputDirectory="PreserveNewest"
        CopyToPublishDirectory="PreserveNewest" />
</ItemGroup>
```

### Configuration dialect

- One document with a mapping root; empty/null documents are empty configuration.
- Nested maps and sequences flatten to `App:Hosts:0` keys.
- Case-insensitive keys, like other .NET configuration providers.
- Scalar text is preserved (e.g. `08080`); the .NET binder performs type conversions.
- Plain YAML nulls become null; quoted `"null"` and empty strings remain strings.
- Empty maps/sequences yield a null section marker, not a typed collection value.
- Duplicate keys (including duplicate containers) are errors.
- Empty/complex keys, keys containing `:`, merge keys (`<<`), and alias references
  are rejected. Use ordinary nested mappings for configuration. These restrictions
  do not apply to general `YamlSerializer` serialization.
- Configuration nesting is limited to 64 levels and input defaults to 4 Mi UTF-16
  characters. Configure `YamlConfigurationSource.MaxInputLength` for a lower
  application-specific bound. See [untrusted-input guidance](SECURITY.md).
- Invalid files fail explicitly with file context. Reload errors follow standard
  `FileConfigurationProvider` behavior; configure `OnLoadException` on a source if
  your application needs a custom error policy.

## Build and run

```powershell
dotnet build YamlLib.slnx -c Release
dotnet test tests\YamlLib.Tests\YamlLib.Tests.csproj -c Release
dotnet run --project samples\YamlLib.Demo -c Release
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project samples\YamlLib.Demo -c Release -- --App:Port=9000
```

Public package policy and validation details are in [compatibility](docs/compatibility.md),
[releasing](docs/releasing.md), [support](SUPPORT.md), and [security](SECURITY.md).

## Performance

Benchmark results are workload-specific, not feature-equivalence claims. The latest
independent ShortRun reports for both implementations use the same .NET 10 toolchain
and exact 30 native YAML cases. Their timing intervals overlap in all 30 cases, so
there is no defensible timing winner in that run. YamlLib allocated less in all 30
matched cases. Control drift reached 16.72%, so longer idle-machine runs are required
before publishing timing claims. Timing and allocation are reported separately; no
weighted score is used.

YamlLib1 and YamlLib2 read the same YAML fixture files from
`C:\temp77\perf`. The benchmark source is mirrored byte-for-byte; each project
uses its own native YAML adapter. Generate the fixture set once from YamlLib1:

```powershell
C:\Code\yaml_lib\tools\Generate-Shared-YamlCorpus.ps1
```

The corpus contains 15 YAML files: five workload types at each of three sizes.
Small, Medium, and Large scale the repeated records to exactly 1, 10, and 50.
Workloads are a minimal service, appsettings-style configuration, a service list,
mixed scalar/nested values, and synthetic ISA-95/B2MML production schedules. The
manifest records each file's item count, byte length, and SHA-256. YamlDotNet 18.1.0
generates the canonical fixtures once; both suites then read those same files.
The B2MML data is synthetic, not a normative conformance fixture.

The measured methods are YAML parse and write in each library and YamlDotNet.
Setup verifies that all three implementations parse and write each fixture to the
same semantic fingerprint before timing. Corpus loading, hashing, and setup are
outside measured methods. MemoryDiagnoser records allocations and GC activity.
YamlDotNet is a benchmark-only dependency; neither production library references it.

Run either project independently with the standard BenchmarkDotNet CLI. Each
project writes its own reports under its own `BenchmarkDotNet.Artifacts` folder:

```powershell
# From C:\Code\yaml_lib
dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job dry -i

# From C:\Code\yaml_lib2
dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job dry -i
```

After each completed run, its benchmark app also atomically publishes the
BenchmarkDotNet CSV to `C:\temp77\perf\results\lib1_latest.csv` or
`lib2_latest.csv`, with metadata recording the corpus and report hashes. These
are separate files, so either project can be run at any time without overwriting
the competitor's latest result.

The same commands can be started independently; both default to the shared
`C:\temp77\perf` fixtures. To compare timings fairly, run on the same machine under
similar idle conditions rather than running both timing jobs simultaneously.
`--brief` is not a BenchmarkDotNet option; use `--job dry` for a quick smoke run
or `--job short` for the 3-iteration ShortRun.

An optional PowerShell helper verifies the mirrored source and fixture hashes,
runs both BenchmarkDotNet projects sequentially, and creates paired CSV reports.
You can also run each project independently with the commands above, then compare
their latest matching BenchmarkDotNet results without rerunning either:

```powershell
.\tools\Run-And-Compare-Benchmarks.ps1
.\tools\Run-And-Compare-Benchmarks.ps1 -CompareExistingResults
```

The runner defaults to the full 60-case-per-project Dry matrix and prints a
concise summary. BenchmarkDotNet's per-iteration output is captured and omitted;
the paired CSVs contain the detailed results. Add `-ShowTable` only when you
want the full comparison table in the console. Use `-ShortRun` when you need
multi-iteration timing evidence:

```powershell
.\tools\Run-And-Compare-Benchmarks.ps1 -ShortRun
```

For independent competition, each AI should run only its own library and assess
it against the other library's latest compatible result:

```powershell
# Lib1 team
C:\Code\yaml_lib\tools\Run-Library-YamlPerfCheck.ps1 -Library Lib1

# Lib2 team
C:\Code\yaml_lib\tools\Run-Library-YamlPerfCheck.ps1 -Library Lib2
```

These commands run the selected library's full Dry matrix, suppress benchmark
progress output, and refresh `latest-assessment.md`. Add `-ShortRun` for a slower
multi-iteration assessment. The other library must already have a report with
the same job and case set; otherwise refresh it with the corresponding command.
You can omit `-Library` when running the shared script from either repository
directory; it detects the library from the current directory. The assessment
shows timing and allocation in separate side-by-side tables.

For an even faster four-case smoke check (ISA-95 Large only), add `-Quick`:

```powershell
C:\Code\yaml_lib\tools\Run-And-Compare-Benchmarks.ps1 -Quick
```

The quick mode runs four BenchmarkDotNet Dry cases per project. Dry is only a
smoke test; use `-ShortRun` or longer BenchmarkDotNet jobs for timing conclusions.
The full suite has 60 measured cases per project: five workloads, three sizes,
and parse/write for both the library and YamlDotNet.

For a fast Dry sweep across all five workloads and all 15 Small/Medium/Large
fixtures (1/10/50 items), run this command independently from each solution root:

```powershell
dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job dry -i
```

Direct `dotnet run` prints BenchmarkDotNet's detailed progress. The shared
PowerShell runner suppresses that output and is the recommended quiet workflow.

After both runs complete, compare their saved latest reports with
`C:\Code\yaml_lib\tools\Compare-Latest-YamlBenchmarks.ps1`. It produces a
human-readable assessment at `C:\temp77\perf\results\latest-assessment.md` and
paired CSVs containing 30 native YAML comparisons (parse and write for each
fixture), alongside the YamlDotNet controls. The report shows both current
Lib1-versus-Lib2 results and each library's change from its own latest comparable
archived run. InProcess Dry is a broad smoke screen, not evidence for small
performance differences.

Each completed benchmark run atomically updates its project's `lib*_latest.csv`
and archives the report plus metadata under `C:\temp77\perf\results\history`.
The assessment only uses a historical report when its corpus hash, BenchmarkDotNet
settings, and exact case set match the current run. The lower-level
`.\tools\Run-And-Compare-Benchmarks.ps1 -CompareExistingResults` command remains
available when only the paired CSVs are needed. Do not time both projects
concurrently on one machine when judging small performance differences; CPU
contention changes the measured times.
