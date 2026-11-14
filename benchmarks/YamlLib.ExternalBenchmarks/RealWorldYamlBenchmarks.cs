using System.Security.Cryptography;
using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.RepresentationModel;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class RealWorldYamlBenchmarks
{
    private string yaml = null!;
    private YamlLib.YamlNode yamlLibDocument = null!;
    private YamlStream yamlDotNetDocument = null!;

    [ParamsSource(nameof(SampleNames))]
    public string Sample { get; set; } = "";

    public IEnumerable<string> SampleNames => Directory
        .EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Samples"), "*.yml")
        .Select(path => Path.GetFileNameWithoutExtension(path))
        .OfType<string>()
        .OrderBy(name => name, StringComparer.Ordinal);

    [GlobalSetup]
    public void Setup()
    {
        yaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", Sample + ".yml"));
        yamlLibDocument = YamlLib.YamlNode.Parse(yaml)
            ?? throw new InvalidOperationException($"YamlLib parsed an empty sample: {Sample}");
        yamlDotNetDocument = ParseYamlDotNet(yaml);
        var expected = FingerprintYamlDotNet(yamlDotNetDocument.Documents[0].RootNode);
        if (FingerprintYamlLib(yamlLibDocument) != expected)
        {
            throw new InvalidOperationException($"YAML parsers disagree for {Sample}.");
        }

        if (FingerprintYamlLib(YamlLib.YamlNode.Parse(yamlLibDocument.ToYaml())!) != expected ||
            FingerprintYamlDotNet(ParseYamlDotNet(WriteYamlDotNet(yamlDotNetDocument)).Documents[0].RootNode) != expected)
        {
            throw new InvalidOperationException($"YAML round-trip changed the sample {Sample}.");
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Parse")]
    public YamlStream ParseYamlDotNet() => ParseYamlDotNet(yaml);

    [Benchmark]
    [BenchmarkCategory("Parse")]
    public YamlLib.YamlNode ParseYamlLib() => YamlLib.YamlNode.Parse(yaml)!;

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Write")]
    public string WriteYamlDotNet() => WriteYamlDotNet(yamlDotNetDocument);

    [Benchmark]
    [BenchmarkCategory("Write")]
    public string WriteYamlLib() => yamlLibDocument.ToYaml();

    private static YamlStream ParseYamlDotNet(string text)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(text);
        stream.Load(reader);
        return stream;
    }

    private static string WriteYamlDotNet(YamlStream stream)
    {
        using var writer = new StringWriter();
        stream.Save(writer, assignAnchors: false);
        return writer.ToString();
    }

    private static string FingerprintYamlLib(YamlLib.YamlNode node)
    {
        var builder = new StringBuilder();
        AppendYamlLib(node, builder);
        return Digest(builder);
    }

    private static void AppendYamlLib(YamlLib.YamlNode node, StringBuilder builder)
    {
        switch (node)
        {
            case YamlLib.YamlMapping mapping:
                var entries = mapping.Select(entry => (Key: entry.Key as YamlLib.YamlScalar, entry.Value))
                    .OrderBy(entry => entry.Key?.Value, StringComparer.Ordinal).ToArray();
                AppendMappingStart(builder, entries.Length);
                foreach (var entry in entries)
                {
                    if (entry.Key is null)
                    {
                        throw new InvalidOperationException("Benchmark samples require scalar keys.");
                    }
                    AppendMappingKey(builder, entry.Key.Value);
                    AppendYamlLib(entry.Value, builder);
                }
                AppendMappingEnd(builder);
                break;
            case YamlLib.YamlSequence sequence:
                AppendSequenceStart(builder, sequence.Count);
                foreach (var child in sequence) AppendYamlLib(child, builder);
                AppendSequenceEnd(builder);
                break;
            case YamlLib.YamlScalar scalar:
                AppendScalar(builder, scalar.IsNull ? null : scalar.Value);
                break;
            default:
                throw new InvalidOperationException($"Unsupported YamlLib node {node.GetType().Name}.");
        }
    }

    private static string FingerprintYamlDotNet(YamlDotNet.RepresentationModel.YamlNode node)
    {
        var builder = new StringBuilder();
        AppendYamlDotNet(node, builder);
        return Digest(builder);
    }

    private static void AppendYamlDotNet(YamlDotNet.RepresentationModel.YamlNode node, StringBuilder builder)
    {
        switch (node)
        {
            case YamlMappingNode mapping:
                var entries = mapping.Children
                    .Select(pair => (Key: pair.Key as YamlScalarNode, pair.Value))
                    .OrderBy(entry => entry.Key?.Value, StringComparer.Ordinal).ToArray();
                AppendMappingStart(builder, entries.Length);
                foreach (var entry in entries)
                {
                    if (entry.Key is null)
                    {
                        throw new InvalidOperationException("Benchmark samples require scalar keys.");
                    }
                    AppendMappingKey(builder, entry.Key.Value ?? "");
                    AppendYamlDotNet(entry.Value, builder);
                }
                AppendMappingEnd(builder);
                break;
            case YamlSequenceNode sequence:
                AppendSequenceStart(builder, sequence.Children.Count);
                foreach (var child in sequence.Children) AppendYamlDotNet(child, builder);
                AppendSequenceEnd(builder);
                break;
            case YamlScalarNode scalar:
                var isNull = scalar.Tag.ToString() is "!!null" or "tag:yaml.org,2002:null" or "!<tag:yaml.org,2002:null>" ||
                    (scalar.Style == YamlDotNet.Core.ScalarStyle.Plain &&
                     (string.IsNullOrEmpty(scalar.Value) || scalar.Value is "~" or "null" or "Null" or "NULL"));
                AppendScalar(builder, isNull ? null : scalar.Value);
                break;
            default:
                throw new InvalidOperationException($"Unsupported YamlDotNet node {node.GetType().Name}.");
        }
    }

    private static void AppendMappingStart(StringBuilder builder, int count) => builder.Append('M').Append(count).Append('{');
    private static void AppendMappingKey(StringBuilder builder, string key) => builder.Append('K').Append(key.Length).Append(':').Append(key);
    private static void AppendMappingEnd(StringBuilder builder) => builder.Append('}');
    private static void AppendSequenceStart(StringBuilder builder, int count) => builder.Append('A').Append(count).Append('[');
    private static void AppendSequenceEnd(StringBuilder builder) => builder.Append(']');
    private static void AppendScalar(StringBuilder builder, string? value) => builder.Append('S').Append(value?.Length ?? -1).Append(':').Append(value);
    private static string Digest(StringBuilder builder) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
}
