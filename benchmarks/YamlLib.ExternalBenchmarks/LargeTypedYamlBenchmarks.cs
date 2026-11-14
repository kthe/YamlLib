using System.Globalization;
using System.Text;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using YamlDotNet.Serialization.Converters;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class LargeTypedYamlBenchmarks
{
    private static readonly ISerializer YamlDotNetSerializer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull)
        .WithTypeConverter(new DateTimeOffsetConverter())
        .Build();
    private static readonly IDeserializer YamlDotNetDeserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithTypeConverter(new DateTimeOffsetConverter())
        .Build();

    private string yaml = null!;
    private LargeDocument document = null!;
    private YamlLib.YamlSerializer yamlLib = null!;

    [Params(16, 64, 128)]
    public int TargetMiB { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var directory = Path.Combine(LargeDocumentGenerator.FindRepositoryRoot(), "artifacts", "public-benchmark-data", "large-typed-yaml");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"typed-{TargetMiB}mib.yml");
        document = LargeDocumentGenerator.Create(TargetMiB, path);
        yaml = File.ReadAllText(path, Encoding.UTF8);

        yamlLib = new YamlLib.YamlSerializer(new YamlLib.YamlSerializerOptions
        {
            OmitNullValues = true,
            MaxInputLength = int.MaxValue,
            MaxDepth = 128
        });

        var yamlLibRoundTrip = yamlLib.Deserialize<LargeDocument>(yaml)
            ?? throw new InvalidOperationException("YamlLib returned an empty large document.");
        var yamlDotNetRoundTrip = YamlDotNetDeserializer.Deserialize<LargeDocument>(yaml)
            ?? throw new InvalidOperationException("YamlDotNet returned an empty large document.");

        var yamlLibOutput = yamlLib.Serialize(document);
        var yamlDotNetOutput = YamlDotNetSerializer.Serialize(document);
        var yamlLibOwnRoundTrip = yamlLib.Deserialize<LargeDocument>(yamlLibOutput)
            ?? throw new InvalidOperationException("YamlLib could not read its own output.");
        var yamlLibOtherRoundTrip = yamlLib.Deserialize<LargeDocument>(yamlDotNetOutput)
            ?? throw new InvalidOperationException("YamlLib could not read YamlDotNet output.");
        var yamlDotNetOwnRoundTrip = YamlDotNetDeserializer.Deserialize<LargeDocument>(yamlDotNetOutput)
            ?? throw new InvalidOperationException("YamlDotNet could not read its own output.");
        var yamlDotNetOtherRoundTrip = YamlDotNetDeserializer.Deserialize<LargeDocument>(yamlLibOutput)
            ?? throw new InvalidOperationException("YamlDotNet could not read YamlLib output.");

        if (!LargeDocumentComparer.Equivalent(document, yamlLibRoundTrip) ||
            !LargeDocumentComparer.Equivalent(document, yamlDotNetRoundTrip) ||
            !LargeDocumentComparer.Equivalent(document, yamlLibOwnRoundTrip) ||
            !LargeDocumentComparer.Equivalent(document, yamlLibOtherRoundTrip) ||
            !LargeDocumentComparer.Equivalent(document, yamlDotNetOwnRoundTrip) ||
            !LargeDocumentComparer.Equivalent(document, yamlDotNetOtherRoundTrip))
        {
            throw new InvalidOperationException("The typed YAML serializers did not preserve equivalent data across round trips.");
        }
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Deserialize")]
    public LargeDocument DeserializeYamlDotNet() => YamlDotNetDeserializer.Deserialize<LargeDocument>(yaml)!;

    [Benchmark]
    [BenchmarkCategory("Deserialize")]
    public LargeDocument DeserializeYamlLib() => yamlLib.Deserialize<LargeDocument>(yaml)!;

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Serialize")]
    public string SerializeYamlDotNet() => YamlDotNetSerializer.Serialize(document);

    [Benchmark]
    [BenchmarkCategory("Serialize")]
    public string SerializeYamlLib() => yamlLib.Serialize(document);
}

internal static class LargeDocumentComparer
{
    public static bool Equivalent(LargeDocument left, LargeDocument right)
    {
        if (left.SchemaVersion != right.SchemaVersion || left.GeneratedAt != right.GeneratedAt ||
            left.Source != right.Source || left.Records.Count != right.Records.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Records.Count; i++)
        {
            var a = left.Records[i];
            var b = right.Records[i];
            if (a.Id != b.Id || a.Name != b.Name || a.State != b.State || a.CreatedAt != b.CreatedAt ||
                a.ExpiresAt != b.ExpiresAt || a.Price != b.Price || a.Ratio != b.Ratio ||
                a.Enabled != b.Enabled || a.CorrelationId != b.CorrelationId ||
                !DictionaryEquals(a.Labels, b.Labels) || !DictionaryEquals(a.Counters, b.Counters) ||
                a.Details.Category != b.Details.Category || a.Details.Priority != b.Details.Priority ||
                a.Details.OptionalCode != b.Details.OptionalCode ||
                !a.Details.Samples.SequenceEqual(b.Details.Samples) ||
                !DictionaryEquals(a.Details.Annotations, b.Details.Annotations))
            {
                return false;
            }
        }

        return true;
    }

    private static bool DictionaryEquals<T>(Dictionary<string, T> left, Dictionary<string, T> right) =>
        left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out var value) && EqualityComparer<T>.Default.Equals(pair.Value, value));
}

