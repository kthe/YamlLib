using System.IO.Compression;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Model = TypedThroughputBenchmarks.Envelope;

// Both versions use the same model, runtime, input and delegate call boundary.
// An isolated load context allows the unchanged published preview assembly to coexist with the candidate.
internal sealed class BaselineLibrary
{
    private readonly AssemblyLoadContext context = new("YamlLib baseline");
    public Type SerializerType { get; }

    public BaselineLibrary()
    {
        using var archive = ZipFile.OpenRead(Path.Combine(AppContext.BaseDirectory, "baseline.nupkg"));
        using var stream = archive.GetEntry($"lib/net{Environment.Version.Major}.0/YamlLib.dll")!.Open();
        using var assemblyBytes = new MemoryStream();
        stream.CopyTo(assemblyBytes);
        assemblyBytes.Position = 0;
        SerializerType = context.LoadFromStream(assemblyBytes).GetType("YamlLib.YamlSerializer", throwOnError: true)!;
    }

    public static MethodInfo WriteMethod(Type type) => type.GetMethods().Single(m =>
        m.Name == "Serialize" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1).MakeGenericMethod(typeof(Model));

    public static MethodInfo ReadMethod(Type type) => type.GetMethods().Single(m =>
        m.Name == "Deserialize" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1 &&
        m.GetParameters()[0].ParameterType == typeof(string)).MakeGenericMethod(typeof(Model));

    public static Func<Model, string> FirstWrite(Type type)
    {
        var model = Expression.Parameter(typeof(Model));
        return Expression.Lambda<Func<Model, string>>(
            Expression.Call(Expression.New(type), WriteMethod(type), model), model).Compile();
    }
}

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class MatchedThroughputBenchmarks
{
    private Func<Model, string> beforeWrite = null!, afterWrite = null!;
    private Func<string, Model?> beforeRead = null!, afterRead = null!;
    private Model model = null!;
    private string yaml = null!;

    [Params("Small", "Records", "Text")]
    public string Shape { get; set; } = "Small";

    [GlobalSetup]
    public void Setup()
    {
        var fixture = new TypedThroughputBenchmarks { Shape = Shape };
        fixture.Setup();
        model = fixture.Model;
        yaml = fixture.YamlText;
        var baseline = new BaselineLibrary();
        var previous = Activator.CreateInstance(baseline.SerializerType)!;
        beforeWrite = (Func<Model, string>)BaselineLibrary.WriteMethod(baseline.SerializerType).CreateDelegate(typeof(Func<Model, string>), previous);
        beforeRead = (Func<string, Model?>)BaselineLibrary.ReadMethod(baseline.SerializerType).CreateDelegate(typeof(Func<string, Model?>), previous);
        var candidate = new YamlLib.YamlSerializer();
        afterWrite = candidate.Serialize<Model>;
        afterRead = candidate.Deserialize<Model>;
        if (beforeWrite(model) != afterWrite(model) ||
            JsonSerializer.Serialize(beforeRead(yaml)) != JsonSerializer.Serialize(afterRead(yaml)))
            throw new InvalidOperationException("Baseline and candidate disagree.");
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Read")]
    public Model? BeforeRead() => beforeRead(yaml);
    [Benchmark, BenchmarkCategory("Read")]
    public Model? AfterRead() => afterRead(yaml);
    [Benchmark(Baseline = true), BenchmarkCategory("Write")]
    public string BeforeWrite() => beforeWrite(model);
    [Benchmark, BenchmarkCategory("Write")]
    public string AfterWrite() => afterWrite(model);
}

[MemoryDiagnoser]
public class MatchedMetadataBenchmarks
{
    private Func<Model, string> before = null!, after = null!;
    private Model model = null!;

    [GlobalSetup]
    public void Setup()
    {
        var fixture = new TypedThroughputBenchmarks { Shape = "Small" };
        fixture.Setup();
        model = fixture.Model;
        before = BaselineLibrary.FirstWrite(new BaselineLibrary().SerializerType);
        after = BaselineLibrary.FirstWrite(typeof(YamlLib.YamlSerializer));
        if (before(model) != after(model)) throw new InvalidOperationException("Cold writers disagree.");
    }

    [Benchmark(Baseline = true)] public string Before() => before(model);
    [Benchmark] public string After() => after(model);
}
