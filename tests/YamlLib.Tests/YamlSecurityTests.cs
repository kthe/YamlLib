namespace YamlLib.Tests;

public sealed class YamlSecurityTests
{
    [Theory]
    [InlineData("? &cycle [*cycle]\n: value")]
    [InlineData("? &cycle {self: *cycle}\n: value")]
    public void RejectsSelfReferentialCollectionKeys(string yaml)
    {
        Assert.ThrowsAny<YamlException>(() => YamlNode.Parse(yaml));
        Assert.ThrowsAny<YamlException>(() => new YamlSerializer().Deserialize<object>(yaml));
        Assert.Throws<FormatException>(() => YamlFlattener.Flatten(yaml));
    }

    [Fact]
    public void RejectsProgrammaticNodeCyclesBeforeTraversal()
    {
        var sequence = new YamlSequence();
        sequence.Add(sequence);

        Assert.Throws<YamlException>(() => sequence.ToYaml());
        Assert.Throws<YamlException>(() => sequence.DeepClone());
        Assert.Throws<YamlException>(() => new YamlSerializer().Serialize(sequence));
    }

    [Fact]
    public void RejectsProgrammaticMappingCyclesBeforeTraversal()
    {
        var mapping = new YamlMapping();
        mapping.Add("self", mapping);

        Assert.Throws<YamlException>(() => mapping.ToYaml());
        Assert.Throws<YamlException>(() => mapping.DeepClone());
    }

    [Fact]
    public void AllowsSharedNonCyclicNodes()
    {
        var child = new YamlMapping { { "value", new YamlScalar("shared") } };
        var root = new YamlSequence { child, child };

        var parsed = Assert.IsType<YamlSequence>(YamlNode.Parse(root.ToYaml()));
        Assert.Equal(2, parsed.Count);
        Assert.IsType<YamlMapping>(parsed[0]);
        Assert.IsType<YamlMapping>(parsed[1]);
    }

    [Fact]
    public void StopsReadingAtConfiguredInputLimit()
    {
        using var reader = new BoundedProbeReader("0123456789this must not be materialized");
        var serializer = new YamlSerializer(new YamlSerializerOptions { MaxInputLength = 8 });

        var exception = Assert.Throws<YamlException>(() => serializer.Deserialize<string>(reader));

        Assert.Contains("maximum length of 8", exception.Message);
        Assert.Equal(9, reader.CharactersReturned);
        Assert.True(reader.LargestReadRequest <= 9);
        Assert.False(reader.ReadToEndCalled);
    }

    [Fact]
    public void EnforcesAliasCountInDomAndTypedDeserialization()
    {
        const string yaml = "base: &base value\none: *base\ntwo: *base\nthree: *base\n";

        var domException = Assert.Throws<YamlException>(() => YamlNode.Parse(
            yaml,
            YamlParser.DefaultMaxDepth,
            YamlParser.DefaultMaxInputLength,
            maxAliasCount: 2));
        Assert.Contains("alias count of 2", domException.Message);

        var serializer = new YamlSerializer(new YamlSerializerOptions { MaxAliasCount = 2 });
        var typedException = Assert.Throws<YamlException>(() => serializer.Deserialize<Dictionary<string, string>>(yaml));
        Assert.Contains("alias count of 2", typedException.Message);
    }

    [Fact]
    public void RejectsUnsafeDepthOverrides()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => YamlNode.Parse("value", maxDepth: YamlParser.MaximumMaxDepth + 1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new YamlSerializer(new YamlSerializerOptions { MaxDepth = YamlParser.MaximumMaxDepth + 1 }));
    }

    [Fact]
    public void TreatsClrLookingTagsAsData()
    {
        var result = new YamlSerializer().Deserialize<Dictionary<string, string>>(
            "value: !!System.Diagnostics.Process harmless");

        Assert.NotNull(result);
        Assert.Equal("harmless", result["value"]);
    }

    [Theory]
    [InlineData("\"unterminated")]
    [InlineData("key: [")]
    [InlineData("key: {sub:")]
    [InlineData("key: \"\\uD800\"")]
    [InlineData("anchor: &a value\nalias: *missing")]
    public void ConvertsMalformedDocumentsToYamlException(string yaml)
    {
        Assert.Throws<YamlException>(() => YamlNode.Parse(yaml));
    }

    private sealed class BoundedProbeReader(string value) : TextReader
    {
        private int position;

        public int CharactersReturned
        {
            get; private set;
        }

        public int LargestReadRequest
        {
            get; private set;
        }

        public bool ReadToEndCalled
        {
            get; private set;
        }

        public override int Read(char[] buffer, int index, int count)
        {
            LargestReadRequest = Math.Max(LargestReadRequest, count);
            var available = value.Length - position;
            if (available == 0)
            {
                return 0;
            }

            var length = Math.Min(count, available);
            value.CopyTo(position, buffer, index, length);
            position += length;
            CharactersReturned += length;
            return length;
        }

        public override string ReadToEnd()
        {
            ReadToEndCalled = true;
            throw new InvalidOperationException("The entire reader must not be materialized.");
        }
    }
}