internal static class LargeDocumentGenerator
{
    private const int MaximumYamlBytes = 180 * 1024 * 1024;

    public static LargeDocument Create(int targetMiB, string outputPath)
    {
        if (targetMiB is < 1 or > 170)
        {
            throw new ArgumentOutOfRangeException(nameof(targetMiB), "Choose a target from 1 to 170 MiB to stay below the 180 MiB safety limit.");
        }

        var payload = new string('x', 3072);
        var singleRecord = CreateRecord(0, payload);
        var oneRecordYaml = YamlDotNetSerializerForSizing.Serialize(new LargeDocument { Records = [singleRecord] });
        var estimatedRecordBytes = Encoding.UTF8.GetByteCount(oneRecordYaml) - Encoding.UTF8.GetByteCount("records:\n");
        var estimatedCount = Math.Max(1, (targetMiB * 1024L * 1024L) / Math.Max(1, estimatedRecordBytes));
        var records = new List<LargeRecord>(checked((int)estimatedCount));
        for (var i = 0; i < estimatedCount; i++)
        {
            records.Add(CreateRecord(i, payload));
        }

        var document = new LargeDocument
        {
            SchemaVersion = 1,
            GeneratedAt = new DateTimeOffset(2026, 11, 14, 12, 0, 0, TimeSpan.Zero),
            Source = "YamlLib dynamically generated typed benchmark corpus",
            Records = records
        };
        var yaml = YamlDotNetSerializerForSizing.Serialize(document);
        var bytes = Encoding.UTF8.GetByteCount(yaml);
        if (bytes >= MaximumYamlBytes)
        {
            throw new InvalidOperationException($"Generated YAML is {bytes:N0} bytes; limit is {MaximumYamlBytes:N0} bytes.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        File.WriteAllText(outputPath, yaml, new UTF8Encoding(false));
        File.WriteAllText(outputPath + ".json", JsonSerializer.Serialize(new
        {
            targetMiB,
            actualBytes = bytes,
            actualMiB = Math.Round(bytes / 1024d / 1024d, 3),
            recordCount = records.Count,
            generatedAt = document.GeneratedAt,
            modelTypes = new[] { "enum", "Dictionary<string,string>", "Dictionary<string,long>", "DateTime", "DateTimeOffset?", "decimal", "double", "Guid", "nested object", "List<int>" }
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Generated {outputPath}: {bytes:N0} bytes ({bytes / 1024d / 1024d:F1} MiB), {records.Count:N0} typed records.");
        return document;
    }

    public static string FindRepositoryRoot()
    {
        foreach (var startingPath in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(startingPath);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "YamlLib.slnx")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root containing YamlLib.slnx.");
    }

    private static LargeRecord CreateRecord(int index, string payload) => new()
    {
        Id = index + 1,
        Name = $"resource-{index + 1:D8}",
        State = (ResourceState)(index % Enum.GetValues<ResourceState>().Length),
        CreatedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(index),
        ExpiresAt = index % 7 == 0 ? null : new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(index),
        Price = 1234.5678m + index,
        Ratio = (index % 1000) / 1000d,
        Enabled = index % 2 == 0,
        CorrelationId = GuidFromIndex(index),
        Labels = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["team"] = $"team-{index % 23:D2}",
            ["region"] = index % 2 == 0 ? "north-europe" : "west-europe",
            ["description"] = payload
        },
        Counters = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["attempts"] = index % 5,
            ["bytes"] = 1024L + index * 17L,
            ["sequence"] = index
        },
        Details = new ResourceDetails
        {
            Category = index % 3 == 0 ? "compute" : "configuration",
            Priority = (short)(index % 10),
            OptionalCode = index % 11 == 0 ? null : (uint)(100_000 + index),
            Samples = [index, index + 1, index + 2],
            Annotations = new Dictionary<string, string>
            {
                ["owner"] = $"owner-{index % 41:D2}",
                ["checksum"] = (index * 7919L).ToString("X", CultureInfo.InvariantCulture)
            }
        }
    };

    private static Guid GuidFromIndex(int index)
    {
        Span<byte> bytes = stackalloc byte[16];
        BitConverter.TryWriteBytes(bytes, index);
        BitConverter.TryWriteBytes(bytes[8..], (long)index * 7919);
        return new Guid(bytes);
    }

    private static readonly ISerializer YamlDotNetSerializerForSizing = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull)
        .WithTypeConverter(new DateTimeOffsetConverter())
        .Build();
}

public sealed class LargeDocument
{
    public int SchemaVersion { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
    public string Source { get; set; } = "";
    public List<LargeRecord> Records { get; set; } = [];
}

public sealed class LargeRecord
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ResourceState State { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public decimal Price { get; set; }
    public double Ratio { get; set; }
    public bool Enabled { get; set; }
    public Guid CorrelationId { get; set; }
    public Dictionary<string, string> Labels { get; set; } = [];
    public Dictionary<string, long> Counters { get; set; } = [];
    public ResourceDetails Details { get; set; } = new();
}

public sealed class ResourceDetails
{
    public string Category { get; set; } = "";
    public short Priority { get; set; }
    public uint? OptionalCode { get; set; }
    public List<int> Samples { get; set; } = [];
    public Dictionary<string, string> Annotations { get; set; } = [];
}

public enum ResourceState
{
    Pending,
    Active,
    Suspended,
    Archived
}
