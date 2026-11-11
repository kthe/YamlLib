# Contributing to YamlForge

Thank you for helping improve YamlForge. Contributions should be focused, tested, and clear about compatibility or performance tradeoffs.

## Before opening a change

1. Search existing issues and pull requests.
2. Open an issue for significant API or behavior changes.
3. Keep unrelated refactoring out of the same pull request.
4. Add focused tests for behavior changes and regressions.

## Local validation

The repository pins its SDK in `global.json`. From the repository root:

```powershell
dotnet restore YamlForge.slnx
dotnet build YamlForge.slnx -c Release
dotnet test tests/YamlForge.Tests/YamlForge.Tests.csproj -c Release
dotnet test tests/YamlForge.PublicApi.Tests/YamlForge.PublicApi.Tests.csproj -c Release
./tools/Run-YamlTestSuite.ps1
./tools/Run-Public-Benchmarks.ps1 -Dry
```

See the [README](README.md#reproduce-the-validation) for fuzz, Native AOT, and package validation commands.

## Pull requests

- Explain the user-visible change and its motivation.
- List the validation commands you ran.
- Update documentation and the public API snapshot when applicable.
- Do not commit generated files from `artifacts/`, benchmark output, packages, certificates, or credentials.
- Do not describe unmeasured benchmark results as improvements.

Contributions are accepted under the repository's [MIT license](LICENSE).
