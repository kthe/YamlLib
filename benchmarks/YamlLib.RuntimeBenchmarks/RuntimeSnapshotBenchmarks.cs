using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.RepresentationModel;

namespace YamlLib.Benchmarks;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class RuntimeSnapshotBenchmarks
{
    private string yaml = null!;
    private YamlNode nativeNode = null!;
    private YamlStream yamlDotNetStream = null!;

    [GlobalSetup]
    public void Setup()
    {
        yaml = BenchmarkCorpus.LoadFixture("AppSettings", "Large").Yaml;
        nativeNode = NativeYamlAdapter.Parse(yaml);
        yamlDotNetStream = ParseYamlDotNet(yaml);
        var expected = BenchmarkCorpus.FingerprintYamlDotNet(yamlDotNetStream.Documents[0].RootNode);
        if (NativeYamlAdapter.Fingerprint(nativeNode) != expected ||
            NativeYamlAdapter.Fingerprint(NativeYamlAdapter.Parse(nativeNode.ToYaml())) != expected ||
            BenchmarkCorpus.FingerprintYamlDotNet(ParseYamlDotNet(WriteYamlDotNet(yamlDotNetStream)).Documents[0].RootNode) != expected)
        {
            throw new InvalidOperationException("Benchmark parsers or writers disagree on the appsettings fixture.");
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Parse")]
    public YamlStream ParseYamlDotNet() => ParseYamlDotNet(yaml);

    [Benchmark]
    [BenchmarkCategory("Parse")]
    public YamlNode ParseYamlLib1() => NativeYamlAdapter.Parse(yaml);

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Write")]
    public string WriteYamlDotNet() => WriteYamlDotNet(yamlDotNetStream);

    [Benchmark]
    [BenchmarkCategory("Write")]
    public string WriteYamlLib1() => NativeYamlAdapter.Write(nativeNode);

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
}
