using System.Globalization;

namespace YamlLib.Tests;

public sealed class YamlScalarResolverTests
{
    [Theory]
    [InlineData("true", true)]
    [InlineData("\"true\"", "true")]
    [InlineData("'false'", "false")]
    [InlineData("!!str true", "true")]
    [InlineData("!!bool \"true\"", true)]
    [InlineData("16", 16L)]
    [InlineData("\"16\"", "16")]
    [InlineData("!!int 0x10", 16L)]
    [InlineData("!!null text", null)]
    [InlineData("!!str null", "null")]
    [InlineData("!<tag:example.com,2026:custom> true", "true")]
    public void ResolvesPlainQuotedAndTaggedScalars(string text, object? expected)
    {
        var mapping = (YamlMapping)YamlNode.Parse($"value: {text}\n")!;
        var scalar = (YamlScalar)mapping["value"]!;

        Assert.Equal(expected, scalar.GetValue());
    }

    [Fact]
    public void KeepsPlainAndQuotedBooleanSemanticsDistinct()
    {
        var mapping = (YamlMapping)YamlNode.Parse("plain: true\nquoted: \"true\"\n")!;
        var plain = (YamlScalar)mapping["plain"]!;
        var quoted = (YamlScalar)mapping["quoted"]!;

        Assert.Equal(true, plain.GetValue());
        Assert.Equal("true", quoted.GetValue());
        Assert.Equal(YamlScalarStyle.Plain, plain.Style);
        Assert.Equal(YamlScalarStyle.DoubleQuoted, quoted.Style);
    }

    /// <summary>Numeric conversion and output remain invariant under a comma-decimal current culture.</summary>
    [Fact]
    public void NumericParsingAndWritingIgnoreCurrentCulture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.True(YamlScalarResolver.TryParseDouble("12.5", out var number));
            Assert.Equal(12.5, number);
            Assert.False(YamlScalarResolver.TryParseDouble("12,5", out _));

            var serializer = new YamlSerializer();
            Assert.Equal(12.5m, serializer.Deserialize<decimal>("12.5"));
            Assert.Equal("12.5\n", serializer.Serialize(12.5m));

            using var writer = new YamlWriter();
            writer.WriteNumberValue(12.5);
            Assert.Equal("12.5\n", writer.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }
}
