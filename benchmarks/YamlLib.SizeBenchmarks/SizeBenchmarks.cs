using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace YamlLib.SizeBenchmarks;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class SizeBenchmarks
{
    private const int Batch = 8;
    private Fixture fixture = null!;

    [Params("Small", "Medium", "Large")]
    public string Size { get; set; } = "Small";

    [GlobalSetup]
    public void Setup()
    {
        fixture = Fixture.Get(Size);
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Read")]
    public Settings? ReadYamlLib()
    {
        Settings? value = null;
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Native.Deserialize<Settings>(fixture.Yaml);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Read")]
    public Settings? ReadYamlLibGenerated()
    {
        Settings? value = null;
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Generated.Deserialize<Settings>(fixture.Yaml);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Read")]
    public Settings? ReadYamlDotNet()
    {
        Settings? value = null;
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Reader.Deserialize<Settings>(fixture.Yaml);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Read")]
    public Settings? ReadJson()
    {
        Settings? value = null;
        for (var i = 0; i < Batch; i++)
        {
            value = JsonSerializer.Deserialize<Settings>(fixture.Json, fixture.JsonOptions);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Read")]
    public Settings? ReadJsonGenerated()
    {
        Settings? value = null;
        for (var i = 0; i < Batch; i++)
        {
            value = JsonSerializer.Deserialize(fixture.Json, JsonBenchmarkContext.Default.Settings);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Write")]
    public string WriteYamlLib()
    {
        var value = "";
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Native.Serialize(fixture.Model);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Write")]
    public string WriteYamlLibGenerated()
    {
        var value = "";
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Generated.Serialize(fixture.Model);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Write")]
    public string WriteYamlDotNet()
    {
        var value = "";
        for (var i = 0; i < Batch; i++)
        {
            value = fixture.Writer.Serialize(fixture.Model);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Write")]
    public string WriteJson()
    {
        var value = "";
        for (var i = 0; i < Batch; i++)
        {
            value = JsonSerializer.Serialize(fixture.Model, fixture.JsonOptions);
        }

        return value;
    }

    [Benchmark(OperationsPerInvoke = Batch), BenchmarkCategory("Write")]
    public string WriteJsonGenerated()
    {
        var value = "";
        for (var i = 0; i < Batch; i++)
        {
            value = JsonSerializer.Serialize(fixture.Model, JsonBenchmarkContext.Default.Settings);
        }

        return value;
    }
}

public sealed class Settings
{
    public string Name { get; set; } = "mixed-settings";
    public int Port { get; set; } = 8080;
    public bool Enabled { get; set; } = true;
    public string? Optional
    {
        get; set;
    }
    public Entry[] Items { get; set; } = [];
}

public sealed class Entry
{
    public int Id
    {
        get; set;
    }
    public long Count
    {
        get; set;
    }
    public decimal Price
    {
        get; set;
    }
    public double Ratio
    {
        get; set;
    }
    public bool Active
    {
        get; set;
    }
    public string Text { get; set; } = "";
    public string? Note
    {
        get; set;
    }
}

[YamlLib.YamlSerializable(typeof(Settings))]
internal partial class SizeBenchmarkContext : YamlSerializerContext;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Settings))]
internal partial class JsonBenchmarkContext : JsonSerializerContext;

internal sealed class Fixture
{
    private static readonly ConcurrentDictionary<string, Fixture> Cache = new();
    public YamlLib.YamlSerializer Native { get; } = new();
    public YamlLib.YamlSerializer Generated
    {
        get;
    } = new(new YamlSerializerOptions
    {
        TypeInfoResolver = new SizeBenchmarkContext(),
        RequireGeneratedTypes = true,
    });
    public ISerializer Writer
    {
        get;
    } = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).DisableAliases().Build();
    public IDeserializer Reader
    {
        get;
    } = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance).Build();
    public JsonSerializerOptions JsonOptions { get; } = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    public Settings Model
    {
        get;
    }
    public string Yaml
    {
        get;
    }
    public string Json
    {
        get;
    }

    public static Fixture Get(string size)
    {
        return Cache.GetOrAdd(size, name => new Fixture(name));
    }

    private Fixture(string size)
    {
        var (bytes, count) = size switch
        {
            "Small" => (768, 2),
            "Medium" => (4 * 1024, 16),
            "Large" => (256 * 1024, 1024),
            _ => throw new ArgumentOutOfRangeException(nameof(size)),
        };
        Model = new Settings
        {

            Items = [.. Enumerable.Range(0, count).Select(i => new Entry
            {
                Id = i - 1,
                Count = 5_000_000_000L + i,
                Price = 12.75m + i,
                Ratio = 0.125 + i,
                Active = (i & 1) == 0,
                Text = $"worker-{i}: ready # café\\path\nnext line",
                Note = i % 3 == 0 ? null : "note-" + i.ToString(CultureInfo.InvariantCulture),
            })],
        };
        var original = CanonicalYaml();
        var padding = bytes - Encoding.UTF8.GetByteCount(original);
        if (padding < 0)
        {
            throw new InvalidOperationException($"{size} model exceeds {bytes} bytes.");
        }
        // Spread the extra text across every record, rather than one giant string.
        for (var i = 0; i < count; i++)
        {
            Model.Items[i].Text += new string('x', padding / count + (i < padding % count ? 1 : 0));
        }

        Yaml = CanonicalYaml();
        Json = JsonSerializer.Serialize(Model, JsonOptions);
        if (Encoding.UTF8.GetByteCount(Yaml) != bytes)
        {
            throw new InvalidOperationException("Payload must have the exact advertised UTF-8 byte count.");
        }

        Check(Native.Deserialize<Settings>(Yaml));
        Check(Generated.Deserialize<Settings>(Yaml));
        Check(Reader.Deserialize<Settings>(Yaml));
        Check(JsonSerializer.Deserialize<Settings>(Json, JsonOptions));
        Check(JsonSerializer.Deserialize(Json, JsonBenchmarkContext.Default.Settings));
        // Every YAML reader must accept every YAML writer's output without changing any value.
        foreach (var output in new[] { Native.Serialize(Model), Generated.Serialize(Model), Writer.Serialize(Model) })
        {
            Check(Native.Deserialize<Settings>(output));
            Check(Generated.Deserialize<Settings>(output));
            Check(Reader.Deserialize<Settings>(output));
        }
        if (Native.Serialize(Model) != Generated.Serialize(Model))
        {
            throw new InvalidOperationException("Runtime and source-generated YAML output must be identical.");
        }
        if (JsonSerializer.Serialize(Model, JsonOptions) !=
            JsonSerializer.Serialize(Model, JsonBenchmarkContext.Default.Settings))
        {
            throw new InvalidOperationException("Runtime and source-generated JSON output must be identical.");
        }

        var directory = Environment.GetEnvironmentVariable("YAMLLIB_SIZE_FIXTURES");
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, size + ".yaml"), Yaml, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(directory, size + ".json"), Json, new UTF8Encoding(false));
            PerformanceReport.WriteVersions(directory);
        }
    }

    private string CanonicalYaml()
    {
        return Writer.Serialize(Model).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private void Check(Settings? actual)
    {
        if (JsonSerializer.Serialize(actual, JsonOptions) != Json)
        {
            throw new InvalidOperationException("A serializer changed one or more mixed-type values.");
        }
    }
}
