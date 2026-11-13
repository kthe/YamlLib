# Support policy

Use GitHub issues for reproducible defects and feature requests. Include the YamlLib
version, target framework, operating system, minimal YAML, expected result, and
actual exception or output. Use the private process in `SECURITY.md` for security
reports.

Maintainers triage new issues weekly when capacity permits. Labels communicate the
state: `needs-reproduction`, `accepted`, `blocked`, `help-wanted`, or `wontfix`.
No response-time SLA is offered. Breaking changes are reserved for major versions;
preview releases may still change APIs with release-note and migration guidance.

Supported runtimes are the target frameworks in the current package:
`netstandard2.0`, `net10.0`, and `net11.0`. CI executes tests on .NET 10 and .NET 11
on Windows, Linux, and macOS. The .NET Standard asset is built and package-validated;
consumer runtime support follows Microsoft's .NET Standard 2.0 compatibility table.
