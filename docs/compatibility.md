# Compatibility and versioning

## Semantic versioning

YamlForge follows SemVer 2.0. Public types and members in `YamlForge` and
`YamlForge.Configuration` are the compatibility surface. Removing a member, narrowing
accepted values, or changing observable behavior incompatibly requires a major
version. Additive APIs and backward-compatible features are minor changes; fixes are
patch changes. Preview releases may revise APIs but must document the change.

The `YamlForge` namespace and package family replace the earlier development name
`YamlLib` before any public NuGet release. No compatibility shim is retained because
there is no published package contract to preserve.

`tests/YamlForge.PublicApi.Tests/PublicApi.txt` is an approved API snapshot. CI fails
when reflection-visible public API changes. Intentional changes require review of
the SemVer impact and regeneration with:

```powershell
$env:UPDATE_PUBLIC_API = "1"
dotnet test tests\YamlForge.PublicApi.Tests\YamlForge.PublicApi.Tests.csproj -c Release
Remove-Item Env:UPDATE_PUBLIC_API
```

## YAML Test Suite

`tools/Run-YamlTestSuite.ps1` clones pinned commit
`6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f` and publishes every recursive case as:

- **pass**: emitted events or expected rejection match the suite;
- **fail**: supported syntax differs from the suite;
- **unsupported**: intentionally outside the documented product surface.

CI and local runs generate a per-case JSON report instead of committing generated
results. The report separates pass, fail, and unsupported cases. Stream start/end
and explicit document-marker flags are normalized because the public event interface
exposes document events rather than those presentation flags. Run the command from
the root to reproduce the current revision's result.

Known unsupported writer/round-trip areas include comment and formatting
preservation, tag/anchor emission, aliases, and complex mapping keys. The
configuration provider additionally rejects aliases, merge keys, complex/empty
keys, multiple documents, and non-mapping roots.

## YamlDotNet comparison

YamlDotNet has a broader ecosystem, mature extensibility, naming/type-converter
configuration, and long production history. YamlForge focuses on a compact event,
DOM, writer, object serializer, and .NET configuration surface. It is not a
drop-in feature-equivalent replacement.

The public benchmark compares YamlForge directly with YamlDotNet across five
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

CI publishes `tests/YamlForge.AotSmoke` with full trimming and Native AOT. This covers
the parser and DOM. The object serializer builds runtime metadata and compiled
accessors, so it is not currently claimed as trimming- or Native-AOT-safe for
arbitrary application types. Use the low-level parser/DOM in strict AOT scenarios
until source-generated metadata support is implemented.
