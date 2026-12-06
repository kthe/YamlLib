# Changelog

## 1.0.3

- Refresh package dependencies, including System.Text.Json 11.0.0 and PolySharp 1.17.1.
- Preserve the Roslyn 4.14 source-generator floor instead of requiring a newer compiler.
- Validate packed-package consumers with supported .NET 10/11 SDKs and the SDK 9.0.300 minimum-compiler floor.
- Default repository performance runs and primary test ordering to .NET 11.
- Refresh CI and test tooling dependencies.

No runtime API, YAML resolution, or serialization behavior changes.

## 1.0.2

- Use stable BenchmarkDotNet 0.15.8 and compare against YamlDotNet 18.1.1.
- Refresh all 60 measured serializer cases, charts, and package README references.
- Add regression checks for culture, hexadecimal boundaries, depth, and trailing colons.
- Confirm that bare trailing-colon values remain invalid under [YAML 1.2.2](https://yaml.org/spec/1.2.2/#733-plain-style); quote `:` and `::` as values.

No runtime API, YAML resolution, or serialization behavior changes.

## 1.0.1

- Include exact library, runtime, SDK, and benchmark runner versions in reports.
- Refresh measured charts and document allocation units and comparison scope.
- Pin package README charts to this release instead of mutable main-branch images.
- Add direct Configuration package installation and documentation links.
- Clarify value-oriented writing, complex-key errors, and comparison limits.
- Restrict manual release candidates to main and a branch-restricted environment.

No runtime API, YAML resolution, or serialization behavior changes.

## 1.0.0

First stable release of `YamlLib`.

What's included:

- Parse, inspect, edit, and write YAML
- Convert YAML to and from C# models
- Use .NET Standard 2.0/2.1, .NET 10, or .NET 11
- Configure input, nesting, and alias limits
- Receive a normal library exception for cyclic YAML node graphs

The README lists the writer and serializer limits for these APIs.

`YamlLib.Configuration` is maintained and versioned independently in
[its own repository](https://github.com/kthe/YamlLib.Configuration).
