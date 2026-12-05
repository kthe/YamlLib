using System.Text;

namespace YamlLib.Tests;

public sealed class YamlParserTests
{
    [Fact]
    public void EmitsEventsForBlockCollections()
    {
        Assert.Equal(
            "+DOC +MAP =VAL :name =VAL :demo =VAL :items +SEQ =VAL :1 +MAP =VAL :a =VAL :b -MAP -SEQ -MAP -DOC",
            Events("name: demo\nitems:\n- 1\n- a: b\n"));
    }

    [Fact]
    public void EmitsEventsForFlowCollections()
    {
        Assert.Equal(
            "+DOC +MAP {} =VAL :a +SEQ [] =VAL :1 =VAL \"two =VAL '3 -SEQ =VAL :b +MAP {} -MAP -MAP -DOC",
            Events("{ a: [1, \"two\", '3'], b: {} }"));
    }

    [Theory]
    [InlineData("v: |\n  a\n  b\n\n", "a\nb\n")]
    [InlineData("v: |-\n  a\n  b\n\n", "a\nb")]
    [InlineData("v: |+\n  a\n  b\n\n", "a\nb\n\n")]
    [InlineData("v: >\n  a\n  b\n\n  c\n", "a b\nc\n")]
    [InlineData("v: |2\n    indented\n", "  indented\n")]
    [InlineData("v: |\n  no final break", "no final break\n")]
    public void ParsesBlockScalars(string yaml, string expected)
    {
        Assert.Equal(expected, ScalarValue(yaml));
    }

    [Theory]
    [InlineData("v: \"tab\\tquote\\\" unicode \\u00e9 \\x41 \\U0001F600\"", "tab\tquote\" unicode é A 😀")]
    [InlineData("v: 'it''s'", "it's")]
    [InlineData("v: \"folded\n  line\n\n  next\"", "folded line\nnext")]
    [InlineData("v: plain\n  continued # comment", "plain continued")]
    [InlineData("v: a#b", "a#b")]
    [InlineData("v: http://x:80/y", "http://x:80/y")]
    public void ParsesScalars(string yaml, string expected)
    {
        Assert.Equal(expected, ScalarValue(yaml));
    }

    [Fact]
    public void ReportsAnchorsAliasesAndTags()
    {
        Assert.Equal(
            "+DOC +MAP =VAL :a =VAL &x <tag:yaml.org,2002:str> :1 =VAL :b =ALI *x =VAL :c =VAL <tag:example.com,2000:foo> :bar -MAP -DOC",
            Events("%TAG !e! tag:example.com,2000:\n---\na: &x !!str 1\nb: *x\nc: !e!foo bar\n"));
    }

    [Fact]
    public void DecodesEscapedTagUris()
    {
        Assert.Equal(
            "+DOC =VAL <tag:example.com,2000:app/tag!> :value -DOC",
            Events("%TAG !e! tag:example.com,2000:app/\n--- !e!tag%21 value\n"));
    }

    [Fact]
    public void ParsesMultipleDocuments()
    {
        Assert.Equal(
            "+DOC =VAL :one -DOC +DOC =VAL :two -DOC +DOC =VAL : -DOC",
            Events("one\n...\n---\ntwo\n--- # empty\n"));
    }

    [Fact]
    public void HandlesByteOrderMarkCrLfAndComments()
    {
        Assert.Equal(
            "+DOC +MAP =VAL :a =VAL :1 =VAL :b =VAL :2 -MAP -DOC",
            Events("\uFEFF# heading\r\na: 1 # trailing\r\n\r\nb: 2\r\n"));
    }

    [Theory]
    [InlineData("a: b: c", 1, 5)]
    [InlineData("a: 1\n  b: 2", 2, 4)]
    [InlineData("key: [1, 2", 1, 11)]
    [InlineData("a: 1\nb: 2\n- x", 3, 1)]
    [InlineData("a: 1\nb: 2\na: 3", 3, 5)]
    [InlineData("v: \"unterminated", 1, 17)]
    [InlineData("v: *missing", 0, 0)]
    public void ReportsErrorsWithLocation(string yaml, int line, int column)
    {
        var exception = Assert.Throws<YamlException>(() => YamlNode.Parse(yaml));
        if (line > 0)
        {
            Assert.Equal(line, exception.Line);
            Assert.Equal(column, exception.Column);
        }
    }

    [Fact]
    public void PreservesLongScalarValues()
    {
        var value = new string('v', 128);
        var root = (YamlMapping)YamlNode.Parse($"value: {value}\n")!;

        Assert.Equal(value, ((YamlScalar)root["value"]!).Value);
    }

    [Fact]
    public void DetectsDuplicateLongAliasedKeysBeforeAndAfterKeyIndexing()
    {
        var key = new string('k', 64);
        var directDuplicate = $"&shared {key}: first\n*shared: second\n";
        Assert.Throws<YamlException>(() => YamlNode.Parse(directDuplicate));

        var manyKeys = new StringBuilder()
            .Append("&shared ")
            .Append(key)
            .AppendLine(": first");
        for (var i = 0; i < 16; i++)
        {
            manyKeys.Append("key-")
                .Append(i)
                .Append('-')
.Append('x', 64).AppendLine(": value");
        }

        manyKeys.AppendLine("*shared: duplicate");
        Assert.Throws<YamlException>(() => YamlNode.Parse(manyKeys.ToString()));
    }

