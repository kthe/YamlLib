# Changelog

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
