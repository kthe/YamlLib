# YamlLib local package readiness — 11 November 2026

> Historical measurement snapshot for preview.4. For current release policy,
> limits, and verified gaps, see `docs/compatibility.md`, `docs/releasing.md`,
> `SECURITY.md`, and `SUPPORT.md`.

## Scope

This repository contains a release-preparation snapshot. The competition
repositories `C:\Code\yaml_lib` and `C:\Code\yaml_lib2` were not changed by
this packaging work. The two local NuGet packages are `YamlLib` and
`YamlLib.Configuration`, both version `0.1.0-preview.4`, under
[`local-nuget-feed`](./local-nuget-feed/). They have not been published.

The configuration package adds YAML files to `Microsoft.Extensions.Configuration`.
`AddYamlFile("app.config.yaml")` and `AddYamlFile("config.local.yml")` accept
arbitrary paths. `AddYamlAppSettings(environmentName)` adds conventional YAML
sources after their matching JSON sources, while retaining JSON and the relative
priority of later providers such as environment variables and command-line
arguments. See the [configuration package README](../src/YamlLib.Configuration/README.md)
and [ASP.NET Core 11 consumer](../consumers/YamlLib.Consumer.Web11/Program.cs).

## Targeting and checked consumers

| Consumer | Selected package asset | Verification |
| --- | --- | --- |
| .NET Framework 4.8 | `netstandard2.0` | Console smoke with both custom file names, typed and configuration benchmarks on installed 4.8.1 runtime |
| .NET 8 | `netstandard2.0` | 170 packaged tests and console smoke with both custom file names; compatibility check only |
| .NET 10 | `net10.0` | 170 source tests, console smoke with both custom file names, typed and configuration benchmarks |
| .NET 11 | `net11.0` | 170 source tests, console and ASP.NET Core smoke with both custom file names, typed and configuration benchmarks |

There are no `netstandard1.x` targets. The `netstandard2.0` asset covers .NET
Framework 4.8 without multiplying old API targets. Microsoft recommends .NET
Standard 2.0 for broad library compatibility in its [.NET Standard guidance](https://learn.microsoft.com/en-us/dotnet/standard/net-standard?tabs=net-standard-1-0).
As of this date, [.NET 11 is STS and .NET 10 is LTS](https://devblogs.microsoft.com/dotnet/announcing-dotnet-11/);
.NET 8 and 9 have reached end of support. The .NET 8 run establishes fallback
compatibility, not a support commitment.

The separate [package consumer solution](../consumers/YamlLib.PackageConsumers.slnx)
references the local `.nupkg` files rather than the library projects. Local .NET
11.0.100 SDK and 8/10/11 runtimes are under `C:\temp77\dotnet11`. No system-wide
.NET 11 installation or restart was needed for these checks.

The [benchmark runner](../consumers/Run-PackageBenchmarks.ps1) can regenerate the
typed, configuration, or complete comparison after a system .NET 11 install. It
serializes benchmark jobs with the shared lock and rejects missing or incomplete
CSV reports.

## Performance evidence

All numbers below come from packaged `0.1.0-preview.4` assets and
BenchmarkDotNet `0.16.0-preview.2` with two warmup and five measured iterations
on one Ryzen 5 5600X / Windows 11 machine. The jobs ran sequentially under the
shared benchmark lock. Reported allocations are managed bytes per operation.
See the [typed CSV](./package-typed-preview4-20261111/results/TypedPackageBenchmarks-report.csv),
[configuration CSV](./package-config-measured-20261111/results/ConfigurationPackageBenchmarks-report.csv),
and the corresponding [typed](./package-typed-preview4-20261111/package-typed-performance.png)
and [configuration](./package-config-measured-20261111/package-config-performance.png)
charts.

### Small typed object

The benchmark uses one nested settings model with a string array. Deserializers
receive the same YAML string; serializers receive the same CLR values. Setup
checks the values returned by each serializer. `System.Text.Json` reads and
writes JSON, so it is a cross-format reference, not a YAML competitor.

| .NET 11 operation | YamlLib | YamlDotNet 18.1.0 | SharpYaml 3.15.0 | System.Text.Json 10.0.13 (JSON) |
| --- | ---: | ---: | ---: | ---: |
| Deserialize time | 0.942 µs | 13.184 µs | 20.715 µs | 0.540 µs |
| Deserialize allocation | 672 B | 19,049 B | 13,410 B | 896 B |
| Serialize time | 0.354 µs | 13.142 µs | 15.009 µs | 0.310 µs |
| Serialize allocation | 664 B | 19,107 B | 5,337 B | 576 B |

On this one shape, YamlLib's .NET 11 typed YAML deserialization was about 14×
faster and allocated about 28× less than the YamlDotNet setup; serialization
was about 37× faster and allocated about 29× less. The alternatives' configuration
and feature sets differ. These numbers do not establish performance across all
YAML workloads or full feature equivalence.

YamlLib's measured .NET 10 versus .NET 11 times were 0.985 versus 0.942 µs for
deserialization and 0.358 versus 0.354 µs for serialization, with equal
allocations. This small difference is not a reliable general .NET 11 speed claim.

### File configuration build

Both providers build a `ConfigurationRoot` from the same 4,439-byte YAML file,
using a physical file provider and no reload watcher. Setup compares all leaf
keys and values after normalizing Boolean spelling. File-system cache effects
are part of this end-to-end build benchmark.

| Runtime | YamlLib.Configuration | NetEscapades.Configuration.Yaml 3.1.0 | YamlLib allocation | NetEscapades allocation |
| --- | ---: | ---: | ---: | ---: |
| .NET Framework 4.8 | 237.3 µs | 836.9 µs | 82.99 KiB | 406.71 KiB |
| .NET 10 | 143.0 µs | 440.4 µs | 79.10 KiB | 360.10 KiB |
| .NET 11 | 143.7 µs | 423.7 µs | 79.10 KiB | 360.09 KiB |

This use case is about 3× faster with about 4.5× less allocation on the modern
runtimes. The .NET 10 and 11 YamlLib configuration times are effectively the
same in this run.

## Coverage and publication limits

- The original run notes reported 308 valid and 94 invalid YAML Test Suite cases,
  but did not retain case IDs or a machine-readable result. The current repository
  therefore treats those aggregate counts as unverified historical evidence.
- The writer does not emit tags, anchors, or non-scalar keys; it does not preserve
  comments or source formatting. The configuration provider intentionally accepts
  a narrower one-document, mapping-root dialect and rejects aliases and merge
  keys. These constraints are documented in the package READMEs.
- The `netstandard2.0` asset does not directly expose newer scalar types such as
  `Int128`, `Half`, `DateOnly`, and `TimeOnly` as native typed conversions.
- Later readiness work added author/license/repository metadata, Source Link,
  symbols, cross-platform CI, an API snapshot gate, parser/DOM Native AOT smoke,
  and release provenance scaffolding. Package signing credentials and per-case
  YAML Test Suite results remain external publication blockers. NuGet's
  [package-authoring guidance](https://learn.microsoft.com/en-us/nuget/create-packages/package-authoring-best-practices)
  covers the publication metadata.
