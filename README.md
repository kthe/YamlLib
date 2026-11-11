# YamlForge

A YAML parser, mutable document model, forward-only writer, object serializer, and
`Microsoft.Extensions.Configuration` provider for .NET.

YamlForge targets `netstandard2.0`, `net10.0`, and `net11.0`. It is being prepared
for a future public NuGet release; no package is published yet.

## Package family

| Package | Purpose | Dependencies |
| --- | --- | --- |
| `YamlForge` | Parser, mutable DOM, writer, object serializer, and flattener | No dependency on another YAML library |
| `YamlForge.Configuration` | Optional `Microsoft.Extensions.Configuration` file provider | `YamlForge` and Microsoft configuration abstractions |

Keeping configuration integration separate avoids adding ASP.NET Core configuration
dependencies to applications that only need YAML processing.

After the first NuGet publication, the intended installation commands are:

```powershell
dotnet add package YamlForge
dotnet add package YamlForge.Configuration
```

These commands will not succeed until the package owner completes the first release.

## Why consider it?

- Single-pass event parser with span-based handler callbacks.
- DOM, writer, and object serialization in one package.
- YAML configuration files alongside normal JSON configuration.
- Explicit depth and input-size limits for untrusted input.
- No production dependency on another YAML library.
- Reproducible correctness, package, AOT, fuzz-smoke, and benchmark commands below.

