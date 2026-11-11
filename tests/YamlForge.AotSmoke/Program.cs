using YamlForge;

var document = YamlNode.Parse("service:\n  name: demo\n  ports: [80, 443]\n");
if (document?["service"]?["name"] is not YamlScalar { Value: "demo" })
{
    return 1;
}

var events = new CountingHandler();
YamlParser.Parse("[one, two]", ref events);
return events.Scalars == 2 ? 0 : 1;

internal struct CountingHandler : IYamlEventHandler
{
    public int Scalars;

    public readonly void OnDocumentStart() { }
    public readonly void OnDocumentEnd() { }
    public readonly void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) { }
    public readonly void OnMappingEnd() { }
    public readonly void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) { }
    public readonly void OnSequenceEnd() { }
    public void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag) => Scalars++;
    public readonly void OnAlias(ReadOnlySpan<char> name) { }
}
