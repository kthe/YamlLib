namespace YamlLib.Tests;

public sealed class YamlWriterTests
{
    [Theory]
    [InlineData("plain text", "plain text")]
    [InlineData("", "''")]
    [InlineData("true", "'true'")]
    [InlineData("yes", "'yes'")]
    [InlineData("null", "'null'")]
    [InlineData("~", "'~'")]
    [InlineData("42", "'42'")]
    [InlineData("1e3", "'1e3'")]
    [InlineData("- dash", "'- dash'")]
    [InlineData("key: value", "'key: value'")]
    [InlineData("a #comment", "'a #comment'")]
    [InlineData(" padded", "' padded'")]
    [InlineData("it's", "it's")]
    [InlineData("trailing\t", "'trailing\t'")]
    [InlineData(":", "':'")]
    [InlineData("::", "'::'")]
    [InlineData("bell\a", "\"bell\\a\"")]
    public void QuotesScalarsOnlyWhenNeeded(string value, string expected)
    {
        using var writer = new YamlWriter();
        writer.WriteStringValue(value);
        Assert.Equal(expected, writer.ToString().TrimEnd('\n'));
        Assert.Equal(value, ((YamlScalar)YamlNode.Parse(writer.ToString())!).Value);
    }

    [Theory]
    [InlineData("line one\nline two\n")]
    [InlineData("line one\nline two")]
    [InlineData("line one\n\n")]
    [InlineData("  leading spaces\nnext\n")]
    public void WritesMultiLineStringsAsRoundTrippableBlocks(string value)
    {
        using var writer = new YamlWriter();
        writer.WriteStartMapping();
        writer.WritePropertyName("text");
        writer.WriteStringValue(value);
        writer.WriteEndMapping();
        Assert.Equal(value, ((YamlScalar)YamlNode.Parse(writer.ToString())!["text"]!).Value);
    }

    [Theory]
    [InlineData('\u0085')]
    [InlineData('\u2028')]
    [InlineData('\u2029')]
    public void QuotesYamlLineSeparatorsInMultiLineStrings(char lineSeparator)
    {
        var value = $"before\nmiddle{lineSeparator}after";
        using var writer = new YamlWriter();
        writer.WriteStartMapping();
        writer.WritePropertyName("text");
        writer.WriteStringValue(value);
        writer.WriteEndMapping();

        Assert.Contains("\"", writer.ToString(), StringComparison.Ordinal);
        Assert.Equal(value, ((YamlScalar)YamlNode.Parse(writer.ToString())!["text"]!).Value);
    }

    [Fact]
    public void WritesNestedBlockStructures()
    {
        using var writer = new YamlWriter();
        writer.WriteStartMapping();
        writer.WritePropertyName("name");
        writer.WriteStringValue("demo");
        writer.WritePropertyName("ports");
        writer.WriteStartSequence();
        writer.WriteNumberValue(80);
        writer.WriteNumberValue(443L);
        writer.WriteEndSequence();
        writer.WritePropertyName("servers");
        writer.WriteStartSequence();
        writer.WriteStartMapping();
        writer.WritePropertyName("host");
        writer.WriteStringValue("a");
        writer.WritePropertyName("ratio");
        writer.WriteNumberValue(0.5);
        writer.WriteEndMapping();
        writer.WriteEndSequence();
        writer.WritePropertyName("empty");
        writer.WriteStartMapping();
        writer.WriteEndMapping();
        writer.WritePropertyName("none");
        writer.WriteNullValue();
        writer.WritePropertyName("on");
        writer.WriteBooleanValue(true);
        writer.WriteEndMapping();

        Assert.Equal(
            "name: demo\nports:\n  - 80\n  - 443\nservers:\n  - host: a\n    ratio: 0.5\nempty: {}\nnone: null\n'on': true\n",
            writer.ToString());
    }

    [Fact]
    public void FlushesLargeOutputToTextWriter()
    {
        using var output = new StringWriter();
        using (var writer = new YamlWriter(output))
        {
            writer.WriteStartSequence();
            for (var i = 0; i < 10_000; i++)
            {
                writer.WriteStringValue("item " + i);
            }

            writer.WriteEndSequence();
        }

        var parsed = (YamlSequence)YamlNode.Parse(output.ToString())!;
        Assert.Equal(10_000, parsed.Count);
        Assert.Equal("item 9999", ((YamlScalar)parsed[9999]).Value);
    }
}

public sealed class YamlNodeTests
{
    [Fact]
    public void ParsesEditsAndWritesDocuments()
    {
        var root = (YamlMapping)YamlNode.Parse("name: demo\nservers:\n  - host: a\n    port: 80\n")!;
        Assert.Equal("demo", ((YamlScalar)root["name"]!).Value);
        Assert.True(((YamlScalar)root["servers"]![0]!["port"]!).TryGetInt64(out var port));
        Assert.Equal(80, port);

        root.Remove("name");
        ((YamlSequence)root["servers"]!).Add(new YamlMapping { { "host", new YamlScalar("b") }, { "port", YamlScalar.FromInt64(81) } });
        root.Add("enabled", YamlScalar.FromBoolean(true));

        Assert.Equal(
            "servers:\n  - host: a\n    port: 80\n  - host: b\n    port: 81\nenabled: true\n",
            root.ToYaml());
    }

    [Fact]
    public void ResolvesAnchorsAndKeepsScalarStyles()
    {
        var root = YamlNode.Parse("base: &b { x: 1 }\ncopy: *b\nquoted: \"42\"\nplain: 42\n")!;
        Assert.Same(root["base"], root["copy"]);
        Assert.Equal("42", ((YamlScalar)root["quoted"]!).GetValue());
        Assert.Equal(42L, ((YamlScalar)root["plain"]!).GetValue());
        Assert.Contains("quoted: '42'", root.ToYaml(), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsDuplicateKeys()
    {
        Assert.Throws<YamlException>(() => YamlNode.Parse("a: 1\nb: 2\na: 3\n"));
    }

    [Fact]
    public void DeepCloneCreatesIndependentCopies()
    {
        var original = (YamlMapping)YamlNode.Parse("list: [1, 2]")!;
        var clone = (YamlMapping)original.DeepClone();
        ((YamlSequence)clone["list"]!).Add(YamlScalar.FromInt64(3));
        Assert.Equal(2, ((YamlSequence)original["list"]!).Count);
        Assert.Equal(3, ((YamlSequence)clone["list"]!).Count);
    }

    [Fact]
    public void LargeMappingsUseIndexedLookup()
    {
        var mapping = new YamlMapping();
        for (var i = 0; i < 100; i++)
        {
            mapping.Add("key" + i, YamlScalar.FromInt64(i));
        }

        Assert.True(mapping.Remove("key50"));
        Assert.False(mapping.ContainsKey("key50"));
        Assert.True(((YamlScalar)mapping["key99"]!).TryGetInt64(out var value));
        Assert.Equal(99, value);
        Assert.Throws<ArgumentException>(() => mapping.Add("key1", YamlScalar.FromInt64(0)));
    }

    [Theory]
    [InlineData("~", null)]
    [InlineData("true", true)]
    [InlineData("False", false)]
    [InlineData("0x1F", 31L)]
    [InlineData("0o17", 15L)]
    [InlineData("-12", -12L)]
    [InlineData("1.5e2", 150.0)]
    [InlineData(".inf", double.PositiveInfinity)]
    [InlineData("yes", "yes")]
    public void ResolvesUntypedScalarsWithCoreSchema(string text, object? expected)
    {
        Assert.Equal(expected, ((YamlScalar)YamlNode.Parse(text)!).GetValue());
    }
}
