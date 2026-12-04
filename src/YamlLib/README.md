# YamlLib

Use YamlLib to parse, edit, and write YAML, or convert YAML to and from C# models.

```csharp
using YamlLib;

var node = YamlNode.Parse("server:\n  port: 8080\n");
var yaml = node?.ToYaml();

var serializer = new YamlSerializer();
var text = serializer.Serialize(new { Name = "example", Port = 8080 });
```

Install from a NuGet source that contains the package:

```powershell
dotnet add package YamlLib --version 1.0.0
```

The package works with .NET Standard 2.0/2.1, .NET 10, and .NET 11. The .NET
Standard assets use compatibility code and do not directly bind `Int128`,
`UInt128`, `Half`, `DateOnly`, or `TimeOnly`.

The writer produces block-style YAML. It does not preserve comments, original
formatting, tags, anchors, aliases, or complex mapping keys.

Defaults limit parsing to 256 nested levels, 16 Mi UTF-16 characters, and 1,024
aliases. Lower these limits in `YamlSerializerOptions` for untrusted input. Also
limit encoded request or file bytes before decoding.

## Reuse the serializer

Reuse a `YamlSerializer` instance so it can cache type metadata and compiled
accessors. First use can cost more than later operations. Runtime metadata
compilation also means arbitrary object serialization is not advertised as
Native-AOT or trimming safe.

Typed deserialization rejects recursive aliases. Compatible aliases can share an
already materialized object; aliases requested as a different CLR type can require
another bounded conversion.

## Feedback

Report issues or request features at
[github.com/kthe/1003-yaml/issues](https://github.com/kthe/1003-yaml/issues).
