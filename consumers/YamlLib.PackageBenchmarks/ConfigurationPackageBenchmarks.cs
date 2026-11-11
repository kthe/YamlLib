using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class ConfigurationPackageBenchmarks
{
    private const string FixturePath = @"C:\temp77\perf\appsettings-large.yaml";
    private PhysicalFileProvider files = null!;
    private string fileName = null!;

    [GlobalSetup]
    public void Setup()
    {
        if (!File.Exists(FixturePath)) throw new FileNotFoundException("Shared appsettings fixture missing.", FixturePath);
        fileName = Path.GetFileName(FixturePath);
        files = new PhysicalFileProvider(Path.GetDirectoryName(FixturePath)!);
        using var native = BuildYamlLib();
        using var existing = BuildNetEscapades();
        var left = LeafValues(native);
        var right = LeafValues(existing);
        if (left.Count != right.Count ||
            left.Any(pair => !right.TryGetValue(pair.Key, out var value) || value != pair.Value))
            throw new InvalidOperationException("Configuration providers disagree on the shared appsettings fixture.");
        if (native["Workers:49:Name"] != "worker-049")
            throw new InvalidOperationException("The shared appsettings fixture was not fully loaded.");
    }

    [GlobalCleanup]
    public void Cleanup() => files.Dispose();

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("ConfigurationBuildFile")]
    public string? LoadNetEscapades()
    {
        using var config = BuildNetEscapades();
        return config["Workers:49:Name"];
    }

    [Benchmark]
    [BenchmarkCategory("ConfigurationBuildFile")]
    public string? LoadYamlLib()
    {
        using var config = BuildYamlLib();
        return config["Workers:49:Name"];
    }

    private ConfigurationRoot BuildYamlLib()
    {
        var builder = new ConfigurationBuilder();
        YamlLib.Configuration.YamlConfigurationExtensions.AddYamlFile(
            builder, files, fileName, optional: false, reloadOnChange: false);
        return (ConfigurationRoot)builder.Build();
    }

    private ConfigurationRoot BuildNetEscapades()
    {
        var builder = new ConfigurationBuilder();
        Microsoft.Extensions.Configuration.YamlConfigurationExtensions.AddYamlFile(
            builder, files, fileName, optional: false, reloadOnChange: false);
        return (ConfigurationRoot)builder.Build();
    }

    private static Dictionary<string, string> LeafValues(IConfigurationRoot configuration) =>
        configuration.AsEnumerable()
            .Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => Normalize(pair.Value!), StringComparer.OrdinalIgnoreCase);

    private static string Normalize(string value) =>
        value.Equals("true", StringComparison.OrdinalIgnoreCase) ? "true" :
        value.Equals("false", StringComparison.OrdinalIgnoreCase) ? "false" : value;
}
