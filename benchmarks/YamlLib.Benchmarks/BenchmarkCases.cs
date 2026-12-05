using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.RepresentationModel;

namespace YamlLib.Benchmarks;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class YamlDocumentBenchmarks
{
    [ParamsSource(nameof(Scenarios))]
    public string Scenario { get; set; } = "";

    [ParamsSource(nameof(Sizes))]
    public string Size { get; set; } = "";

    public static IEnumerable<string> Scenarios
    {
        get
        {
            return BenchmarkCorpus.Scenarios;
        }
    }

    public static IEnumerable<string> Sizes
    {
        get
        {
            return BenchmarkCorpus.Sizes;
        }
    }

    private YamlFixture fixture = null!;
    private YamlNode yamlLibDocument = null!;
    private YamlStream yamlDotNetDocument = null!;

    [GlobalSetup]
    public void Setup()
    {
        fixture = BenchmarkCorpus.LoadFixture(Scenario, Size);
        yamlLibDocument = NativeYamlAdapter.Parse(fixture.Yaml);
        yamlDotNetDocument = ParseYamlDotNet(fixture.Yaml);
        var expected = BenchmarkCorpus.FingerprintYamlDotNet(yamlDotNetDocument.Documents[0].RootNode);

        if (NativeYamlAdapter.Fingerprint(yamlLibDocument) != expected)
        {
            throw new InvalidOperationException(
                $"YAML parsers disagree for {fixture.FileName} ({fixture.RawFileSizeBytes} bytes, SHA256 {fixture.Sha256}).");
        }

        var yamlLibOutput = NativeYamlAdapter.Write(yamlLibDocument);
        var yamlDotNetOutput = WriteYamlDotNet(yamlDotNetDocument);
        if (NativeYamlAdapter.Fingerprint(NativeYamlAdapter.Parse(yamlLibOutput)) != expected ||
            BenchmarkCorpus.FingerprintYamlDotNet(ParseYamlDotNet(yamlDotNetOutput).Documents[0].RootNode) != expected)
        {
            throw new InvalidOperationException($"YAML writers changed the shared fixture {fixture.FileName}.");
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Parse")]
    public YamlStream ParseYamlDotNet()
    {
        return ParseYamlDotNet(fixture.Yaml);
    }

    [Benchmark]
    [BenchmarkCategory("Parse")]
    public YamlNode ParseYamlLib()
    {
        return NativeYamlAdapter.Parse(fixture.Yaml);
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Write")]
    public string WriteYamlDotNet()
    {
        return WriteYamlDotNet(yamlDotNetDocument);
    }

    [Benchmark]
    [BenchmarkCategory("Write")]
    public string WriteYamlLib()
    {
        return NativeYamlAdapter.Write(yamlLibDocument);
    }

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
