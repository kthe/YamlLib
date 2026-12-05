using System.Text.Json;

namespace YamlLib.Tests;

[YamlSerializable(typeof(GeneratedModel))]
[YamlSerializable(typeof(GetterModel))]
[YamlSerializable(typeof(List<GeneratedModel>))]
[YamlSerializable(typeof(GeneratedScalars))]
public partial class TestYamlContext : YamlSerializerContext;

public class GeneratedModel
{
    public string? Name
    {
        get; set;
    }
    public int Count
    {
        get; set;
    }
    public double Ratio
    {
        get; set;
    }
    public int? Optional
    {
        get; set;
    }
    [YamlPropertyName("renamed")]
    public string? Explicit
    {
        get; set;
    }
    [YamlIgnore]
    public object? Ignored
    {
        get; init;
    }
    public GeneratedModel? Child
    {
        get; set;
    }
    public int[] Values { get; set; } = [];
    public List<GeneratedModel> Children { get; set; } = [];
    public Dictionary<int, GeneratedModel> Lookup { get; set; } = [];
    public bool Flag;
}

public class GetterModel
{
    [YamlIgnore] public int Gets;
    [YamlIgnore] public Action? OnGet;
    public int Value
    {
        get
        {
            Gets++;
            OnGet?.Invoke();
            return 42;
        }
        set
        {
        }
    }
}

public class GeneratedScalars
{
    public Guid Id
    {
        get; set;
    }
    public DateTime When
    {
        get; set;
    }
    public DateTimeOffset Offset
    {
        get; set;
    }
    public DateOnly Date
    {
        get; set;
    }
    public TimeOnly Time
    {
        get; set;
    }
    public TimeSpan Duration
    {
        get; set;
    }
    public Uri? Link
    {
        get; set;
    }
    public Version? Version
    {
        get; set;
    }
    public DayOfWeek Day
    {
        get; set;
    }
    public char Character
    {
        get; set;
    }
    public decimal Amount
    {
        get; set;
    }
    public ulong Maximum
    {
        get; set;
    }
    public bool? Maybe
    {
        get; set;
    }
    public Int128 Wide
    {
        get; set;
    }
    public Half Half
    {
        get; set;
    }
    public sbyte Small
    {
        get; set;
    }
    public ushort Word
    {
        get; set;
    }
    public uint Unsigned
    {
        get; set;
    }
    public long Signed
    {
        get; set;
    }
    public float Single
    {
        get; set;
    }
}

public sealed class GeneratedSerializerTests
{
    [Fact]
    public static void NetStandardGeneratedConsumerCompilesAndRunsStrict()
    {
        var serializer = new YamlSerializer(new()
        {
            TypeInfoResolver = new SourceGeneration.NetStandardConsumer.StandardContext(),
            RequireGeneratedTypes = true
        });
        var yaml = SourceGeneration.NetStandardConsumer.StandardConsumer.RoundTrip(
            "count: 7\nchildren: [{name: child}]\nvalues: {key: [1, 2]}", serializer);
        Assert.Contains("count: 7", yaml);
        Assert.Contains("name: child", yaml);
        Assert.Contains("key:", yaml);
    }

