using System.Security.Cryptography;
using System.Text;
using YamlDotNet.RepresentationModel;
using YamlDotNet.Serialization;

namespace YamlLib.Benchmarks;

internal sealed record YamlFixture(
    string Scenario,
    string Size,
    int Items,
    string FileName,
    string Yaml,
    int RawFileSizeBytes,
    string Sha256);

internal static class BenchmarkCorpus
{
    public static string DefaultDataDirectory
    {
        get;
    } =
        Path.Combine(Path.GetTempPath(), "yamllib-perf");
    public static readonly string[] Scenarios = ["Minimal", "AppSettings", "Services", "TypedValues", "ISA95-B2MML"];
    public static readonly string[] Sizes = ["Small", "Medium", "Large"];
    private static readonly int[] ItemCounts = [1, 10, 50];

    private static readonly ISerializer YamlSerializer = new SerializerBuilder().Build();
    private static readonly string[] ScalarStrings = ["plain text", "true", "null", "contains: punctuation"];
    private static readonly bool[] BooleanValues = [true, false];
    private static readonly string[] Tags = ["yaml", "benchmark", "services"];

    public static string GetDataDirectory()
    {
        var directory = Environment.GetEnvironmentVariable("YAMLLIB_BENCHMARK_DATA");
        return string.IsNullOrWhiteSpace(directory) ? DefaultDataDirectory : directory;
    }

    public static int GetItemCount(string size)
    {
        return size switch
        {
            "Small" => ItemCounts[0],
            "Medium" => ItemCounts[1],
            "Large" => ItemCounts[2],
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown YAML corpus size.")
        };
    }

    public static object CreateModel(string scenario, int items)
    {
        return scenario switch
        {
            "Minimal" => CreateMinimal(items),
            "AppSettings" => CreateAppSettings(items),
            "Services" => CreateServices(items),
            "TypedValues" => CreateTypedValues(items),
            "ISA95-B2MML" => CreateProductionSchedule(items),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown YAML corpus scenario.")
        };
    }

    public static string GetFileName(string scenario, string size)
    {
        if (!Scenarios.Contains(scenario, StringComparer.Ordinal) ||
            !Sizes.Contains(size, StringComparer.Ordinal))
        {
            throw new ArgumentOutOfRangeException(nameof(scenario), $"{scenario}/{size} is not in the shared YAML corpus.");
        }

        return $"{scenario.ToLowerInvariant()}-{size.ToLowerInvariant()}.yaml";
    }

    public static void GenerateSharedCorpus(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        var lines = new List<string>
        {
            "# Shared YAML benchmark corpus v1",
            "Scenario\tSize\tItems\tFile\tBytes\tSHA256"
        };

        foreach (var scenario in Scenarios)
        {
            foreach (var size in Sizes)
            {
                var fileName = GetFileName(scenario, size);
                var yaml = YamlSerializer.Serialize(CreateModel(scenario, GetItemCount(size)));
                var bytes = utf8.GetBytes(yaml);
                File.WriteAllBytes(Path.Combine(directory, fileName), bytes);
                lines.Add(string.Join('\t',
                    scenario,
                    size,
                    GetItemCount(size),
                    fileName,
                    bytes.Length,
                    Hash(bytes)));
            }
        }

        File.WriteAllLines(Path.Combine(directory, "manifest.tsv"), lines, utf8);
    }

    public static YamlFixture LoadFixture(string scenario, string size)
    {
        var directory = GetDataDirectory();
        var manifestPath = Path.Combine(directory, "manifest.tsv");
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException(
                $"Shared YAML corpus manifest not found at '{manifestPath}'. Run tools\\Generate-Shared-YamlCorpus.ps1 first.",
                manifestPath);
        }

