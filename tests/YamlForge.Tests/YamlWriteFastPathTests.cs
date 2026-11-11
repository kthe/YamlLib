using System.Text;

namespace YamlForge.Tests;

/// <summary>Covers the fused entry/item writes, the numeric pre-scan, chunked output and mapping index transitions.</summary>
public sealed class YamlWriteFastPathTests
{
    [Theory]
    [InlineData("1e5", "1e5")]
    [InlineData("1E+05", "1E+05")]
    [InlineData("1.", "1.")]
    [InlineData("1.e5", "1.e5")]
    [InlineData(".5", ".5")]
    [InlineData("+1", "+1")]
    [InlineData("-2147483648", "-2147483648")]
    [InlineData("99999999999999999999999", "99999999999999999999999")]
    [InlineData("0x1F", "0x1F")]
    [InlineData("0o17", "0o17")]
    [InlineData(".inf", ".inf")]
    [InlineData("1e", "'1e'")]
    [InlineData("1e+", "'1e+'")]
    [InlineData("0x", "'0x'")]
    [InlineData("1.5.3", "'1.5.3'")]
    [InlineData("1_000", "'1_000'")]
    [InlineData("12:30", "'12:30'")]
    [InlineData("2026-10-16T08:00:00Z", "'2026-10-16T08:00:00Z'")]
    public void WritesPlainValuesByCoreSchemaResolution(string value, string expected)
    {
        var node = YamlNode.Parse($"k: {value}\n")!;
        Assert.Equal($"k: {expected}\n", node.ToYaml());

        var sequence = YamlNode.Parse($"- {value}\n")!;
        Assert.Equal($"- {expected}\n", sequence.ToYaml());

        var reparsed = (YamlScalar)YamlNode.Parse(node.ToYaml())!["k"]!;
        var original = (YamlScalar)node["k"]!;
        Assert.Equal(original.Value, reparsed.Value);
        Assert.Equal(original.GetValue(), reparsed.GetValue());
    }

    [Fact]
    public void WritesMixedSequenceItems()
    {
        var node = YamlNode.Parse("- a\n- 1\n- ~\n- 'true'\n- ''\n- x: 1\n- multi\n  line\n")!;
        Assert.Equal("- a\n- 1\n- null\n- 'true'\n- ''\n- x: 1\n- multi line\n", node.ToYaml());
    }

    [Fact]
    public void WritesNullLikeKeysAndValuesAsNull()
    {
        var node = YamlNode.Parse("~: ~\nk: null\ne:\n")!;
        Assert.Equal("'null': null\nk: null\ne: null\n", node.ToYaml());
    }

    [Fact]
    public void LargeOutputIsIdenticalAcrossRepeatedWritesAndTextWriterOutput()
    {
        var mapping = new YamlMapping();
        var expected = new StringBuilder();
        for (var i = 0; i < 3000; i++)
        {
            var nested = new YamlMapping { { "id", new YamlScalar($"item-{i}") }, { "num", YamlScalar.FromInt64(i) } };
            mapping.Add($"key{i}", nested);
            expected.Append($"key{i}:\n  id: item-{i}\n  num: {i}\n");
        }

        var first = mapping.ToYaml();
        Assert.True(first.Length > 64 * 1024);
        Assert.Equal(expected.ToString(), first);
        Assert.Equal(first, mapping.ToYaml());

        using var text = new StringWriter();
        using (var writer = new YamlWriter(text))
        {
            mapping.WriteTo(writer);
        }

        Assert.Equal(first, text.ToString());
        Assert.Equal(3000, ((YamlMapping)YamlNode.Parse(first)!).Count);
    }

    [Fact]
    public void MappingLookupSurvivesPropertyChangesRemoveAndClear()
    {
        var mapping = new YamlMapping();
        for (var i = 0; i < 20; i++)
        {
            mapping.Add($"k{i}", new YamlScalar($"v{i}"));
        }

        Assert.True(mapping.TryGetValue("k15", out var before));
        Assert.Equal("v15", ((YamlScalar)before).Value);

        mapping.Tag = "!custom";
        mapping.Anchor = "anchor";
        mapping.IsFlow = true;
        Assert.True(mapping.TryGetValue("k16", out var afterProps));
        Assert.Equal("v16", ((YamlScalar)afterProps).Value);
        Assert.Equal("!custom", mapping.Tag);
        Assert.Equal("anchor", mapping.Anchor);
        Assert.True(mapping.IsFlow);

        Assert.True(mapping.Remove("k3"));
        Assert.False(mapping.ContainsKey("k3"));
        Assert.True(mapping.TryGetValue("k19", out var afterRemove));
        Assert.Equal("v19", ((YamlScalar)afterRemove).Value);
        Assert.Equal("!custom", mapping.Tag);

        mapping.Add("late", new YamlScalar("x"));
        Assert.True(mapping.ContainsKey("late"));
        Assert.Throws<ArgumentException>(() => mapping.Add("late", new YamlScalar("y")));

        mapping.Clear();
        Assert.Equal(0, mapping.Count);
        Assert.False(mapping.ContainsKey("k15"));
        Assert.Equal("!custom", mapping.Tag);
        Assert.True(mapping.IsFlow);

        mapping.Add("again", new YamlScalar("1"));
        Assert.True(mapping.ContainsKey("again"));
    }
}