```csharp
using YamlForge;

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

YamlForge is not a drop-in replacement for YamlDotNet. This table intentionally
emphasizes capabilities established libraries expose that YamlForge does not yet have.

| Capability | YamlForge | YamlDotNet | Status |
| --- | --- | --- | --- |
| Block/flow parsing, scalar styles, anchors, aliases, tags, directives, multi-document streams | Yes | Yes | Verified for YamlForge by the pinned YAML Test Suite command below |
| Object serialization/deserialization | Yes, fixed built-in conventions | Yes, extensively configurable | Partial |
| Custom scalar/type converters | No public converter extension API | `IYamlTypeConverter` and builder registration | Gap |
| Naming conventions | Camel case or unchanged names | Multiple built-in conventions and custom conventions | Gap |
| Custom object factories/type inspectors/node serializers | No public extension pipeline | Builder extension points | Gap |
| Tag-to-CLR type mappings | No | Builder tag mappings | Gap |
| Emit anchors, aliases, tags, and complex mapping keys | Low-level parser reads them; current writer does not emit them | Representation/event APIs can emit them | Gap |
| Preserve comments and original source formatting | No | Event APIs expose more syntax, but semantic serialization is not a full source-preserving editor | Limitation in both workflows |
| Configuration provider | Included in `YamlForge.Configuration` | Available through ecosystem packages | Different packaging |
| Native AOT/trimming | Parser and DOM smoke-tested; object serializer not claimed AOT-safe | Not evaluated by this repository | Partial/unverified |
| Ecosystem and production history | New preview | Mature and widely used | Gap |

Use YamlDotNet when its extension pipeline, tag mappings, converters, richer emitting,
or mature ecosystem are required. Use YamlForge only when its documented surface and
limitations fit the application.

## APIs

| Layer | Main API | Notes |
| --- | --- | --- |
| Events | `YamlParser.Parse` + `IYamlEventHandler` | Allocation-light callbacks over spans |
| DOM | `YamlNode`, `YamlMapping`, `YamlSequence`, `YamlScalar` | Ordered editable tree; aliases resolve to shared nodes |
| Writer | `YamlWriter` | Forward-only block-style writer |
| Objects | `YamlSerializer` | Cached metadata and compiled accessors |
| Configuration | `YamlFlattener` / `YamlForge.Configuration` | Flattens to `Section:Child:0` keys |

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
using YamlForge.Configuration;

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

### Unit, integration, and public API tests

```powershell
dotnet test tests/YamlForge.Tests/YamlForge.Tests.csproj -c Release -f net10.0
dotnet test tests/YamlForge.Tests/YamlForge.Tests.csproj -c Release -f net11.0
dotnet test tests/YamlForge.PublicApi.Tests/YamlForge.PublicApi.Tests.csproj -c Release
```

### YAML Test Suite

```powershell
./tools/Run-YamlTestSuite.ps1
```

The script clones the pinned `yaml-test-suite` commit
`6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f`, runs every recursive `in.yaml`
case, and writes a per-case JSON report to
`artifacts/yaml-test-suite-results.local.json`. CI runs the same command and uploads
the report as the `yaml-test-suite-results` workflow artifact and publishes the
pass/fail/unsupported counts in the workflow summary. Results are generated rather
than committed so they always correspond to the tested revision. Stream markers
and explicit document marker flags are normalized because
`IYamlEventHandler` exposes document events, not those two presentation details.
Writer and configuration limitations are separate from this parser suite.

### Fuzz smoke and full fuzzing

```powershell
dotnet build fuzz/YamlForge.Fuzz/YamlForge.Fuzz.csproj -c Release
dotnet fuzz/YamlForge.Fuzz/bin/Release/net11.0/YamlForge.Fuzz.dll fuzz/seeds/mapping.yaml
```

For coverage-guided fuzzing, install `SharpFuzz.CommandLine` and AFL++ and follow
[SECURITY.md](SECURITY.md). A successful seed smoke is not a fuzz-coverage claim.

### Trimming and Native AOT

```powershell
dotnet publish tests/YamlForge.AotSmoke/YamlForge.AotSmoke.csproj -c Release -r win-x64
./tests/YamlForge.AotSmoke/bin/Release/net11.0/win-x64/publish/YamlForge.AotSmoke.exe
```

Use `linux-x64` or `osx-x64` on those platforms. This validates parser and DOM paths,
not arbitrary object serialization.

### Package validation

```powershell
dotnet build YamlForge.slnx -c Release
dotnet pack src/YamlForge/YamlForge.csproj -c Release -o artifacts/packages
dotnet pack src/YamlForge.Configuration/YamlForge.Configuration.csproj -c Release -o artifacts/packages
dotnet list YamlForge.slnx package --vulnerable --include-transitive
```

Pack creates local `.nupkg` and `.snupkg` files with package validation enabled.
The manual **Prepare release packages** workflow performs the same preparation and
uploads artifacts for inspection. It does not publish to NuGet.

## Reproducible YamlForge vs YamlDotNet benchmarks

The benchmark project references YamlDotNet only as a comparison dependency. Both
libraries parse the same YAML text and write an already-parsed document. Setup checks
semantic fingerprints before timing. Parsing and writing are reported separately,
and BenchmarkDotNet reports time and allocation separately.

| Complexity | Scenarios | Small | Medium | Large |
| --- | --- | ---: | ---: | ---: |
| Simple/common | Minimal API, appsettings | 1 repeated item | 10 items | 50 items |
| Complex/nested | Services, mixed typed values, synthetic ISA-95/B2MML | 1 repeated item | 10 items | 50 items |

This produces 15 fixtures and 60 measured cases: YamlForge and YamlDotNet, parse and
write, across five scenarios and three sizes. Fixtures are deterministically generated
into ignored repository-local artifacts and verified by byte length and SHA-256.

Fast functional smoke:

```powershell
./tools/Run-Public-Benchmarks.ps1 -Job Dry
```

Timing evidence:

```powershell
./tools/Run-Public-Benchmarks.ps1 -Job Short
```

Reports are written under `artifacts/public-benchmarks/results`. Dry results prove
only that the full matrix runs; never use Dry timings as performance evidence.
ShortRun is useful directional evidence, but stable public claims should use a quiet
machine and a longer BenchmarkDotNet job. Do not publish a single aggregate score.

CI builds the benchmark project but intentionally does not run noisy timing jobs.

## Current limitations

- The writer emits block style only.
- The DOM writer does not emit tags, anchors, aliases, or complex mapping keys.
- Comments and original formatting are not preserved.
- File writes overwrite existing files and are not atomic.
- Parsing and emitting are synchronous; async helpers only make file I/O asynchronous.
- The `netstandard2.0` asset does not directly bind newer scalar types such as
  `Int128`, `UInt128`, `Half`, `DateOnly`, and `TimeOnly`.

See [security guidance](SECURITY.md), [support policy](SUPPORT.md),
[compatibility/versioning](docs/compatibility.md),
[YamlDotNet migration guidance](docs/migration-from-yamldotnet.md), and the
[non-publishing release process](docs/releasing.md).

Contributions follow [CONTRIBUTING.md](CONTRIBUTING.md) and the
[Code of Conduct](CODE_OF_CONDUCT.md). Release history is maintained in
[CHANGELOG.md](CHANGELOG.md). The source is licensed under the [MIT License](LICENSE).