        var entries = ReadManifestEntries(manifestPath);
        var entry = entries.SingleOrDefault(item =>
            item.Scenario.Equals(scenario, StringComparison.Ordinal) &&
            item.Size.Equals(size, StringComparison.Ordinal)) ?? throw new InvalidDataException($"No shared YAML fixture is recorded for {scenario}/{size} in '{manifestPath}'.");
        var filePath = Path.Combine(directory, entry.FileName);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Shared YAML fixture is missing: '{filePath}'.", filePath);
        }

        var bytes = File.ReadAllBytes(filePath);
        var actualHash = Hash(bytes);
        if (bytes.Length != entry.Bytes || !actualHash.Equals(entry.Sha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Shared YAML fixture '{filePath}' differs from manifest.tsv (expected {entry.Bytes} bytes/{entry.Sha256}, " +
                $"found {bytes.Length} bytes/{actualHash}). Regenerate the shared corpus.");
        }

        return new YamlFixture(
            scenario,
            size,
            entry.Items,
            entry.FileName,
            new UTF8Encoding(false, true).GetString(bytes),
            bytes.Length,
            actualHash);
    }

    public static void WriteManifest(TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var directory = Environment.GetEnvironmentVariable("YAMLLIB_BENCHMARK_DATA");
        if (string.IsNullOrWhiteSpace(directory))
        {
            directory = DefaultDataDirectory;
        }

        var manifestPath = Path.Combine(directory, "manifest.tsv");
        foreach (var entry in ReadManifestEntries(manifestPath))
        {
            _ = LoadFixture(entry.Scenario, entry.Size);
        }

        writer.Write(File.ReadAllText(manifestPath, Encoding.UTF8));
    }

    private static List<ManifestEntry> ReadManifestEntries(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException($"Shared YAML corpus manifest not found: '{manifestPath}'.", manifestPath);
        }

        var lines = File.ReadAllLines(manifestPath, Encoding.UTF8);
        if (lines.Length < 2 ||
            lines[0] != "# Shared YAML benchmark corpus v1" ||
            lines[1] != "Scenario\tSize\tItems\tFile\tBytes\tSHA256")
        {
            throw new InvalidDataException($"Shared YAML corpus manifest has an invalid header: '{manifestPath}'.");
        }

        var entries = new List<ManifestEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 2; index < lines.Length; index++)
        {
            if (string.IsNullOrWhiteSpace(lines[index]))
            {
                throw new InvalidDataException($"Unexpected blank row in shared YAML corpus manifest: '{manifestPath}'.");
            }

            var fields = lines[index].Split('\t');
            if (fields.Length != 6 ||
                !int.TryParse(fields[2], out var items) ||
                !int.TryParse(fields[4], out var bytes) ||
                !fields[5].All(Uri.IsHexDigit))
            {
                throw new InvalidDataException($"Invalid shared YAML corpus manifest row {index + 1}: '{lines[index]}'.");
            }

            var expectedItems = GetItemCount(fields[1]);
            var expectedFile = GetFileName(fields[0], fields[1]);
            if (items != expectedItems || fields[3] != expectedFile || bytes <= 0 || fields[5].Length != 64)
            {
                throw new InvalidDataException($"Unexpected shared YAML corpus metadata in row {index + 1}: '{lines[index]}'.");
            }

            if (!seen.Add($"{fields[0]}|{fields[1]}"))
            {
                throw new InvalidDataException($"Duplicate shared YAML corpus entry: {fields[0]}/{fields[1]}.");
            }

            entries.Add(new ManifestEntry(fields[0], fields[1], items, fields[3], bytes, fields[5]));
        }

        if (entries.Count != Scenarios.Length * Sizes.Length)
        {
            throw new InvalidDataException(
                $"Expected {Scenarios.Length * Sizes.Length} shared YAML fixtures in '{manifestPath}', found {entries.Count}.");
        }

        return entries;
    }

    private static string Hash(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static string FingerprintYamlDotNet(YamlDotNet.RepresentationModel.YamlNode node)
    {
        var builder = new StringBuilder();
        AppendYamlDotNet(node, builder);
        return Digest(builder);
    }

    public static void AppendMappingStart(StringBuilder builder, int count)
    {
        builder.Append('M').Append(count).Append('{');
    }

    public static void AppendMappingKey(StringBuilder builder, string key)
    {
        builder.Append('K').Append(key.Length).Append(':').Append(key);
    }

    public static void AppendMappingEnd(StringBuilder builder)
    {
        builder.Append('}');
    }

    public static void AppendSequenceStart(StringBuilder builder, int count)
    {
        builder.Append('A').Append(count).Append('[');
    }

    public static void AppendSequenceEnd(StringBuilder builder)
    {
        builder.Append(']');
    }

    public static void AppendScalar(StringBuilder builder, string? value)
    {
        builder.Append('S').Append(value?.Length ?? -1).Append(':').Append(value);
    }

    public static string Digest(StringBuilder builder)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static void AppendYamlDotNet(YamlDotNet.RepresentationModel.YamlNode node, StringBuilder builder)
    {
        switch (node)
        {
            case YamlMappingNode mapping:
                var children = mapping.Children
                    .Select(pair => (Key: pair.Key as YamlScalarNode, pair.Value))
                    .OrderBy(pair => pair.Key?.Value, StringComparer.Ordinal)
                    .ToArray();
                if (children.Any(child => child.Key is null))
                {
                    throw new InvalidOperationException("The shared benchmark corpus requires scalar mapping keys.");
                }

                AppendMappingStart(builder, children.Length);
                foreach (var (Key, Value) in children)
                {
                    AppendMappingKey(builder, Key!.Value ?? "");
                    AppendYamlDotNet(Value, builder);
                }

                AppendMappingEnd(builder);
                break;
            case YamlSequenceNode sequence:
                AppendSequenceStart(builder, sequence.Children.Count);
                foreach (var child in sequence.Children)
                {
                    AppendYamlDotNet(child, builder);
                }

                AppendSequenceEnd(builder);
                break;
            case YamlScalarNode scalar:
                AppendScalar(
                    builder,
                    IsYamlDotNetNull(scalar)
                        ? null
                        : scalar.Value);
                break;
            default:
                throw new InvalidOperationException($"Unsupported YAML node {node.GetType().Name} in benchmark corpus.");
        }
    }

    private static bool IsYamlDotNetNull(YamlScalarNode scalar)
    {
        var tag = scalar.Tag.ToString();
        if (tag.Length > 0 && tag is not "?" and not "!")
        {
            return tag is "!!null" or "tag:yaml.org,2002:null" or "!<tag:yaml.org,2002:null>";
        }

        return scalar.Style == YamlDotNet.Core.ScalarStyle.Plain &&
               (string.IsNullOrEmpty(scalar.Value) || scalar.Value is "~" or "null" or "Null" or "NULL");
    }

    private static Dictionary<string, object?> CreateServices(int count)
    {
        var application = Map(
            ("Name", "YAML performance corpus"),
            ("Environment", "Benchmark"),
            ("Enabled", true),
            ("Port", 8080),
            ("TimeoutSeconds", 12.5),
            ("Tags", Tags));
        var services = Enumerable.Range(0, count)
            .Select(index => (object?)Map(
                ("Name", $"service-{index:D4}"),
                ("Host", $"service-{index:D4}.example.test"),
                ("Port", 5000 + index),
                ("Enabled", index % 2 == 0),
                ("Tags", new[] { "production", index % 2 == 0 ? "primary" : "secondary" })))
            .ToArray();
        var featureFlags = Map(
            ("UseCache", true),
            ("UseCompression", false),
            ("Rollout", 0.75));

        return Map(
            ("Application", application),
            ("Services", services),
            ("FeatureFlags", featureFlags));
    }

    private static Dictionary<string, object?> CreateMinimal(int endpointCount)
    {
        return Map(
            ("Name", "minimal-api"),
            ("Port", 8080),
            ("Enabled", true),
            ("Endpoints", Enumerable.Range(0, endpointCount)
                .Select(index => (object?)Map(
                    ("Path", $"/api/v{index + 1}"),
                    ("Method", index % 2 == 0 ? "GET" : "POST")))
                .ToArray()));
    }

    private static Dictionary<string, object?> CreateAppSettings(int workerCount)
    {
        return Map(
            ("AllowedHosts", "*"),
            ("Application", Map(
                ("Name", "Orders.Api"),
                ("Environment", "Production"),
                ("PublicUrl", "https://orders.example.test"))),
            ("ConnectionStrings", Map(
                ("Primary", "Server=db.example.test;Database=Orders;Integrated Security=true"),
                ("ReadOnly", "Server=read.example.test;Database=Orders;Integrated Security=true"))),
            ("Logging", Map(
                ("LogLevel", Map(
                    ("Default", "Information"),
                    ("Microsoft.AspNetCore", "Warning"))))),
            ("Kestrel", Map(
                ("Endpoints", Map(
                    ("Http", Map(
                        ("Url", "http://0.0.0.0:8080"),
                        ("Protocols", "Http1AndHttp2"))))))),
            ("FeatureManagement", Map(
                ("NewCheckout", true),
                ("BackgroundReconciliation", false))),
            ("HealthChecks", Map(
                ("Enabled", true),
                ("Path", "/health/ready"),
                ("TimeoutSeconds", 3))),
            ("Workers", Enumerable.Range(0, workerCount)
                .Select(index => (object?)Map(
                    ("Name", $"worker-{index:D3}"),
                    ("Queue", index % 2 == 0 ? "orders" : "notifications"),
                    ("Concurrency", 4 + index % 8),
                    ("Enabled", index % 5 != 0)))
                .ToArray()));
    }

    private static Dictionary<string, object?> CreateTypedValues(int recordCount)
    {
        return Map(
            ("NullValue", null),
            ("BooleanValues", BooleanValues),
            ("IntegerValues", new[] { int.MinValue, -1, 0, 1, int.MaxValue }),
            ("FloatingPointValues", new[] { 0.0, -12.5, 1.25e-3, 1.0e6 }),
            ("StringValues", ScalarStrings),
            ("Unicode", "café 東京 😀"),
            ("Records", Enumerable.Range(0, recordCount)
                .Select(index => (object?)Map(
                    ("Id", index + 1),
                    ("Name", $"record-{index:D4}"),
                    ("Enabled", index % 2 == 0),
                    ("OptionalValue", index % 3 == 0 ? null : $"value-{index}"),
                    ("Measurements", new[] { index * 0.5, index * 1.25 })))
                .ToArray()));
    }

    private static Dictionary<string, object?> CreateProductionSchedule(int requestCount)
    {
        var schedule = Map(
            ("ID", "PS-2026-10-16-001"),
            ("Description", "Synthetic ISA-95 B2MML production schedule benchmark corpus"),
            ("PublishedDate", "2026-10-16T08:00:00Z"),
            ("Site", Map(("ID", "SITE-01"), ("Name", "Example Manufacturing Site"))),
            ("ProductionRequest", Enumerable.Range(0, requestCount)
                .Select(requestIndex => (object?)CreateProductionRequest(requestIndex))
                .ToArray()));
        return Map(("ProductionSchedule", schedule));
    }

    private static Dictionary<string, object?> CreateProductionRequest(int requestIndex)
    {
        var requestId = $"PR-{requestIndex + 1:D5}";
        return Map(
            ("ID", requestId),
            ("Description", $"Production request {requestIndex + 1}"),
            ("ProductProductionRuleID", $"RULE-{requestIndex % 12 + 1:D3}"),
            ("ProductDefinitionID", $"PRODUCT-{requestIndex % 20 + 1:D4}"),
            ("StartTime", $"2026-10-{requestIndex % 28 + 1:D2}T08:00:00Z"),
            ("EndTime", $"2026-10-{requestIndex % 28 + 1:D2}T16:00:00Z"),
            ("Quantity", Map(("Value", 100 + requestIndex % 900), ("UnitOfMeasure", "EA"))),
            ("SegmentRequirement", Enumerable.Range(0, 3)
                .Select(segmentIndex => (object?)CreateSegmentRequirement(requestIndex, segmentIndex))
                .ToArray()));
    }

    private static Dictionary<string, object?> CreateSegmentRequirement(int requestIndex, int segmentIndex)
    {
        var requestId = $"PR-{requestIndex + 1:D5}";
        var segmentId = $"SEG-{segmentIndex + 1:D2}";
        return Map(
            ("ID", $"{requestId}-{segmentId}"),
            ("Description", $"Process segment {segmentIndex + 1} for {requestId}"),
            ("ProcessSegmentID", $"PROCESS-{segmentIndex + 1:D3}"),
            ("Duration", Map(("Value", 15 + segmentIndex * 5), ("UnitOfMeasure", "min"))),
            ("EquipmentRequirement", new object[]
            {
                Map(
                    ("ID", $"ER-{requestIndex + 1:D5}-{segmentIndex + 1:D2}"),
                    ("EquipmentClassID", segmentIndex switch
                    {
                        0 => "MIXER",
                        1 => "FILLER",
                        _ => "PACKER"
                    }),
                    ("EquipmentLevel", Map(("EquipmentLevel", "Unit"), ("Value", $"UNIT-{requestIndex % 8 + 1:D2}"))))
            }),
            ("PersonnelRequirement", new object[]
            {
                Map(
                    ("ID", $"PER-{requestIndex + 1:D5}-{segmentIndex + 1:D2}"),
                    ("PersonnelClassID", segmentIndex == 0 ? "OPERATOR" : "TECHNICIAN"),
                    ("Quantity", Map(("Value", 1), ("UnitOfMeasure", "person"))))
            }),
            ("MaterialProducedRequirement", new object[]
            {
                Map(
                    ("ID", $"MPR-{requestIndex + 1:D5}-{segmentIndex + 1:D2}"),
                    ("MaterialDefinitionID", $"PRODUCT-{requestIndex % 20 + 1:D4}"),
                    ("Quantity", Map(("Value", 100 + requestIndex % 900), ("UnitOfMeasure", "EA"))))
            }),
            ("MaterialConsumedRequirement", new object[]
            {
                Map(
                    ("ID", $"MCR-{requestIndex + 1:D5}-{segmentIndex + 1:D2}-01"),
                    ("MaterialDefinitionID", $"RAW-{requestIndex % 15 + 1:D4}"),
                    ("Quantity", Map(("Value", 25 + segmentIndex), ("UnitOfMeasure", "kg")))),
                Map(
                    ("ID", $"MCR-{requestIndex + 1:D5}-{segmentIndex + 1:D2}-02"),
                    ("MaterialDefinitionID", $"ADDITIVE-{segmentIndex + 1:D3}"),
                    ("Quantity", Map(("Value", 2 + requestIndex % 4), ("UnitOfMeasure", "kg"))))
            }),
            ("ProcessParameter", new object[]
            {
                Map(("ID", "Temperature"), ("Value", Map(("Value", 72 + segmentIndex * 3), ("UnitOfMeasure", "Cel")))),
                Map(("ID", "Pressure"), ("Value", Map(("Value", 1.25 + segmentIndex * 0.1), ("UnitOfMeasure", "bar")))),
                Map(("ID", "AgitationSpeed"), ("Value", Map(("Value", 120 + requestIndex % 30), ("UnitOfMeasure", "rpm"))))
            }));
    }

    private static Dictionary<string, object?> Map(params (string Key, object? Value)[] entries)
    {
        var result = new Dictionary<string, object?>(entries.Length, StringComparer.Ordinal);
        foreach (var (key, value) in entries)
        {
            result.Add(key, value);
        }

        return result;
    }

    private sealed record ManifestEntry(
        string Scenario,
        string Size,
        int Items,
        string FileName,
        int Bytes,
        string Sha256);
}