    [Theory]
    [InlineData("[a, , b]")]
    [InlineData("[a, b, c,#bad]")]
    [InlineData("&anchor - item")]
    [InlineData("\"multi\n line\": key")]
    [InlineData("%YAML 1.2\n%YAML 1.2\n---\n")]
    [InlineData("key:\t- tab")]
    [InlineData("k: {\nk: v\n}")]
    public void RejectsInvalidDocuments(string yaml)
    {
        Assert.Throws<YamlException>(() => YamlNode.ParseAll(yaml));
    }

    [Fact]
    public void EnforcesMaximumDepth()
    {
        var yaml = new string('[', 100) + new string(']', 100);
        var exception = Assert.Throws<YamlException>(() => YamlNode.Parse(yaml, maxDepth: 64));
        Assert.Contains("depth", exception.Message, StringComparison.Ordinal);
        Assert.NotNull(YamlNode.Parse(yaml, maxDepth: 128));
    }

    /// <summary>The event parser stops excessive nesting before emitting an extra container.</summary>
    [Fact]
    public void EventParserRejectsExcessiveDepth()
    {
        var yaml = new string('[', 65) + new string(']', 65);
        var recorder = new EventRecorder(new StringBuilder());
        var exception = Assert.Throws<YamlException>(() => YamlParser.Parse(yaml, ref recorder, maxDepth: 64));
        Assert.Contains("depth", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Separated trailing colons are not plain scalar content.</summary>
    /// <param name="value">The invalid bare value.</param>
    [Theory]
    [InlineData(":")]
    [InlineData("::")]
    public void RejectsBareTrailingColonValues(string value)
    {
        var yaml = $"ipv4_bind_ip: 0.0.0.0\nipv6_bind_ip: {value}\n";
        Assert.Throws<YamlException>(() => YamlNode.Parse(yaml));
    }

    [Fact]
    public void EnforcesMaximumInputLength()
    {
        var exception = Assert.Throws<YamlException>(
            () => YamlNode.Parse("key: value", maxInputLength: 8));

        Assert.Contains("maximum length of 8", exception.Message, StringComparison.Ordinal);
        Assert.NotNull(YamlNode.Parse("key: value", maxInputLength: 10));
    }

    private static string? ScalarValue(string yaml)
    {
        return ((YamlScalar)YamlNode.Parse(yaml)!["v"]!).Value;
    }

    private static string Events(string yaml)
    {
        var recorder = new EventRecorder(new StringBuilder());
        YamlParser.Parse(yaml, ref recorder);
        return recorder.Builder.ToString().TrimEnd();
    }

    private struct EventRecorder(StringBuilder builder) : IYamlEventHandler
    {
        public readonly StringBuilder Builder
        {
            get
            {
                return builder;
            }
        }

        public readonly void OnDocumentStart()
        {
            builder.Append("+DOC ");
        }

        public readonly void OnDocumentEnd()
        {
            builder.Append("-DOC ");
        }

        public readonly void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow)
        {
            Start("+MAP", isFlow ? " {}" : string.Empty, anchor, tag);
        }

        public readonly void OnMappingEnd()
        {
            builder.Append("-MAP ");
        }

        public readonly void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow)
        {
            Start("+SEQ", isFlow ? " []" : string.Empty, anchor, tag);
        }

        public readonly void OnSequenceEnd()
        {
            builder.Append("-SEQ ");
        }

        public readonly void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
        {
            builder.Append("=VAL");
            Properties(anchor, tag);
            builder.Append(' ').Append(style switch
            {
                YamlScalarStyle.SingleQuoted => '\'',
                YamlScalarStyle.DoubleQuoted => '"',
                YamlScalarStyle.Literal => '|',
                YamlScalarStyle.Folded => '>',
                _ => ':',
            }).Append(value).Append(' ');
        }

        public readonly void OnAlias(ReadOnlySpan<char> name)
        {
            builder.Append("=ALI *").Append(name).Append(' ');
        }

        private readonly void Start(string name, string flow, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
        {
            builder.Append(name).Append(flow);
            Properties(anchor, tag);
            builder.Append(' ');
        }

        private readonly void Properties(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
        {
            if (!anchor.IsEmpty)
            {
                builder.Append(" &").Append(anchor);
            }

            if (!tag.IsEmpty)
            {
                builder.Append(" <").Append(Expand(tag)).Append('>');
            }
        }

        private static string Expand(ReadOnlySpan<char> tag)
        {
            return tag switch
            {
                ['!', '<', .., '>'] => tag[2..^1].ToString(),
                ['!', '!', ..] => "tag:yaml.org,2002:" + tag[2..].ToString(),
                _ => tag.ToString(),
            };
        }
    }
}
