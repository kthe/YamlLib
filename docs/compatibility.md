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

`tools/Run-YamlTestSuite.ps1` clones pinned commit
`6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f` and publishes every recursive case as:

- **pass**: emitted events or expected rejection match the suite;
- **fail**: supported syntax differs from the suite;
- **unsupported**: intentionally outside the documented product surface.

The checked-in result contains 402 passes, 0 failures, and 0 unsupported parser
cases. Stream start/end and explicit document-marker flags are normalized because
the public event interface exposes document events rather than those presentation
flags. Run the command from the root to regenerate a local per-case JSON report.

Known unsupported writer/round-trip areas include comment and formatting
preservation, tag/anchor emission, aliases, and complex mapping keys. The
configuration provider additionally rejects aliases, merge keys, complex/empty
keys, multiple documents, and non-mapping roots.

## YamlDotNet comparison

YamlDotNet has a broader ecosystem, mature extensibility, naming/type-converter
configuration, and long production history. YamlLib focuses on a compact event,
DOM, writer, object serializer, and .NET configuration surface. It is not a
drop-in feature-equivalent replacement.

The public benchmark compares YamlLib directly with YamlDotNet across five
deterministic scenarios and Small/Medium/Large sizes. It reports parse and write
time and allocation separately. Reproduce a functional matrix smoke or ShortRun with:

```powershell
./tools/Run-Public-Benchmarks.ps1 -Job Dry
./tools/Run-Public-Benchmarks.ps1 -Job Short
```

Dry runs are smoke checks only and are not performance evidence. Do not publish a
weighted aggregate score or compare reports with different jobs, toolchains, corpus
hashes, or case sets.

## Trimming and Native AOT

CI publishes `tests/YamlLib.AotSmoke` with full trimming and Native AOT. This covers
the parser and DOM. The object serializer builds runtime metadata and compiled
accessors, so it is not currently claimed as trimming- or Native-AOT-safe for
arbitrary application types. Use the low-level parser/DOM in strict AOT scenarios
until source-generated metadata support is implemented.
