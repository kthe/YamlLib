using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.RepresentationModel;

namespace YamlForge.Benchmarks;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class YamlDocumentBenchmarks
{
    [ParamsSource(nameof(Scenarios))]
    public string Scenario { get; set; } = "";

    [ParamsSource(nameof(Sizes))]
    public string Size { get; set; } = "";

    public IEnumerable<string> Scenarios => BenchmarkCorpus.Scenarios;
    public IEnumerable<string> Sizes => BenchmarkCorpus.Sizes;

    private YamlFixture fixture = null!;
    private YamlNode yamlForgeDocument = null!;
    private YamlStream yamlDotNetDocument = null!;

    [GlobalSetup]
    public void Setup()
    {
        fixture = BenchmarkCorpus.LoadFixture(Scenario, Size);
        yamlForgeDocument = NativeYamlAdapter.Parse(fixture.Yaml);
        yamlDotNetDocument = ParseYamlDotNet(fixture.Yaml);
        var expected = BenchmarkCorpus.FingerprintYamlDotNet(yamlDotNetDocument.Documents[0].RootNode);

        if (NativeYamlAdapter.Fingerprint(yamlForgeDocument) != expected)
        {
            throw new InvalidOperationException(
                $"YAML parsers disagree for {fixture.FileName} ({fixture.RawFileSizeBytes} bytes, SHA256 {fixture.Sha256}).");
        }

        var yamlForgeOutput = NativeYamlAdapter.Write(yamlForgeDocument);
        var yamlDotNetOutput = WriteYamlDotNet(yamlDotNetDocument);
        if (NativeYamlAdapter.Fingerprint(NativeYamlAdapter.Parse(yamlForgeOutput)) != expected ||
            BenchmarkCorpus.FingerprintYamlDotNet(ParseYamlDotNet(yamlDotNetOutput).Documents[0].RootNode) != expected)
        {
            throw new InvalidOperationException($"YAML writers changed the shared fixture {fixture.FileName}.");
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Parse")]
    public YamlStream ParseYamlDotNet() => ParseYamlDotNet(fixture.Yaml);

    [Benchmark]
    [BenchmarkCategory("Parse")]
    public YamlNode ParseYamlForge() => NativeYamlAdapter.Parse(fixture.Yaml);

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Write")]
    public string WriteYamlDotNet() => WriteYamlDotNet(yamlDotNetDocument);

    [Benchmark]
    [BenchmarkCategory("Write")]
    public string WriteYamlForge() => NativeYamlAdapter.Write(yamlForgeDocument);

    private static YamlStream ParseYamlDotNet(string yaml)
    {
        var stream = new YamlStream();
        using var reader = new StringReader(yaml);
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
