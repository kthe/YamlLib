namespace YamlLib.Tests;

public sealed class YamlSerializerTests
{
    private readonly YamlSerializer yaml = new();

    [Fact]
    public void RoundTripsObjectsWithCamelCaseNames()
    {
        var input = new Settings { Name = "hello: # yaml", Port = 8080, Tags = ["one", "two"] };
        var text = yaml.Serialize(input);
        Assert.Contains("name:", text);
        var result = yaml.Deserialize<Settings>(text);
        Assert.NotNull(result);
        Assert.Equal(input.Name, result.Name);
        Assert.Equal(input.Port, result.Port);
        Assert.Equal(input.Tags, result.Tags);
    }

    [Fact]
    public void SupportsReadersWritersAndBlockScalars()
    {
        using var reader = new StringReader("name: |\n  line one\n  line two\nport: 42\n");
        var result = yaml.Deserialize<Settings>(reader);
        Assert.NotNull(result);
        Assert.Equal("line one\nline two\n", result.Name);
        using var writer = new StringWriter();
        yaml.Serialize(writer, result);
        writer.Write("# still open");
        Assert.Contains("port: 42", writer.ToString());
        Assert.Equal(-1, reader.Peek());
    }

    [Fact]
    public void SupportsAnchorsAndAliasesForGeneralYaml()
    {
        var result = yaml.Deserialize<Dictionary<string, Settings>>(
            "first: &defaults\n  name: shared\n  port: 8080\nsecond: *defaults\n");
        Assert.NotNull(result);
        Assert.Equal("shared", result["second"].Name);
        Assert.Same(result["first"], result["second"]);
    }

    [Theory]
    [InlineData("name: first\nname: second\n")]
    [InlineData("name: [broken")]
    [InlineData("unknownProperty: rejected")]
    public void RejectsInvalidOrAmbiguousObjects(string text)
    {
        Assert.ThrowsAny<YamlException>(() => yaml.Deserialize<Settings>(text));
    }

    [Fact]
    public void SupportsEmptyAndNullDocuments()
    {
        Assert.Null(yaml.Deserialize<Settings>(""));
        Assert.Null(yaml.Deserialize<Settings>("null"));
    }

    [Fact]
    public void EnforcesConfiguredMaximumInputLength()
    {
        var limited = new YamlSerializer(new YamlSerializerOptions { MaxInputLength = 8 });

        var exception = Assert.Throws<YamlException>(() => limited.Deserialize<Settings>("name: long"));

        Assert.Contains("maximum length of 8", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReusesSerializerAcrossConcurrentOperations()
    {
        await Parallel.ForEachAsync(Enumerable.Range(0, 100), async (index, _) =>
        {
            await Task.Yield();
            var input = new Settings { Name = $"value-{index}", Port = index };
            var result = yaml.Deserialize<Settings>(yaml.Serialize(input));
            Assert.NotNull(result);
            Assert.Equal(input.Name, result.Name);
            Assert.Equal(index, result.Port);
        });
    }

    [Fact]
    public async Task ReadsAndWritesUtf8FilesSynchronouslyAndAsynchronously()
    {
        var path = Path.GetTempFileName();
        try
        {
            var input = new Settings { Name = "caf\u00e9 \u65e5\u672c", Port = 42 };
            yaml.WriteFile(path, input);
            Assert.Equal(input.Name, yaml.ReadFile<Settings>(path)?.Name);
            await yaml.WriteFileAsync(path, input);
            Assert.Equal(input.Name, (await yaml.ReadFileAsync<Settings>(path))?.Name);
            var bytes = await File.ReadAllBytesAsync(path);
            Assert.False(bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task HonorsCanceledFileOperationsWithoutOverwritingFile()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "original");
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => yaml.WriteFileAsync(path, new Settings(), cancellation.Token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => yaml.ReadFileAsync<Settings>(path, cancellation.Token));
            Assert.Equal("original", await File.ReadAllTextAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ValidatesArguments()
    {
        Assert.Throws<ArgumentNullException>(() => yaml.Deserialize<Settings>((string)null!));
        Assert.Throws<ArgumentNullException>(() => yaml.Deserialize<Settings>((TextReader)null!));
        Assert.Throws<ArgumentNullException>(() => yaml.Serialize(null!, new Settings()));
        Assert.Throws<ArgumentException>(() => yaml.ReadFile<Settings>(" "));
        Assert.Throws<ArgumentException>(() => yaml.WriteFile("", new Settings()));
    }

    public sealed class Settings
    {
        public string Name { get; set; } = "";
        public int Port
        {
            get; set;
        }
        public string[] Tags { get; set; } = [];
    }
}