    [Fact]
    public void BuiltinScalarGraphUsesInvariantRuntimeConversions()
    {
        var value = new GeneratedScalars
        {
            Id = Guid.NewGuid(),
            When = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            Offset = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)),
            Date = new(2026, 1, 2),
            Time = new(3, 4, 5),
            Duration = TimeSpan.FromMinutes(7),
            Link = new("https://example.org/a"),
            Version = new(1, 2, 3),
            Day = DayOfWeek.Friday,
            Character = 'x',
            Amount = 1.25m,
            Maximum = ulong.MaxValue,
            Maybe = true,
            Wide = Int128.MaxValue,
            Half = (Half)1.5,
            Small = sbyte.MinValue,
            Word = ushort.MaxValue,
            Unsigned = uint.MaxValue,
            Signed = long.MinValue,
            Single = 1.25f,
        };
        var serializer = Generated();
        var yaml = serializer.Serialize(value);
        Assert.Equal(new YamlSerializer().Serialize(value), yaml);
        var copy = serializer.Deserialize<GeneratedScalars>(yaml)!;
        Assert.Equal(value.Id, copy.Id);
        Assert.Equal(value.When, copy.When);
        Assert.Equal(value.Offset, copy.Offset);
        Assert.Equal(value.Date, copy.Date);
        Assert.Equal(value.Time, copy.Time);
        Assert.Equal(value.Duration, copy.Duration);
        Assert.Equal(value.Link, copy.Link);
        Assert.Equal(value.Version, copy.Version);
        Assert.Equal(value.Day, copy.Day);
        Assert.Equal(value.Character, copy.Character);
        Assert.Equal(value.Amount, copy.Amount);
        Assert.Equal(value.Maximum, copy.Maximum);
        Assert.Equal(value.Maybe, copy.Maybe);
        Assert.Equal(value.Wide, copy.Wide);
        Assert.Equal(value.Half, copy.Half);
        Assert.Equal(value.Small, copy.Small);
        Assert.Equal(value.Word, copy.Word);
        Assert.Equal(value.Unsigned, copy.Unsigned);
        Assert.Equal(value.Signed, copy.Signed);
        Assert.Equal(value.Single, copy.Single);
    }

    [Fact]
    public void ScalarFastSettersPreserveNullQuotedTextRadixAndInvalidValueBehavior()
    {
        var serializer = Generated();
        var value = serializer.Deserialize<GeneratedModel>("name: 'null'\ncount: 0x2a\noptional: null\nflag: TRUE")!;
        Assert.Equal("null", value.Name);
        Assert.Equal(42, value.Count);
        Assert.Null(value.Optional);
        Assert.True(value.Flag);
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedScalars>("small: 128"));
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedScalars>("unsigned: -1"));
        var aliases = serializer.Deserialize<GeneratedModel>("count: &value 7\noptional: *value\nratio: !!float 1.25")!;
        Assert.Equal(7, aliases.Optional);
        Assert.Equal(1.25, aliases.Ratio);
    }

    [Fact]
    public void EmptyAndNullValueTypeResultsPreserveTheExistingRuntimeBehavior()
    {
        foreach (var serializer in new[] { Generated(), new YamlSerializer() })
        {
            Assert.Null(serializer.Deserialize<GeneratedModel>(""));
            Assert.Null(serializer.Deserialize<int?>(""));
            Assert.Null(serializer.Deserialize<int?>("null"));
            Assert.Throws<NullReferenceException>(() => serializer.Deserialize<int>(""));
            Assert.Throws<YamlException>(() => serializer.Deserialize<int>("null"));
        }
    }

    private static YamlSerializer Generated(YamlSerializerOptions? options = null)
    {
        return new(options ?? new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
        });
    }

    [Fact]
    public void StrictGeneratedGraphRoundTripsWithRuntimeParity()
    {
        var value = new GeneratedModel
        {
            Name = "root",
            Count = 7,
            Ratio = 1.25,
            Optional = 3,
            Explicit = "value",
            Flag = true,
            Values = [1, 2],
            Child = new() { Name = "child" },
            Children = [new() { Count = 4 }],
            Lookup = new() { [5] = new() { Name = "entry" } }
        };
        var serializer = Generated();
        var yaml = serializer.Serialize(value);
        Assert.Equal(new YamlSerializer().Serialize(value), yaml);
        var copy = serializer.Deserialize<GeneratedModel>(yaml)!;
        Assert.Equal(value.Name, copy.Name);
        Assert.Equal(value.Values, copy.Values);
        Assert.Equal(4, copy.Children[0].Count);
        Assert.Equal("entry", copy.Lookup[5].Name);
        Assert.Equal(3, copy.Optional);
        Assert.True(copy.Flag);
    }

    [Fact]
    public void NamingNullOmissionAndCaseInsensitiveReadingUseSerializerOptions()
    {
        var serializer = Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper,
            OmitNullValues = true,
            PropertyNameCaseInsensitive = true
        });
        var yaml = serializer.Serialize(new GeneratedModel { Count = 8 });
        Assert.Contains("COUNT: 8", yaml);
        Assert.DoesNotContain("NAME:", yaml);
        Assert.DoesNotContain("renamed:", yaml);
        Assert.Equal(9, serializer.Deserialize<GeneratedModel>("count: 9\nrenamed: explicit\n")!.Count);
        Assert.Equal("explicit", serializer.Deserialize<GeneratedModel>("renamed: explicit")!.Explicit);
    }

    [Fact]
    public void SharedContextContractsDoNotLeakOptionsAcrossSerializers()
    {
        var context = new TestYamlContext();
        var first = Generated(new()
        {
            TypeInfoResolver = context,
            RequireGeneratedTypes = true
        });
        var second = Generated(new()
        {
            TypeInfoResolver = context,
            RequireGeneratedTypes = true,
            PropertyNamingPolicy = null
        });
        Assert.Equal("a", first.Deserialize<List<GeneratedModel>>("- name: a")![0].Name);
        Assert.Equal("b", second.Deserialize<List<GeneratedModel>>("- Name: b")![0].Name);
        Assert.Contains("Name: c", second.Serialize(new List<GeneratedModel> { new() { Name = "c" } }));
    }

    [Fact]
    public void StrictRejectsUnknownTypesButDefaultFallbackIsPreserved()
    {
        Assert.Throws<NotSupportedException>(() => Generated().Serialize(new UnknownModel()));
        Assert.Throws<NotSupportedException>(() => Generated().Deserialize<UnknownModel>("value: 1"));
        Assert.Equal(2, new YamlSerializer(new()
        {
            TypeInfoResolver = new TestYamlContext()
        })
            .Deserialize<UnknownModel>("value: 2")!.Value);
        Assert.Equal(3, Generated().Deserialize<int>("3"));
        Assert.Throws<NotSupportedException>(() => Generated().Serialize<GeneratedModel>(new UnregisteredDerived()));
        Assert.Throws<NotSupportedException>(() => Generated().Serialize(new GeneratedModel { Child = new UnregisteredDerived() }));
    }

    [Fact]
    public void ReaderRetainsAliasesDuplicateUnknownAndLimitHandling()
    {
        var serializer = Generated();
        var copy = serializer.Deserialize<GeneratedModel>("child: &x {name: shared}\nchildren: [*x]\n")!;
        Assert.Same(copy.Child, copy.Children[0]);
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedModel>("count: 1\ncount: 2"));
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedModel>("unknown: 2"));
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedModel>("child: &x {child: *x}"));
        Assert.Throws<YamlException>(() => serializer.Deserialize<GeneratedModel>("lookup: {1: {}, 1: {}}"));
        Assert.Throws<YamlException>(() => Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            MaxInputLength = 8
        }).Deserialize<GeneratedModel>("name: too long"));
        Assert.Throws<YamlException>(() => Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            MaxDepth = 1
        }).Deserialize<GeneratedModel>("child: {child: {}}"));
        Assert.Throws<YamlException>(() => Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            MaxAliasCount = 1
        }).Deserialize<GeneratedModel>("child: &x {}\nchildren: [*x, *x]"));
        Assert.Equal(2, Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            IgnoreUnknownProperties = true
        }).Deserialize<GeneratedModel>("ignored: {nested: [1]}\ncount: 2")!.Count);
        var cycle = new GeneratedModel();
        cycle.Child = cycle;
        Assert.Throws<YamlException>(() => serializer.Serialize(cycle));
    }

    [Fact]
    public void GettersAreEvaluatedOnceDuringReentrantSerializationAndParallelUse()
    {
        var serializer = Generated(new()
        {
            TypeInfoResolver = new TestYamlContext(),
            RequireGeneratedTypes = true,
            OmitNullValues = true
        });
        var inner = new GetterModel();
        var outer = new GetterModel { OnGet = () => serializer.Serialize(inner) };
        Assert.Contains("value: 42", serializer.Serialize(outer));
        Assert.Equal(1, outer.Gets);
        Assert.Equal(1, inner.Gets);
        Parallel.For(0, 32, i =>
        {
            var yaml = serializer.Serialize(new GeneratedModel { Count = i, Child = new() { Name = "nested" } });
            Assert.Equal(i, serializer.Deserialize<GeneratedModel>(yaml)!.Count);
        });
    }

    public class UnknownModel
    {
        public int Value
        {
            get; set;
        }
    }

    public class UnregisteredDerived : GeneratedModel;
}
