using System;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using SharpYaml;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using NativeSerializer = YamlLib.YamlSerializer;
using SharpSerializer = SharpYaml.YamlSerializer;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class TypedPackageBenchmarks
{
    private readonly NativeSerializer native = new NativeSerializer();
    private readonly ISerializer yamlDotNetWriter = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private readonly IDeserializer yamlDotNetReader = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private readonly YamlSerializerOptions sharpOptions = new YamlSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private Settings model = null!;
    private string yaml = null!;
    private string json = null!;

    [GlobalSetup]
    public void Setup()
    {
        model = new Settings
        {
            Name = "demo",
            Port = 8080,
            Tags = new[] { "first", "second", "third" },
            Service = new Service { Host = "localhost", Enabled = true, Retries = 3 },
        };
        yaml = native.Serialize(model);
        json = JsonSerializer.Serialize(model);
        Check(native.Deserialize<Settings>(yaml));
        Check(yamlDotNetReader.Deserialize<Settings>(yaml));
        Check(SharpSerializer.Deserialize<Settings>(yaml, sharpOptions));
        Check(JsonSerializer.Deserialize<Settings>(json));
        Check(native.Deserialize<Settings>(native.Serialize(model)));
        Check(yamlDotNetReader.Deserialize<Settings>(yamlDotNetWriter.Serialize(model)));
        Check(SharpSerializer.Deserialize<Settings>(SharpSerializer.Serialize(model, sharpOptions), sharpOptions));
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("TypedDeserializeYAML")]
    public Settings DeserializeYamlDotNet() => yamlDotNetReader.Deserialize<Settings>(yaml);

    [Benchmark]
    [BenchmarkCategory("TypedDeserializeYAML")]
    public Settings DeserializeSharpYaml() => SharpSerializer.Deserialize<Settings>(yaml, sharpOptions)!;

    [Benchmark]
    [BenchmarkCategory("TypedDeserializeYAML")]
    public Settings DeserializeYamlLib() => native.Deserialize<Settings>(yaml)!;

    [Benchmark]
    [BenchmarkCategory("TypedDeserializeJSON")]
    public Settings DeserializeSystemTextJson() => JsonSerializer.Deserialize<Settings>(json)!;

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("TypedSerializeYAML")]
    public string SerializeYamlDotNet() => yamlDotNetWriter.Serialize(model);

    [Benchmark]
    [BenchmarkCategory("TypedSerializeYAML")]
    public string SerializeSharpYaml() => SharpSerializer.Serialize(model, sharpOptions);

    [Benchmark]
    [BenchmarkCategory("TypedSerializeYAML")]
    public string SerializeYamlLib() => native.Serialize(model);

    [Benchmark]
    [BenchmarkCategory("TypedSerializeJSON")]
    public string SerializeSystemTextJson() => JsonSerializer.Serialize(model);

    private static void Check(Settings? value)
    {
        if (value == null || value.Name != "demo" || value.Port != 8080 ||
            value.Tags == null || value.Tags.Length != 3 || value.Tags[2] != "third" ||
            value.Service == null || value.Service.Host != "localhost" ||
            !value.Service.Enabled || value.Service.Retries != 3)
            throw new InvalidOperationException("Benchmark serializers disagree on the typed model.");
    }

    public sealed class Settings
    {
        public string Name { get; set; } = "";
        public int Port { get; set; }
        public string[] Tags { get; set; } = Array.Empty<string>();
        public Service Service { get; set; } = new Service();
    }

    public sealed class Service
    {
        public string Host { get; set; } = "";
        public bool Enabled { get; set; }
        public int Retries { get; set; }
    }
}
