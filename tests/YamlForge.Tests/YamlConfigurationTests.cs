using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using YamlForge.Configuration;

namespace YamlForge.Tests;

public sealed class YamlConfigurationTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"YamlForge-{Guid.NewGuid():N}");

    public YamlConfigurationTests() => Directory.CreateDirectory(directory);

    [Fact]
    public void BindsNestedObjectsAndArrays()
    {
        Write("settings.yml", "App:\n  Name: test\n  Port: 8080\n  Tags: [one, two]\n");
        using var configuration = Build(new ConfigurationBuilder()
            .SetBasePath(directory).AddYamlFile("settings.yml"));
        var settings = configuration.GetSection("App").Get<YamlSerializerTests.Settings>();
        Assert.NotNull(settings);
        Assert.Equal("test", settings.Name);
        Assert.Equal(8080, settings.Port);
        Assert.Equal(["one", "two"], settings.Tags);
    }

    [Fact]
    public void AppliesEnvironmentThenLaterProviderPrecedence()
    {
        Write("appsettings.yaml", "App: {Name: base, Port: 8080}");
        Write("appsettings.Development.yaml", "App: {Name: development}");
        using var configuration = Build(new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddYamlAppSettings("Development", optional: false, reloadOnChange: false)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = "9090" }));
        Assert.Equal("development", configuration["App:Name"]);
        Assert.Equal("9090", configuration["App:Port"]);
    }

    [Fact]
    public void AddsYamlAppSettingsAfterJsonAndPreservesOtherSources()
    {
        Write("appsettings.json", "{\"App\":{\"Name\":\"json\",\"JsonOnly\":\"old\"}}");
        Write("appsettings.Production.json", "{\"App\":{\"Name\":\"json-env\"}}");
        Write("appsettings.yaml", "App: {Name: yaml, Port: 8080}");
        Write("appsettings.Production.yaml", "App: {Name: yaml-env}");

        var builder = new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Before"] = "kept" })
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile("appsettings.Production.json", optional: true, reloadOnChange: false)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:Port"] = "9090" });
        var first = builder.Sources[0];
        var last = builder.Sources[3];

        builder.AddYamlAppSettings("Production", optional: false, reloadOnChange: false);

        Assert.Same(first, builder.Sources[0]);
        Assert.Same(last, builder.Sources[5]);
        Assert.IsType<Microsoft.Extensions.Configuration.Json.JsonConfigurationSource>(builder.Sources[1]);
        Assert.Equal("appsettings.yaml", Assert.IsType<YamlConfigurationSource>(builder.Sources[2]).Path);
        Assert.IsType<Microsoft.Extensions.Configuration.Json.JsonConfigurationSource>(builder.Sources[3]);
        Assert.Equal("appsettings.Production.yaml", Assert.IsType<YamlConfigurationSource>(builder.Sources[4]).Path);
        using var configuration = Build(builder);
        Assert.Equal("kept", configuration["Before"]);
        Assert.Equal("yaml-env", configuration["App:Name"]);
        Assert.Equal("9090", configuration["App:Port"]);
        Assert.Equal("old", configuration["App:JsonOnly"]);
    }

    [Fact]
    public void AddsArbitrarilyNamedYamlAndYmlFilesAlongsideJson()
    {
        Write("appsettings.json", "{\"Name\":\"json\"}");
        Write("app.config.yaml", "App: {Name: base, BaseOnly: kept}");
        Write("config.local.yml", "App: {Name: local}");
        var builder = new ConfigurationBuilder().SetBasePath(directory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddYamlFile("app.config.yaml")
            .AddYamlFile("config.local.yml");
        using var configuration = Build(builder);
        Assert.Equal("json", configuration["Name"]);
        Assert.Equal("local", configuration["App:Name"]);
        Assert.Equal("kept", configuration["App:BaseOnly"]);
        Assert.Equal(3, builder.Sources.Count);
    }

    [Fact]
    public void EnvironmentFileRemainsOptionalWithRequiredBaseFile()
    {
        Write("appsettings.yaml", "Name: base");
        using var configuration = Build(new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddYamlAppSettings("Missing", optional: false, reloadOnChange: false));
        Assert.Equal("base", configuration["Name"]);
    }

    [Fact]
    public void SupportsOptionalAndRequiredFiles()
    {
        using var configuration = Build(new ConfigurationBuilder()
            .SetBasePath(directory).AddYamlFile("missing.yaml", optional: true));
        Assert.Empty(configuration.AsEnumerable());
        Assert.Throws<FileNotFoundException>(() =>
            new ConfigurationBuilder().SetBasePath(directory).AddYamlFile("missing.yaml").Build());
    }

    [Fact]
    public void SupportsExplicitFileProviderAndSourceConfiguration()
    {
        Write("custom.yaml", "Name: custom");
        using var files = new PhysicalFileProvider(directory);
        using var configuration = Build(new ConfigurationBuilder()
            .AddYamlFile(files, "custom.yaml", optional: false, reloadOnChange: false));
        Assert.Equal("custom", configuration["Name"]);
        using var configured = Build(new ConfigurationBuilder()
            .AddYamlFile(source =>
            {
                source.FileProvider = files;
                source.Path = "custom.yaml";
            }));
        Assert.Equal("custom", configured["Name"]);
    }

    [Fact]
    public void ReportsInvalidYamlWithFileContext()
    {
        Write("invalid.yaml", "Name: [unterminated");
        var exception = Assert.Throws<InvalidDataException>(() =>
            new ConfigurationBuilder().SetBasePath(directory).AddYamlFile("invalid.yaml").Build());
        Assert.Contains("invalid.yaml", exception.Message);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Fact]
    public void ProviderLeavesStreamOpenAndReplacesOldValuesOnLoad()
    {
        var provider = new YamlConfigurationProvider(new YamlConfigurationSource());
        using var initial = new MemoryStream(Encoding.UTF8.GetBytes("Old: value"));
        provider.Load(initial);
        Assert.True(initial.CanRead);
        Assert.True(provider.TryGet("Old", out _));
        using var next = new MemoryStream(Encoding.UTF8.GetBytes("New: value"));
        provider.Load(next);
        Assert.False(provider.TryGet("Old", out _));
        Assert.True(provider.TryGet("New", out var value));
        Assert.Equal("value", value);
    }

    [Fact]
    public async Task ReloadsWhenFileChanges()
    {
        Write("reload.yaml", "Name: before");
        using var files = new PhysicalFileProvider(directory);
        using var configuration = Build(new ConfigurationBuilder()
            .AddYamlFile(source =>
            {
                source.FileProvider = files;
                source.Path = "reload.yaml";
                source.ReloadOnChange = true;
                source.ReloadDelay = 50;
            }));
        Assert.Equal("before", configuration["Name"]);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = configuration.GetReloadToken().RegisterChangeCallback(
            _ => changed.TrySetResult(), null);
        Write("reload.yaml", "Name: after");
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal("after", configuration["Name"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("../Production")]
    [InlineData("..\\Production")]
    [InlineData("C:Production")]
    public void RejectsInvalidEnvironmentNames(string environmentName) =>
        Assert.Throws<ArgumentException>(() =>
            new ConfigurationBuilder().AddYamlAppSettings(environmentName));

    [Fact]
    public void ValidatesExtensionArguments()
    {
        Assert.Throws<ArgumentNullException>(() =>
            YamlConfigurationExtensions.AddYamlFile(null!, "settings.yaml"));
        Assert.Throws<ArgumentException>(() => new ConfigurationBuilder().AddYamlFile(""));
        Assert.Throws<ArgumentNullException>(() =>
            new ConfigurationBuilder().AddYamlFile((Action<YamlConfigurationSource>)null!));
    }

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(directory, name), text);

    private static ConfigurationRoot Build(IConfigurationBuilder builder) =>
        (ConfigurationRoot)builder.Build();

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
