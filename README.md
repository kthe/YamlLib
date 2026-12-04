# YamlLib

YamlLib reads, edits, and writes YAML in .NET. It includes object serialization and
an optional provider for `Microsoft.Extensions.Configuration`.

```powershell
dotnet add package YamlLib
dotnet add package YamlLib.Configuration
```

Available for .NET Standard 2.0/2.1, .NET 10, and .NET 11.

## Feedback

Report bugs or request features on
[GitHub Issues](https://github.com/kthe/1003-yaml/issues).

## Quick start

```csharp
using YamlLib;

var serializer = new YamlSerializer();
var yaml = serializer.Serialize(new Settings
{
    Name = "Example",
    Port = 8080,
    Tags = ["api", "production"]
});

Settings? settings = serializer.Deserialize<Settings>(yaml);

public sealed class Settings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
    public string[] Tags { get; set; } = [];
}
```

## Use with Microsoft.Extensions.Configuration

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

`AddYamlAppSettings(environmentName)` adds conventional YAML appsettings files
alongside matching JSON sources.

## Choose the API you need

| Layer | Main API |
| --- | --- |
| Events | `YamlParser.Parse` and `IYamlEventHandler` |
| DOM | `YamlNode`, `YamlMapping`, `YamlSequence`, `YamlScalar` |
| Writer | `YamlWriter` |
| Objects | `YamlSerializer` |
| Configuration | `YamlFlattener` and `YamlLib.Configuration` |

Use `YamlSerializer` for normal C# models. It supports classes, structs, records,
public fields and properties, nullable values, collections, dictionaries, and
common .NET scalar types. Reuse the serializer so repeated operations can use its
cached type information.

## Edit YAML documents

```csharp
var root = (YamlMapping)YamlNode.Parse(
    File.ReadAllText("app.yaml"))!;

root.Remove("obsolete");
((YamlSequence)root["hosts"]!).Add(new YamlScalar("example.com"));
File.WriteAllText("app.yaml", root.ToYaml());
```

## Handle untrusted input

YamlLib enforces bounded parsing:

- 256 levels by default for direct parsing
- 64 levels by default for object serialization
- 16 Mi UTF-16 characters by default for YAML text
- 1,024 aliases by default
- controlled rejection of cyclic object and node graphs
- no YAML tag can select or instantiate a CLR type

Use lower `YamlSerializerOptions` or `YamlNode.Parse` limits when an application
accepts untrusted YAML. Also limit the encoded file or request size before decoding.

## Performance

On the current deterministic BenchmarkDotNet comparison, YamlLib allocated less in
all 30 matched parse/write cases against YamlDotNet. Allocation was 81.7%–94.7%
lower.

| Workload | YamlLib | YamlDotNet | Reduction |
| --- | ---: | ---: | ---: |
| Parse `Minimal` / Small | 960 B | 14,256 B | 93.3% |
| Write `Minimal` / Small | 200 B | 3,736 B | 94.6% |
| Parse `AppSettings` / Medium | 8.0 KB | 76.0 KB | 89.5% |
| Write `AppSettings` / Medium | 2.8 KB | 23.2 KB | 88.0% |
| Parse `ISA95-B2MML` / Large | 0.73 MiB | 8.0 MiB | 90.9% |
| Write `ISA95-B2MML` / Large | 0.47 MiB | 2.6 MiB | 81.7% |

The [complete allocation data](artifacts/performance-20261203.csv) is checked in.

A separate [read/write timing and allocation report](docs/performance.md) shows relative
speed bars with the measured time for each operation. It uses a saved Dec 3, 2026
preview run from an earlier source commit; those figures are historical and do not
describe the current package.
Reproduce the local benchmark matrix with:

```powershell
./tools/Run-Public-Benchmarks.ps1 -Job Short
```

Timing and memory use are separate measurements. The included `ShortRun` command
reproduces the benchmark data; `Dry` only checks that the benchmark matrix runs.

## Know the limits

- The writer emits block style.
- Editing and writing a DOM does not preserve comments or original formatting.
- Tags, anchors, aliases, and complex mapping keys are read but not written by the
  DOM writer.
- Runtime object serialization is not advertised as compatible with Native AOT or
  aggressive trimming.

If your application depends on custom YAML converters, tag-to-CLR type mappings,
or preservation of the original YAML file, evaluate those requirements before
replacing your current library.
