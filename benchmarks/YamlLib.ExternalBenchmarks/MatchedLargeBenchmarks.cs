using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using BenchmarkDotNet.Attributes;

[MemoryDiagnoser]
public class MatchedLargeBenchmarks
{
    private Func<string, LargeDocument?> before = null!;
    private Func<string, LargeDocument?> after = null!;
    private string yaml = null!;

    [Params(16, 64, 128)]
    public int TargetMiB { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var path = Path.Combine(LargeDocumentGenerator.FindRepositoryRoot(), "artifacts", "public-benchmark-data", "large-typed-yaml", $"typed-{TargetMiB}mib.yml");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var expected = LargeDocumentGenerator.Create(TargetMiB, path);
        yaml = File.ReadAllText(path, Encoding.UTF8);

        var context = new AssemblyLoadContext("Large benchmark baseline");
        using var archive = ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "baseline.nupkg"));
        using var stream = archive.GetEntry($"lib/net{Environment.Version.Major}.0/YamlLib.dll")!.Open();
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        memory.Position = 0;
        var assembly = context.LoadFromStream(memory);
        var optionsType = assembly.GetType("YamlLib.YamlSerializerOptions", true)!;
        var options = Activator.CreateInstance(optionsType)!;
        optionsType.GetProperty("MaxInputLength")!.SetValue(options, int.MaxValue);
        optionsType.GetProperty("MaxDepth")!.SetValue(options, 128);
        var serializerType = assembly.GetType("YamlLib.YamlSerializer", true)!;
        var previous = Activator.CreateInstance(serializerType, options)!;
        var method = serializerType.GetMethods().Single(m => m.Name == "Deserialize" && m.IsGenericMethodDefinition &&
            m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));
        before = (Func<string, LargeDocument?>)method.MakeGenericMethod(typeof(LargeDocument)).CreateDelegate(typeof(Func<string, LargeDocument?>), previous);
        var current = new YamlLib.YamlSerializer(new YamlLib.YamlSerializerOptions { MaxInputLength = int.MaxValue, MaxDepth = 128 });
        after = current.Deserialize<LargeDocument>;
        var previousValue = before(yaml) ?? throw new InvalidOperationException("Baseline returned null.");
        var currentValue = after(yaml) ?? throw new InvalidOperationException("Candidate returned null.");
        if (!LargeDocumentComparer.Equivalent(expected, previousValue) || !LargeDocumentComparer.Equivalent(expected, currentValue))
            throw new InvalidOperationException("Deserializers disagree with the generated model.");
    }

    [Benchmark(Baseline = true)] public LargeDocument? Before() => before(yaml);
    [Benchmark] public LargeDocument? After() => after(yaml);
}
