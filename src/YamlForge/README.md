# YamlForge

YAML parsing, a mutable document model, a forward-only writer, and object serialization for .NET.

```powershell
dotnet add package YamlForge
```

```csharp
using YamlForge;

var node = YamlNode.Parse("server:\n  port: 8080\n");
var yaml = node?.ToYaml();

var serializer = new YamlSerializer();
var text = serializer.Serialize(new { Name = "example", Port = 8080 });
```

The package contains `netstandard2.0`, `net10.0`, and `net11.0` assets. The `netstandard2.0` asset uses compatibility code and does not directly recognize `Int128`, `UInt128`, `Half`, `DateOnly`, or `TimeOnly` as scalar types. The modern assets have optimized span and lookup paths.

The writer emits block style. The document writer does not currently preserve comments or emit tags, anchors, aliases, and complex mapping keys. Check whether these limits fit your use case before relying on round trips for arbitrary YAML.

Parsing defaults to a maximum depth of 256 and 16 Mi UTF-16 characters.
`YamlSerializerOptions` exposes lower `MaxDepth` and `MaxInputLength` limits for
untrusted input. Limit the bytes read at the transport or file boundary as well:
the character limit applies after text decoding.

See the repository's
[compatibility](https://github.com/kthe/1003-yaml/blob/main/docs/compatibility.md),
[migration](https://github.com/kthe/1003-yaml/blob/main/docs/migration-from-yamldotnet.md),
[security](https://github.com/kthe/1003-yaml/blob/main/SECURITY.md), and
[support](https://github.com/kthe/1003-yaml/blob/main/SUPPORT.md) documents before
adopting a preview release.
