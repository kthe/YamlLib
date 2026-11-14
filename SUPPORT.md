# Support policy

Use GitHub issues for reproducible defects and feature requests. Include the YamlLib
version, target framework, operating system, minimal YAML, expected result, and
actual exception or output. Use the private process in `SECURITY.md` for security
reports.

Maintainers triage new issues weekly when capacity permits. Labels communicate the
state: `needs-reproduction`, `accepted`, `blocked`, `help-wanted`, or `wontfix`.
No response-time SLA is offered. Breaking changes are reserved for major versions;
preview releases may still change APIs with release-note and migration guidance.

## Runtime support

| Runtime or asset | Support status |
| --- | --- |
| .NET 10 | Supported and tested in CI; LTS runtime |
| .NET 11 | Supported and tested in CI; STS runtime |
| `netstandard2.0` | Compatibility asset, build and package validated; consumer compatibility follows Microsoft's framework table |
| `netstandard2.1` | Compatibility asset, build and package validated; consumer compatibility follows Microsoft's framework table |
| .NET 8 | Out of Microsoft support since November 10, 2026. Kept as a legacy compatibility test only; no support commitment |

The `netstandard2.0` asset covers .NET Framework 4.8 and older compatible consumers.
The `netstandard2.1` asset can be selected by runtimes that implement that standard.
An asset's presence does not extend Microsoft's support for an end-of-life runtime.
CI tests current .NET 10 and .NET 11 runtime behavior on Windows, Linux, and macOS;
the `netstandard` assets are separately built and package-validated.

See Microsoft's [supported .NET versions and lifecycle dates](https://dotnet.microsoft.com/en-us/platform/support/policy)
and [.NET Standard compatibility table](https://learn.microsoft.com/en-us/dotnet/standard/net-standard).
