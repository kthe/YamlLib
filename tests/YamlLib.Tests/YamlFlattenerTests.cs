namespace YamlLib.Tests;

public sealed class YamlFlattenerTests
{
    [Fact]
    public void FlattensMappingsSequencesAndPreservesScalarText()
    {
        var result = Read("""
            # Comments and flow collections are supported.
            App:
              Port: 08080
              Enabled: true
              Hosts: [localhost, example.com]
              Services:
                - Name: first
                  Tags: [a, b]
                - Name: second
              Description: |
                line one
                line two
            """ + "\n");

        Assert.Equal("08080", result["app:port"]);
        Assert.Equal("true", result["App:Enabled"]);
        Assert.Equal("localhost", result["App:Hosts:0"]);
        Assert.Equal("b", result["App:Services:0:Tags:1"]);
        Assert.Equal("second", result["App:Services:1:Name"]);
        Assert.Equal("line one\nline two\n", result["App:Description"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    [InlineData("---\n")]
    [InlineData("{}")]
    [InlineData("null")]
    public void AcceptsEmptyDocuments(string text)
    {
        Assert.Empty(Read(text));
    }

    [Fact]
    public void PreservesNullVersusQuotedNullAndEmptyStrings()
    {
        var result = Read("""
            absent:
            nullValue: null
            tilde: ~
            uppercase: NULL
            quoted: "null"
            quotedTilde: '~'
            empty: ""
            taggedString: !!str null
            taggedNull: !!null null
            emptyArray: []
            emptyObject: {}
            """);
        Assert.Null(result["absent"]);
        Assert.Null(result["nullValue"]);
        Assert.Null(result["tilde"]);
        Assert.Null(result["uppercase"]);
        Assert.Null(result["taggedNull"]);
        Assert.Null(result["emptyArray"]);
        Assert.Null(result["emptyObject"]);
        Assert.Equal("null", result["quoted"]);
        Assert.Equal("null", result["taggedString"]);
        Assert.Equal("~", result["quotedTilde"]);
        Assert.Equal("", result["empty"]);
    }

    [Theory]
    [InlineData("a: 1\nA: 2")]
    [InlineData("a: {}\na: {}")]
    [InlineData("a: {b: 1}\nA: {c: 2}")]
    [InlineData("a: [1]\na: 2")]
    [InlineData("'a:b': 1")]
    [InlineData("'': value")]
    [InlineData("? [a, b]\n: value")]
    [InlineData("a: &anchor {b: 1}\nc: *anchor")]
    [InlineData("defaults: &anchor {b: 1}\nc:\n  <<: *anchor")]
    [InlineData("---\na: 1\n---\nb: 2")]
    [InlineData("- not\n- a mapping")]
    [InlineData("a scalar")]
    [InlineData("a: [unterminated")]
    public void RejectsInvalidOrUnsupportedConfiguration(string text)
    {
        Assert.Throws<FormatException>(() => Read(text));
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void EnforcesExactNestingLimit(int depth, bool valid)
    {
        var yaml = "value";
        for (var index = 0; index < depth; index++)
        {
            yaml = "{nested: " + yaml + "}";
        }

        if (valid)
        {
            Assert.Single(Read(yaml));
            return;
        }

        var exception = Assert.Throws<FormatException>(() => Read(yaml));
        Assert.Contains("maximum depth", exception.Message);
    }

    [Fact]
    public void LeavesReaderOpen()
    {
        using var reader = new StringReader("a: 1");
        YamlFlattener.Flatten(reader);
        Assert.Equal(-1, reader.Peek());
    }

    [Fact]
    public void EnforcesConfiguredMaximumInputLength()
    {
        var exception = Assert.Throws<FormatException>(
            () => YamlFlattener.Flatten("key: value", maxInputLength: 8));

        Assert.Contains("maximum length of 8", exception.Message, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> Read(string text)
    {
        using var reader = new StringReader(text);
        return YamlFlattener.Flatten(reader);
    }
}
