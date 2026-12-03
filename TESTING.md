# Verify YamlLib

Install the .NET 11 SDK and .NET 10 runtime. Run from the repository root:

```powershell
./tools/Test-YamlLib.ps1
```

This restores the solution, runs unit and API tests on .NET 10 and .NET 11, builds
the solution, and packs both NuGet packages. It does not publish packages.

## Optional checks

```powershell
./tools/Test-YamlLib.ps1 -Conformance
./tools/Test-YamlLib.ps1 -Benchmarks
./tools/Test-YamlLib.ps1 -Legacy
```

- `-Conformance` runs the pinned YAML Test Suite. It downloads the pinned upstream
  test corpus.
- `-Benchmarks` runs the parser/DOM, typed, real-world, and large typed YAML
  comparisons. It requires a quiet machine and takes substantially longer than
  the tests. Each benchmark performs semantic checks before timing.
- `-Legacy` runs the .NET 8 fallback test. .NET 8 reached end of Microsoft support
  on November 10, 2026; this is a compatibility check, not a support promise.

Reports and generated benchmark inputs go to `artifacts/`, which is ignored by Git.
BenchmarkDotNet ShortRun results are directional; use a longer run on a quiet
machine before making performance claims. The benchmark code and sample sources
remain in `benchmarks/`.

To compare a change with an earlier package on .NET 10 or 11, pack the earlier
revision first and save its `.nupkg` outside `artifacts/packages`, then set
`BaselinePackagePath` to its absolute path while running the matched benchmark:

```powershell
$env:BaselinePackagePath = (Resolve-Path artifacts/before-optimization.nupkg).Path
dotnet run --project benchmarks/YamlLib.TypedBenchmarks -c Release -f net10.0 -- `
  --filter '*MatchedThroughputBenchmarks*' --job short --runtimes net10.0 `
  --artifacts artifacts/before-after
Remove-Item Env:BaselinePackagePath
```

The package needs the corresponding runtime asset. Setup checks identical YAML
output and deserialized values for each workload before timing; the CSV and
BenchmarkDotNet report are in `artifacts/before-after/results/`.

For the generated 16, 64, and 128 MiB typed inputs, use the same environment
variable and run:

```powershell
dotnet run --project benchmarks/YamlLib.ExternalBenchmarks -c Release -- `
  --filter '*MatchedLargeBenchmarks*' --warmupCount 4 --iterationCount 10 `
  --iterationTime 250 --runtimes net10.0 --artifacts artifacts/matched-large
```

Both implementations deserialize the same YAML; setup checks every generated
record against both results. BenchmarkDotNet uses separate worker processes for
each case and reports managed allocation per operation. The generated YAML files
and reports remain in `artifacts/`.

## Individual commands

The script's equivalent test commands are:

```powershell
dotnet restore YamlLib.slnx
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net10.0
dotnet test tests/YamlLib.Tests/YamlLib.Tests.csproj -c Release -f net11.0
dotnet test tests/YamlLib.PublicApi.Tests/YamlLib.PublicApi.Tests.csproj -c Release
dotnet build YamlLib.slnx -c Release
dotnet pack src/YamlLib/YamlLib.csproj -c Release -o artifacts/packages
dotnet pack src/YamlLib.Configuration/YamlLib.Configuration.csproj -c Release -o artifacts/packages
```
