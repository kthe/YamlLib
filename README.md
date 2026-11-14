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

BenchmarkDotNet ShortRun compared YamlLib with YamlDotNet 18.1.0. On a generated
128.745 MiB typed YAML document (.NET 10, 36,832 records), deserialization averaged
392.98 ms and 294.13 MB allocated for YamlLib, versus 3,006.46 ms and 1,769.52 MB
for YamlDotNet. Serialization averaged 123.69 ms / 294.32 MB versus 3,460.84 ms /
1,128.25 MB. The C# model includes enums, nested objects, typed dictionaries, lists,
dates, nullable fields, and numeric types. Both libraries read each other's output
and matched the source object.

This is BenchmarkDotNet 0.16.0-preview.2 ShortRun on Windows 11 / Ryzen 5 5600X:
three warmups and three measured iterations on one machine. It is directional
evidence for this workload, not a ranking of YAML libraries or a performance
guarantee. The benchmark code and command to regenerate results are in
[TESTING.md](TESTING.md); generated reports stay out of the repository.

## Verify the package

Install the .NET 11 SDK and run `./tools/Test-YamlLib.ps1`. This runs unit and public
API tests, builds all package assets, and packs both packages. Add `-Conformance` for
the pinned YAML Test Suite or `-Benchmarks` to regenerate timing reports. See
[TESTING.md](TESTING.md) for prerequisites and the checks' scope.

Licensed under MIT. See [LICENSE](LICENSE) and [security guidance](SECURITY.md).
