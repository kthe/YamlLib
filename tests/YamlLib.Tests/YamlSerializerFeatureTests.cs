namespace YamlLib.Tests;

public sealed class YamlSerializerFeatureTests
{
    private readonly YamlSerializer yaml = new();

    [Fact]
    public void BindsRecordsThroughConstructors()
    {
        var result = yaml.Deserialize<Endpoint>("host: example.com\nport: 443\nsecure: true\n");
        Assert.Equal(new Endpoint("example.com", 443, true), result);
        Assert.Equal("host: example.com\nport: 443\nsecure: true\n", yaml.Serialize(result));
    }

    [Fact]
    public void ConvertsScalarTypes()
    {
        var text = """
            level: Warning
            flags: Read, Write
            optional: null
            nullableCount: 5
            id: 7b4d8a4e-9c71-4f5c-9d2c-2fd1d5c0b1aa
            timeout: 00:00:30
            created: 2024-05-01T12:30:00Z
            uri: https://example.com/a
            amount: 12.50
            hex: 0x10
            letter: x
            """;
        var result = yaml.Deserialize<Scalars>(text)!;
        Assert.Equal(Level.Warning, result.Level);
        Assert.Equal(Access.Read | Access.Write, result.Flags);
        Assert.Null(result.Optional);
        Assert.Equal(5, result.NullableCount);
        Assert.Equal(Guid.Parse("7b4d8a4e-9c71-4f5c-9d2c-2fd1d5c0b1aa"), result.Id);
        Assert.Equal(TimeSpan.FromSeconds(30), result.Timeout);
        Assert.Equal(new DateTimeOffset(2024, 5, 1, 12, 30, 0, TimeSpan.Zero), result.Created);
        Assert.Equal(new Uri("https://example.com/a"), result.Uri);
        Assert.Equal(12.50m, result.Amount);
        Assert.Equal(16, result.Hex);
        Assert.Equal('x', result.Letter);

        var roundTrip = yaml.Deserialize<Scalars>(yaml.Serialize(result))!;
        Assert.Equivalent(result, roundTrip);
    }

    [Theory]
    [InlineData("hex: not-a-number")]
    [InlineData("hex: 99999999999")]
    [InlineData("level: Missing")]
    [InlineData("hex: [1]")]
    public void RejectsInvalidScalarConversions(string text)
    {
        Assert.Throws<YamlException>(() => yaml.Deserialize<Scalars>(text));
    }

    [Fact]
    public void SupportsCollectionsAndDictionaries()
    {
        var text = "list: [1, 2]\nset: [a, b, a2]\nreadOnly: [x]\nmap:\n  one: 1\n  two: 2\nnested:\n  a: [true, false]\n";
        var result = yaml.Deserialize<Collections>(text)!;
        Assert.Equal([1, 2], result.List);
        Assert.Equal(3, result.Set.Count);
        Assert.Equal(["x"], result.ReadOnly);
        Assert.Equal(2, result.Map["two"]);
        Assert.Equal([true, false], result.Nested["a"]);
        Assert.Equivalent(result, yaml.Deserialize<Collections>(yaml.Serialize(result)));
    }

    [Fact]
    public void ReadsUntypedValues()
    {
        var result = yaml.Deserialize<Dictionary<string, object?>>("a: 1\nb: [x, 2.5, null]\nc: { d: true }\n")!;
        Assert.Equal(1L, result["a"]);
        Assert.Equal(new List<object?> { "x", 2.5, null }, result["b"]);
        Assert.Equal(true, ((Dictionary<string, object?>)result["c"]!)["d"]);
    }

    [Fact]
    public void ReadsYamlNodeProperties()
    {
        var result = yaml.Deserialize<WithNode>("name: n\nextra:\n  free: [form]\n")!;
        Assert.Equal("form", ((YamlScalar)result.Extra!["free"]![0]!).Value);
    }

    [Fact]
    public void HonorsAttributesAndOptions()
    {
        var options = new YamlSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower,
            IgnoreUnknownProperties = true,
            OmitNullValues = true,
        };
        var serializer = new YamlSerializer(options);
        var text = serializer.Serialize(new Annotated { DisplayName = "x", Secret = "s", Renamed = 3 });
        Assert.Equal("display_name: x\ncustom: 3\n", text);

        var result = serializer.Deserialize<Annotated>("display_name: y\ncustom: 4\nunknown: { deep: [1] }\nsecret: no\n")!;
        Assert.Equal("y", result.DisplayName);
        Assert.Equal(4, result.Renamed);
        Assert.Null(result.Secret);
    }

    [Fact]
    public void MatchesPropertyNamesCaseInsensitivelyWhenEnabled()
    {
        var serializer = new YamlSerializer(new YamlSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.Equal("a", serializer.Deserialize<Endpoint>("HOST: a\nPort: 1\nsecure: false\n")!.Host);
        Assert.Throws<YamlException>(() => yaml.Deserialize<Endpoint>("HOST: a\n"));
    }

    [Fact]
    public void DeserializesMultipleDocuments()
    {
        var results = yaml.DeserializeAll<Endpoint>("host: a\nport: 1\nsecure: false\n---\nhost: b\nport: 2\nsecure: true\n");
        Assert.Equal(["a", "b"], results.Select(r => r!.Host));
    }

    [Fact]
    public void DetectsCyclesWhenSerializing()
    {
        var node = new Node();
        node.Next = node;
        Assert.ThrowsAny<Exception>(() => yaml.Serialize(node));
    }

    [Fact]
    public void SerializesUsingRuntimeTypes()
    {
        object value = new Endpoint("h", 1, false);
        Assert.Equal("host: h\nport: 1\nsecure: false\n", yaml.Serialize(value));
        Assert.Equal("null\n", yaml.Serialize<Endpoint?>(null));
    }

    public sealed record Endpoint(string Host, int Port, bool Secure);

    public enum Level
    {
        Information,
        Warning,
    }

    [Flags]
    public enum Access
    {
        None = 0,
        Read = 1,
        Write = 2,
    }

    public sealed class Scalars
    {
        public Level Level
        {
            get; set;
        }
        public Access Flags
        {
            get; set;
        }
        public string? Optional { get; set; } = "default";
        public int? NullableCount
        {
            get; set;
        }
        public Guid Id
        {
            get; set;
        }
        public TimeSpan Timeout
        {
            get; set;
        }
        public DateTimeOffset Created
        {
            get; set;
        }
        public Uri? Uri
        {
            get; set;
        }
        public decimal Amount
        {
            get; set;
        }
        public int Hex
        {
            get; set;
        }
        public char Letter
        {
            get; set;
        }
    }

    public sealed class Collections
    {
        public List<int> List { get; set; } = [];
        public HashSet<string> Set { get; set; } = [];
        public IReadOnlyList<string> ReadOnly { get; set; } = [];
        public Dictionary<string, int> Map { get; set; } = [];
        public IDictionary<string, bool[]> Nested { get; set; } = new Dictionary<string, bool[]>();
    }

    public sealed class WithNode
    {
        public string? Name
        {
            get; set;
        }
        public YamlNode? Extra
        {
            get; set;
        }
    }

    public sealed class Annotated
    {
        public string? DisplayName
        {
            get; set;
        }

        [YamlIgnore]
        public string? Secret
        {
            get; set;
        }

        [YamlPropertyName("custom")]
        public int Renamed
        {
            get; set;
        }

        public string? Missing
        {
            get; set;
        }
    }

    public sealed class Node
    {
        public Node? Next
        {
            get; set;
        }
    }
}
