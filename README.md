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

[Open the performance report](docs/performance/latest.md): two embedded bar charts,
one for speed and one for allocated memory. They compare reading and writing
**768-byte, 4 KB and 256 KB mixed-type YAML**, with equivalent JSON data, across
YamlLib, YamlDotNet and System.Text.Json on .NET 10 and 11. KB means 1,024 bytes.

Run the quick comparison from this repository:

```powershell
./tools/Run-QuickPerformance.ps1
```

The runner enforces a **30-second total budget**, including build, both runtimes
and the report. Install prerequisites first: PowerShell 7, .NET 11 SDK, both
.NET 10/11 runtimes, and Python with Matplotlib. An initial dependency restore may
need a separate build. Short runs are a regression screen; close results need
longer measurements. Both runtimes disable tiered compilation for this screen.

`./tools/Write-PerformanceReport.ps1` regenerates the latest saved report without
running benchmarks. [Benchmark instructions](benchmarks/BenchmarkCharts/README.md)
cover preparation, longer runs and saved-run comparisons. Earlier large-file and
Kubernetes results remain in [the appendix](docs/performance/details.md).
Expand the exact-value tables below the charts for read/write ns/op, allocated
bytes/op and previous/current YamlLib changes. The generated manifest verifies
that the embedded images and values belong to the selected saved run; unrounded
comparison data is available in `docs/performance/run-comparison.json`.
Performance does not establish feature equivalence or a universal fastest-library
ranking.

## Verify the package

Install the .NET 11 SDK and run `./tools/Test-YamlLib.ps1`. This runs unit and public
API tests, builds all package assets, and packs both packages. Add `-Conformance` for
the pinned YAML Test Suite. Use `./tools/Run-QuickPerformance.ps1` for the default
30-second comparison; `Test-YamlLib.ps1 -Benchmarks` retains the much longer
historical benchmark matrix. See
[TESTING.md](TESTING.md) for prerequisites and the checks' scope.

Licensed under MIT. See [LICENSE](LICENSE) and [security guidance](SECURITY.md).
