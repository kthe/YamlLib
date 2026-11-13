using BenchmarkDotNet.Attributes;

[MemoryDiagnoser]
public class SerializerMetadataBenchmarks
{
    private readonly TypedThroughputBenchmarks.Envelope value = new()
    {
        Name = "service", Port = 8080, Enabled = true,
        Items = [new() { Id = 1, Count = 12, Price = 1.5m, Ratio = 0.5, Active = true, Text = "worker" }],
    };

    [Benchmark]
    public string FirstSerialize() => new YamlLib.YamlSerializer().Serialize(value);
}
