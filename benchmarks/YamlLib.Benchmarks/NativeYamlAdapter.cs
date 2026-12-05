using System.Text;

namespace YamlLib.Benchmarks;

internal static class NativeYamlAdapter
{
    public static YamlNode Parse(string yaml)
    {
        return YamlNode.Parse(yaml) ?? throw new InvalidOperationException("The benchmark YAML document is empty.");
    }

    public static string Write(YamlNode node)
    {
        return node.ToYaml();
    }

    public static string Fingerprint(YamlNode node)
    {
        var builder = new StringBuilder();
        AppendNode(node, builder);
        return BenchmarkCorpus.Digest(builder);
    }

    private static void AppendNode(YamlNode node, StringBuilder builder)
    {
        switch (node)
        {
            case YamlMapping mapping:
                var entries = mapping
                    .Select(entry => (Key: entry.Key as YamlScalar, entry.Value))
                    .OrderBy(entry => entry.Key?.Value, StringComparer.Ordinal)
                    .ToArray();
                if (entries.Any(entry => entry.Key is null))
                {
                    throw new InvalidOperationException("The shared benchmark corpus requires scalar mapping keys.");
                }

                BenchmarkCorpus.AppendMappingStart(builder, entries.Length);
                foreach (var (Key, Value) in entries)
                {
                    BenchmarkCorpus.AppendMappingKey(builder, Key!.Value);
                    AppendNode(Value, builder);
                }

                BenchmarkCorpus.AppendMappingEnd(builder);
                break;
            case YamlSequence sequence:
                BenchmarkCorpus.AppendSequenceStart(builder, sequence.Count);
                foreach (var child in sequence)
                {
                    AppendNode(child, builder);
                }

                BenchmarkCorpus.AppendSequenceEnd(builder);
                break;
            case YamlScalar scalar:
                BenchmarkCorpus.AppendScalar(builder, scalar.IsNull ? null : scalar.Value);
                break;
            default:
                throw new InvalidOperationException($"Unsupported native YAML node {node.GetType().Name} in benchmark corpus.");
        }
    }
}
