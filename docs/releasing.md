# Release process

1. Update release notes and confirm the SemVer impact.
2. Run tests for .NET 10 and .NET 11, the public API snapshot test, solution build,
   package validation, pack, and Native AOT publish.
3. Regenerate YAML Test Suite results and benchmark evidence if the release makes
   conformance or performance claims.
4. Inspect `.nupkg` and `.snupkg` metadata, Source Link, license, README, repository
   commit, and deterministic rebuild output.
5. Tag `vX.Y.Z`. The release workflow builds packages, creates GitHub build
   provenance attestations, and attaches artifacts to the GitHub release.
6. Publish only from the protected `nuget.org` environment.

NuGet.org API credentials and environment protection are repository-hosted settings,
not source files. Cryptographic NuGet package signing additionally requires an
organization-controlled code-signing certificate and timestamp service. No key or
certificate is committed. Until those external credentials and a signing step are
configured, releases have GitHub provenance and signed Git tags (when maintainers
use them), but the `.nupkg` files themselves are not cryptographically signed.

Use trusted publishing when NuGet.org and the repository account support it;
otherwise store a scoped `NUGET_API_KEY` secret in the protected environment.
