# Compatibility and versioning

## Semantic versioning

YamlLib follows SemVer 2.0. Public types and members in `YamlLib` and
`YamlLib.Configuration` are the compatibility surface. Removing a member, narrowing
accepted values, or changing observable behavior incompatibly requires a major
version. Additive APIs and backward-compatible features are minor changes; fixes are
patch changes. Preview releases may revise APIs but must document the change.

`tests/YamlLib.PublicApi.Tests/PublicApi.txt` is an approved API snapshot. CI fails
when reflection-visible public API changes. Intentional changes require review of
the SemVer impact and regeneration with:

```powershell
$env:UPDATE_PUBLIC_API = "1"
dotnet test tests\YamlLib.PublicApi.Tests\YamlLib.PublicApi.Tests.csproj -c Release
Remove-Item Env:UPDATE_PUBLIC_API
```

## YAML Test Suite

The old release-preparation report records 308 valid and 94 invalid cases from
yaml-test-suite `data-2022-01-17`, but does not contain case IDs or a machine-readable
result. Those numbers are not independently reproducible from this checkout and
must not be published as current conformance evidence.

Before a stable release, add the suite as a pinned submodule or downloaded CI input,
record its commit, and publish a generated table with every case ID classified as:

- **pass**: emitted events or expected rejection match the suite;
- **fail**: supported syntax differs from the suite;
- **unsupported**: intentionally outside the documented product surface.

Known unsupported writer/round-trip areas include comment and formatting
preservation, tag/anchor emission, aliases, and complex mapping keys. The
configuration provider additionally rejects aliases, merge keys, complex/empty
keys, multiple documents, and non-mapping roots.

## YamlDotNet comparison

YamlDotNet has a broader ecosystem, mature extensibility, naming/type-converter
configuration, and long production history. YamlLib focuses on a compact event,
DOM, writer, object serializer, and .NET configuration surface. It is not a
drop-in feature-equivalent replacement.

The latest compatible independent ShortRun benchmark pair uses .NET 10 and 30 exact
native YAML cases. All timing error intervals overlap, so it establishes no timing
winner. YamlLib has lower measured allocation in all 30 cases. YamlDotNet control
drift reaches 16.72%, so timing claims require a longer clean run. Reproduce with:

```powershell
C:\Code\yaml_lib\tools\Run-Library-YamlPerfCheck.ps1 -Library Lib1 -ShortRun
Get-Content C:\temp77\perf\results\latest-assessment.md
```

Do not compare reports unless job, toolchain, corpus hash, and exact case set match.
Dry runs are smoke checks only and are not performance evidence.

## Trimming and Native AOT

CI publishes `tests/YamlLib.AotSmoke` with full trimming and Native AOT. This covers
the parser and DOM. The object serializer builds runtime metadata and compiled
accessors, so it is not currently claimed as trimming- or Native-AOT-safe for
arbitrary application types. Use the low-level parser/DOM in strict AOT scenarios
until source-generated metadata support is implemented.
