# Performance evidence

The [14 November 2026 measured run](performance/2026-11-14/report.md) compares YamlLib
with YamlDotNet 18.1.0 on YAML workloads. It includes exact input sizes, record counts,
per-operation times, managed allocations, charts, and the BenchmarkDotNet CSV files.
The workload checks also verify equivalent data before timing. System.Text.Json is
included in the small typed suite as a cross-format reference, not as a YAML competitor.

These results show a performance advantage for **the measured operations and inputs**.
They do not rank every C# YAML library. The run used BenchmarkDotNet ShortRun (three
warmups and three measured iterations), so the numbers are directional. Use a longer
run on a quiet machine before making release-level performance claims.

An [earlier packaged preview.4 comparison](../artifacts/release-readiness-20261111.md)
also measured SharpYaml 3.15.0 on one small typed object and
NetEscapades.Configuration.Yaml 3.1.0 on a configuration file build. Those results
come from a different package version and benchmark setup; they should be read
separately from the current YamlDotNet run.

## Reproduce

Run from the repository root with the .NET 11 SDK. First restore and run the
correctness checks:

```powershell
dotnet restore YamlLib.slnx
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net10.0
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net11.0
dotnet test tests/YamlLib.FallbackTests/YamlLib.FallbackTests.csproj -c Release
dotnet test tests/YamlLib.PublicApi.Tests/YamlLib.PublicApi.Tests.csproj -c Release
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
dotnet pack src/YamlLib.Configuration/YamlLib.Configuration.csproj -c Release -o artifacts/packages
```

BenchmarkDotNet needs to launch worker processes and use local interprocess
communication. Python chart rendering requires `matplotlib` and `numpy`.

```powershell
./tools/Run-Public-Benchmarks.ps1 -Job Short
dotnet run --project benchmarks/YamlLib.TypedBenchmarks -c Release -- --job short --runtimes net10.0 net11.0 --artifacts artifacts/typed-yaml-benchmarks
dotnet run --project benchmarks/YamlLib.ExternalBenchmarks -c Release -- `
  --filter '*RealWorldYamlBenchmarks*' --job short --runtimes net10.0 net11.0 `
  --artifacts artifacts/real-world-yaml-benchmarks
dotnet run --project benchmarks/YamlLib.ExternalBenchmarks -c Release -- `
  --filter '*LargeTypedYamlBenchmarks*' --job short --runtimes net10.0 net11.0 `
  --artifacts artifacts/large-typed-yaml-benchmarks
dotnet run --project benchmarks/YamlLib.RuntimeBenchmarks -c Release -- --job short --runtimes net10.0 net11.0 --artifacts artifacts/runtime-yaml-benchmarks
```

The large typed generator can also be run without timing:

```powershell
dotnet run --project benchmarks/YamlLib.ExternalBenchmarks -c Release -- --generate-large-yaml
```

It writes 16, 64, and 128 MiB target inputs and JSON manifests with exact bytes and
record counts to `artifacts/public-benchmark-data/large-typed-yaml/`. Each file stays
below 180 MiB. Its model covers enums, strings, integers, `decimal`, `double`, `Guid`,
dates, nullable values, lists, nested objects, and typed dictionaries. Benchmark setup
checks both libraries' output through both libraries' readers against the original
object graph. YAML formatting may differ while the typed values match.

The [shared chart renderer](../benchmarks/BenchmarkCharts/plot_benchmarks.py) takes a
BenchmarkDotNet CSV and a JSON matrix description. For example:

```powershell
python benchmarks/BenchmarkCharts/plot_benchmarks.py `
  artifacts/large-typed-yaml-benchmarks/results/LargeTypedYamlBenchmarks-report.csv `
  artifacts/large-typed-yaml-benchmarks/large-typed-yaml `
  --config benchmarks/BenchmarkCharts/large-typed-yaml.json
```

It writes separate time and allocation PNGs, with means, time error bars, workload
sizes, runtime, and run details. Configurations for shared corpus, real-world YAML,
typed serialization, and runtime snapshots are in the same directory. It rejects
incomplete or duplicate result matrices.

## Scope and caveats

- The shared corpus contains 15 generated scenario/size combinations (1, 10, or 50
  repeated items) and measures DOM parse and emit, separately.
- The real-world corpus contains 10 small files: adapted Azure Pipelines, Kubernetes,
  and AppVeyor examples plus two synthetic stress files. [Sources and licenses](../benchmarks/YamlLib.ExternalBenchmarks/Samples/README.md)
  are recorded beside the samples. These are YAML syntax tests, not Azure or
  Kubernetes execution benchmarks.
- Typed serialization uses reusable serializers and excludes first-use metadata
  compilation and setup. Both YAML readers receive the same YAML text; writers
  receive equivalent CLR data. The large suite checks cross-reader equivalence.
- The current comparison covers YamlDotNet, the established library used as the
  baseline here. Other C# YAML implementations, configuration provider throughput,
  startup cost, streaming, and broader YAML feature parity are outside this run.
- YamlLib has [documented feature gaps](../README.md#capability-gaps-and-trade-offs).
  Speed on supported inputs does not imply a drop-in replacement.
