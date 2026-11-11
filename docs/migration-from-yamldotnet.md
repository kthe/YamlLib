# Migrating from YamlDotNet

Replace `DeserializerBuilder`/`SerializerBuilder` with a reusable `YamlSerializer`
when the default YamlForge conventions fit:

```csharp
var serializer = new YamlSerializer(new YamlSerializerOptions
{
    PropertyNamingPolicy = null,
    PropertyNameCaseInsensitive = true,
    MaxDepth = 64,
    MaxInputLength = 1024 * 1024,
});

var model = serializer.Deserialize<MyModel>(yaml);
var output = serializer.Serialize(model);
```

Review these differences before migration:

- YamlForge does not expose YamlDotNet's converter, inspector, event-emitter, schema,
  or naming-convention extension system.
- Unknown properties and duplicate keys fail by default.
- The writer emits block style and does not preserve comments/source formatting or
  emit tags, anchors, aliases, and complex keys.
- Attribute names differ: use `YamlPropertyName` and `YamlIgnore`.
- Aliases preserve object identity during deserialization; serialization rejects
  cycles.
- Apply explicit input and depth limits for untrusted YAML.

Migrate one document shape at a time and compare semantic values, not emitted text.
Keep YamlDotNet where its extensibility or round-trip behavior is required.
