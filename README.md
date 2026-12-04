# YamlLib

YamlLib is a .NET library for reading YAML into C# objects, editing YAML documents,
and writing YAML. Use the serializer for C# models, the document model for editing,
or the event parser for direct access to YAML syntax.

[![Build and tests](https://github.com/kthe/1003-yaml/actions/workflows/ci.yml/badge.svg)](https://github.com/kthe/1003-yaml/actions/workflows/ci.yml)
[![Benchmark report](https://github.com/kthe/1003-yaml/actions/workflows/benchmark-report.yml/badge.svg)](https://github.com/kthe/1003-yaml/actions/workflows/benchmark-report.yml)

YamlLib targets **.NET Standard 2.0 and 2.1, .NET 10, and .NET 11**.

## Start with a fresh clone

Install the **.NET 11 SDK**. The quick start runs on Windows, Linux, and macOS.

```sh
git clone https://github.com/kthe/1003-yaml.git
cd 1003-yaml
dotnet run --project samples/YamlLib.QuickStart -c Release
```

The [demo](samples/YamlLib.QuickStart/Program.cs) reads YAML into a C# object, serializes it back to YAML, and edits the resulting document.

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

Reuse the serializer for repeated operations so it can cache type metadata. Object keys use camel case by default.

For documents without a fixed C# model, use `YamlNode.Parse` and work with `YamlMapping`, `YamlSequence`, and `YamlScalar`. Write the edited document with `ToYaml()`. For parser events, use `YamlParser.Parse` with an `IYamlEventHandler`.

## Run the performance comparison

Compare **YamlLib, YamlDotNet, and System.Text.Json** on your own machine. The benchmark reads and writes the same mixed records at three sizes: 768 bytes, 4 KiB, and 256 KiB of YAML, with equivalent JSON input.

From the repository root, with **PowerShell 7** and the **.NET 11 SDK**:

```sh
pwsh -File tools/Run-QuickPerformance.ps1
```

Open `artifacts/quick-performance/report.html` in your browser. The report explains the workload and method and shows measured read/write times, managed allocations, and the exact values. Install the .NET 10 runtime to include both .NET versions. The quick run targets around 30 seconds with cached dependencies.

- [Reference charts and benchmark method](docs/performance.md)
- [GitHub Actions runs and HTML downloads for Windows, Linux, and macOS](https://github.com/kthe/1003-yaml/actions/workflows/benchmark-report.yml)
- [Broader YAML document allocation results](artifacts/performance-20261203.csv)

## Build the local NuGet package

From the repository root:

```sh
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
```

The command writes `YamlLib.1.0.0.nupkg` to `artifacts/packages`. Add that directory
as a local NuGet source and keep your regular NuGet source for dependencies. The
[package README](src/YamlLib/README.md) has the package reference and API notes.

## Know the limits

- The document writer emits block style and rewrites formatting. Comments, tags, anchors, aliases, and complex mapping keys are outside its output support.
- The parser and serializer enforce input and nesting limits. The document model and object deserializer also bound alias use. Use lower limits for untrusted input and cap the encoded byte size before decoding.
- Evaluate runtime object serialization before using it with aggressive trimming or Native AOT.

For YAML app settings, use the companion
[`YamlLib.Configuration`](https://github.com/kthe/YamlLib.Configuration) package.

[Changelog](CHANGELOG.md) · [MIT license](LICENSE) · [Report an issue](https://github.com/kthe/1003-yaml/issues)
