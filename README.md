# YamlLib

YamlLib is a YAML parser, document model, writer, object serializer, and
`Microsoft.Extensions.Configuration` provider for .NET.

**Status:** preview; NuGet packages are not published.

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

The library provides event parsing, an editable YAML DOM, a forward writer, typed
serialization, and a YAML configuration provider. It has explicit depth and input
limits and no production YAML dependency.

YamlLib is not a drop-in replacement for YamlDotNet. Its serializer has fewer
extension points; its writer does not emit anchors, aliases, tags, or comments.
Review those limits before adopting it.

## Targets

Package assets: `netstandard2.0`, `netstandard2.1`, `net10.0`, `net11.0`.
Actively tested runtimes: .NET 10 and .NET 11. .NET 8 is out of Microsoft support;
its remaining test checks the older `netstandard2.0` fallback only. See
[runtime support](SUPPORT.md).

## Verify and benchmark

Install the .NET 11 SDK, then run `./tools/Test-YamlLib.ps1`. Add `-Conformance`
to run the pinned YAML Test Suite or `-Benchmarks` to reproduce performance runs.
All generated reports stay under ignored `artifacts/`. See [TESTING.md](TESTING.md)
for commands, requirements, and what each check proves.

Licensed under MIT. See [LICENSE](LICENSE).
