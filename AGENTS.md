# YamlLib contributor instructions

These instructions apply to this repository. Keep changes focused and preserve
unrelated work already present in the worktree.

## Correctness and compatibility

- Read the owning implementation, existing helpers, and relevant tests before
  editing. Fix the underlying issue rather than suppressing its symptoms.
- Preserve existing public signatures, parameter names, nullability, defaults,
  YAML resolution rules, and serialization output unless the change explicitly
  requires new behavior. Prefer opt-in additions over breaking changes.
- Keep all target frameworks working. Inspect inactive `#if` branches, not just
  the framework shown in the editor. Respect package validation and the public
  API snapshot; add new API entries without removing existing ones.
- Never edit generated output. Change generator inputs or the generator itself.
  Unsupported source-generation shapes must produce actionable diagnostics.
- Do not claim Native AOT or trimming safety without a real publish-and-run
  check. Generated contracts must not silently fall back to reflection when
  strict generated mode is requested.

## Safe implementation

- Treat YAML as potentially untrusted. Preserve input, depth, alias, duplicate
  key, and cycle checks in runtime and generated paths. Bound allocations and
  recursion, and clear sensitive document data before returning pooled buffers.
- Keep exceptions explicit. Do not swallow failures, return success-shaped
  defaults, or add catch-all handlers except to release owned resources and
  immediately rethrow. Keep cancellation and I/O failures observable.
- Respect ownership: caller-provided readers and writers stay open unless the
  API says otherwise. Release rented buffers in `finally` blocks.
- Preserve thread safety and reentrant serialization. Read getters once per
  operation; do not cache values across calls.
- Avoid unnecessary reflection, boxing, allocations, and abstractions in hot
  paths. Measure before claiming an optimization.
- Never put credentials in source, fixtures, logs, or documentation. Do not
  upload private source or data to external services.

## C# style and documentation

- Follow `.editorconfig` and the existing naming conventions. Use four spaces,
  braces for control-flow blocks, file-scoped namespaces where applicable, and
  nullable-aware types. Prefer explicit guards and proper types over unnecessary
  casts, null-forgiving operators, or analyzer suppressions.
- Keep XML documentation accurate for all maintained types and method-like
  declarations, including private/internal helpers. Document parameters,
  type parameters, return values, ownership, limits, and important exceptions.
  Use `inheritdoc` only for genuine inherited contracts.
- Explain each `if`, `else if`, and `else` decision with an adjacent inline
  comment describing its purpose, invariant, or safety/compatibility constraint.
  Explain why the branch exists rather than restating its condition. Also
  explain other non-obvious logical operations; never invent performance claims.
- Put one action/statement on each line. Separate declarations and mutations;
  do not hide side effects in arguments or combine unrelated actions.
- Calculate return results in descriptive locals, then return the value.
  Literal, identifier, `default`, and bare `return` statements need no extra
  local. Preserve target typing, short-circuit evaluation, and getter call counts.
- Separate unrelated logical stages with a blank line. Keep directly connected
  statements together, such as a calculation and its use.
- Put multiple or complex invocation arguments and declaration parameters on
  separate lines. Apply the same rule to constructor arguments.
- Keep every maintained C# file at or below 800 physical lines, including
  comments and documentation. Split large types into cohesive partial files;
  keep field initialization order and reflection-observed member order intact.
  Generated output and build artifacts are excluded.
- Update the repository and package READMEs when consumer behavior changes.
  Keep examples buildable and distinguish current capabilities from proposals.

## Verification

- Build with warnings as errors; fix diagnostics rather than hiding them.
- Run `pwsh -File tools/Format-YamlLib.ps1` to check each project's supported
  frameworks individually; add `-Fix` to apply fixes. Do not force a solution-wide
  framework that some projects do not support. Merging simultaneous multi-target
  fixes can corrupt shared source files.
- SDK 11 can emit formatter workspace metadata-correlation warnings for valid
  .NET Standard references. Check the real compiler and package results; do not
  hide compiler/analyzer diagnostics to silence a design-time tooling warning.
- Run `dotnet run --project tools/YamlLib.CodeQuality -c Release -- .` to audit
  documentation, including conditional branches.
- Run focused tests first, then `dotnet test YamlLib.slnx -c Release` for changes
  crossing serializer contracts or shared infrastructure.
- Run `dotnet pack src/YamlLib/YamlLib.csproj -c Release` for package/API changes.
  Inspect analyzer, README, and XML documentation assets in the package.
- Validate Markdown with `tools/Verify-Markdown.ps1`.
- For serialization optimizations, run the reusable size benchmark and check
  read/write value parity before timing. Report runtime, workload, measurements,
  and limitations; never replace measurements with assumed speedups.

## Release boundaries

- Use Semantic Versioning 2.0.0 (`MAJOR.MINOR.PATCH`) for package versions.
  The first stable release is `1.0.0`. After that, increment major for breaking
  public API or behavioral changes (including dropping supported frameworks),
  minor for backward-compatible features, and patch for backward-compatible fixes.
- Use prerelease versions such as `1.1.0-rc.1` for preview packages; do not label
  previews as stable. Package versions omit the `v` prefix; Git release tags use
  the matching `v` prefix, such as `v1.0.0`.
- Keep the package version, changelog, and release tag consistent. Never reuse
  a published package version or move a published release tag. A validation run
  does not publish a release or reserve a package version.
- Do not change repository visibility, publish packages, push commits, or enable
  automated publication unless explicitly requested.
- Release candidates stay manual and are built only from `main`. NuGet
  publication is a separate GitHub release event, uses OIDC trusted publishing,
  and runs in the dedicated `nuget.org` environment without a long-lived key.
- Keep `main` as the only release source while there is one active stable line.
  The immutable release tag is the release reference; create a maintenance
  branch only when a separately supported older line must receive patches.
- Keep the NuGet trusted publishing policy restricted to `kthe/YamlLib`,
  `publish-nuget.yml`, the `nuget.org` environment, and the exact `YamlLib`
  package ID scope.
- Build release candidates only from `main`. Configure the `release`
  environment outside workflow code to allow only the `main` branch, no tag
  deployment rules, and no administrator bypass. Verify the expected source
  commit and workflow identity before trusting an attested candidate.
