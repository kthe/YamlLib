# Release process

1. Update release notes and confirm the SemVer impact.
2. Run tests for .NET 10 and .NET 11, the public API snapshot test, solution build,
   package validation, pack, and Native AOT publish.
3. Regenerate YAML Test Suite results and benchmark evidence if the release makes
   conformance or performance claims.
4. Inspect `.nupkg` and `.snupkg` metadata, Source Link, license, README, repository
   commit, and deterministic rebuild output.
5. Manually run **Prepare release packages** with the candidate SemVer. It builds,
   tests, packs, creates GitHub build provenance attestations, and uploads a
   workflow artifact for inspection.
6. Do not publish the artifact. The repository intentionally contains no NuGet push
   command and no tag-triggered release automation.

Future publication requires a separate, reviewed change after the maintainers choose
the package IDs, owners, release approval policy, and signing approach. NuGet.org
credentials and environment protection are repository-hosted settings, not source
files. Cryptographic NuGet package signing additionally requires an
organization-controlled code-signing certificate and timestamp service. No key,
certificate, NuGet secret, or publication command is committed.

Prefer NuGet trusted publishing when publication is deliberately enabled later.
