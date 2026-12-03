# YamlLib

YamlLib is a YAML parser, editable document model, writer, object serializer, and
`Microsoft.Extensions.Configuration` provider for .NET.

> **Preview:** NuGet packages are not published yet. Treat this repository as an
> evaluation preview; the public API and package version may change before release.

## Why evaluate YamlLib?

- One library for YAML parsing, DOM editing, writing, typed objects, and .NET configuration.
- Streaming event callbacks plus a tree API when the application needs one.
- Input size and nesting limits for applications that accept untrusted YAML.
- No production dependency on another YAML implementation.
- .NET Standard compatibility assets and optimized .NET 10/11 assets.

YamlLib is a smaller, less extensible surface than YamlDotNet. Its serializer does
not provide a custom converter or type-inspection pipeline. Its writer does not
emit anchors, aliases, tags, or comments. Check [known limits](docs/compatibility.md)
against your YAML before choosing it.

## Quick start

```csharp
using YamlLib;

var serializer = new YamlSerializer();
var yaml = serializer.Serialize(new Settings { Name = "Example", Port = 8080 });
var settings = serializer.Deserialize<Settings>(yaml);

public sealed class Settings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
```

## Runtime support

| Package asset/runtime | What we verify |
| --- | --- |
| `netstandard2.0` | Builds; supports .NET Framework 4.8 and compatible runtimes |
| `netstandard2.1` | Builds; compatibility asset for runtimes implementing Standard 2.1 |
| .NET 10 | Unit tests and CI on Windows, Linux, and macOS |
| .NET 11 | Unit tests, public API check, and CI on Windows, Linux, and macOS |
| .NET 8 | Ended Microsoft support Nov 10, 2026; legacy fallback check only |

See [runtime support](SUPPORT.md) for what these checks do and do not promise.

## Performance evidence

[Open the performance overview and combined bar chart](docs/performance/latest.md).
It shows speed and allocated bytes together, names each input, and includes .NET
10 and 11 wherever measurements exist. YamlDotNet on .NET 10 is the fixed index
100; bar labels show times faster/slower and allocated-byte percentages. Exact
times and byte counts are in an expandable table immediately below the graph.

The saved measurements favor YamlLib over the YamlDotNet setup on the tested YAML
workloads. JSON is faster on some configuration reads and allocates less on one
of the typed write cases. These are short measurements from one machine, with
uncertainty stated in the report. They do not establish feature equivalence or a
universal fastest-library ranking.

[Exact measurements, source evidence and run comparisons](docs/performance/details.md)
are separate from the reader overview. Regenerating the report with
`./tools/Write-PerformanceReport.ps1` does not rerun benchmarks.

## Verify the package

Install the .NET 11 SDK and run `./tools/Test-YamlLib.ps1`. This runs unit and public
API tests, builds all package assets, and packs both packages. Add `-Conformance` for
the pinned YAML Test Suite or `-Benchmarks` to regenerate timing reports. See
[TESTING.md](TESTING.md) for prerequisites and the checks' scope.

Licensed under MIT. See [LICENSE](LICENSE) and [security guidance](SECURITY.md).
