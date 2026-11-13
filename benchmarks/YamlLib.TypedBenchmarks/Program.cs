using System.Reflection;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

BenchmarkSwitcher.FromAssembly(typeof(TypedThroughputBenchmarks).Assembly).Run(args);

[MemoryDiagnoser]
public class TypedThroughputBenchmarks
{
    private readonly YamlLib.YamlSerializer native = new();
    private readonly ISerializer yamlWriter = new SerializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private readonly IDeserializer yamlReader = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    private readonly JsonSerializerOptions jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private Envelope model = null!;
    private string yaml = null!;
    private string json = null!;

    internal Envelope Model => model;
    internal string YamlText => yaml;

    [Params("Small", "Records", "Text")]
    public string Shape { get; set; } = "Small";

    [GlobalSetup]
    public void Setup()
    {
        var count = Shape == "Records" ? 32 : 1;
        model = new Envelope
        {
            Name = "service", Port = 8080, Enabled = true,
            Items = Enumerable.Range(0, count).Select(i => new Item
            {
                Id = i, Count = 100L + i, Price = 12.75m + i, Ratio = 0.5 + i,
                Active = (i & 1) == 0,
                Text = Shape == "Text" ? string.Concat(Enumerable.Repeat("quoted \"text\" : # café 日本語\nnext line\t\\\n", 80)) : "worker-" + i,
            }).ToArray(),
        };
        yaml = native.Serialize(model);
        json = JsonSerializer.Serialize(model, jsonOptions);
        Check(native.Deserialize<Envelope>(yaml));
        Check(yamlReader.Deserialize<Envelope>(yaml));
        Check(JsonSerializer.Deserialize<Envelope>(json, jsonOptions));
        Check(yamlReader.Deserialize<Envelope>(native.Serialize(model)));
        Check(yamlReader.Deserialize<Envelope>(yamlWriter.Serialize(model)));
        var assembly = typeof(JsonSerializer).Assembly;
        Console.WriteLine($"JSON: {assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion} @ {assembly.Location}");
    }

    private void Check(Envelope? value)
    {
        if (JsonSerializer.Serialize(value, jsonOptions) != json)
            throw new InvalidOperationException("Serializers disagree on the full model.");
    }

    [Benchmark] public Envelope? ReadYamlLib() => native.Deserialize<Envelope>(yaml);
    [Benchmark] public Envelope? ReadYamlDotNet() => yamlReader.Deserialize<Envelope>(yaml);
    [Benchmark] public Envelope? ReadJson() => JsonSerializer.Deserialize<Envelope>(json, jsonOptions);
    [Benchmark] public string WriteYamlLib() => native.Serialize(model);
    [Benchmark] public string WriteYamlDotNet() => yamlWriter.Serialize(model);
    [Benchmark] public string WriteJson() => JsonSerializer.Serialize(model, jsonOptions);

    public sealed class Envelope
    {
        public string Name { get; set; } = "";
        public int Port { get; set; }
        public bool Enabled { get; set; }
        public Item[] Items { get; set; } = [];
    }

    public sealed class Item
    {
        public int Id { get; set; }
        public long Count { get; set; }
        public decimal Price { get; set; }
        public double Ratio { get; set; }
        public bool Active { get; set; }
        public string Text { get; set; } = "";
    }
}
