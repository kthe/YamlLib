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
