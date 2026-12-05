using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace YamlLib.SourceGeneration.Tests;

public sealed class GeneratorTests
{
    private static readonly MetadataReference[] References =
        [
            .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).Cast<MetadataReference>()
,
            MetadataReference.CreateFromFile(typeof(YamlSerializer).Assembly.Location),
        ];

    [Fact]
    public void GeneratesCompilableDirectAccessAndRebuildsAfterEdit()
    {
        var source = """
            using YamlLib;
            using System.Collections.Generic;
            [YamlSerializable(typeof(Model))]
            public partial class Context : YamlSerializerContext { }
            public class Model { public int Value { get; set; } public List<Model> Children { get; set; } = new(); }
            """;
        var compilation = Compile(source);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new YamlGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var first, out var diagnostics);
        Assert.Empty(diagnostics);
        Assert.Empty(first.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var generated = driver.GetRunResult().GeneratedTrees.Single().ToString();
        Assert.Contains("w.WriteNumberValue((int)v0)", generated);
        Assert.Contains("TryParseInt64(t, out var p)", generated);
        Assert.DoesNotContain("Reflection", generated);
        Assert.DoesNotContain("Expression", generated);
        driver = driver.RunGeneratorsAndUpdateCompilation(Compile(source.Replace("int Value", "string Value")), out var second, out diagnostics);
        Assert.Empty(diagnostics);
        Assert.Empty(second.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains("w.WriteStringValue(v0)", driver.GetRunResult().GeneratedTrees.Single().ToString());
        Assert.Contains("z ? null! : t.ToString()", driver.GetRunResult().GeneratedTrees.Single().ToString());
    }

    [Theory]
    [InlineData("public class Model { public Model(int x) {} }", "parameterless")]
    [InlineData("public class Model { public int Value { get; init; } }", "mutable")]
    [InlineData("public class Model { public readonly int Value; }", "mutable")]
    [InlineData("public class Model { public object Value { get; set; } }", "unsupported")]
    [InlineData("public class Model { public int[,] Value { get; set; } }", "rank one")]
    [InlineData("public class Model { public Dictionary<Model,int> Value { get; set; } }", "scalar key")]
    [InlineData("public class Model { public HashSet<int> Value { get; set; } }", "unsupported")]
    [InlineData("public class Model { [YamlIgnore] public required int Value { get; set; } }", "required")]
    [InlineData("public struct Model { public int Value; }", "unsupported")]
    public void UnsupportedReachableShapesAreActionableErrors(string model, string expected)
    {
        var source = "using YamlLib; using System.Collections.Generic; [YamlSerializable(typeof(Model))] public partial class Context : YamlSerializerContext {} " + model;
        var driver = CSharpGeneratorDriver.Create(new YamlGenerator().AsSourceGenerator()).RunGenerators(Compile(source));
        var diagnostics = driver.GetRunResult().Diagnostics;
        Assert.Contains(diagnostics, d => d.Id == "YAMLGEN001" && d.Severity == DiagnosticSeverity.Error &&
            d.GetMessage().Contains(expected, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(driver.GetRunResult().GeneratedTrees);
    }

    [Fact]
    public void InvalidContextIsDiagnosed()
    {
        var driver = CSharpGeneratorDriver.Create(new YamlGenerator().AsSourceGenerator()).RunGenerators(Compile(
            "using YamlLib; [YamlSerializable(typeof(int))] public class Context : YamlSerializerContext {}"));
        Assert.Contains(driver.GetRunResult().Diagnostics, d => d.Id == "YAMLGEN001" && d.GetMessage().Contains("partial"));
    }

    [Fact]
    public void InheritedMutableMembersAndExplicitNamesCompile()
    {
        var source = """
            using YamlLib;
            [YamlSerializable(typeof(Model))] internal partial class Context : YamlSerializerContext {}
            public class Base { public virtual int Count { get; set; } public string Name { get; set; } = ""; }
            public class Model : Base { [YamlPropertyName("count-value")] public override int Count { get; set; } public bool Flag; }
            """;
        var driver = CSharpGeneratorDriver.Create(new YamlGenerator().AsSourceGenerator()).RunGeneratorsAndUpdateCompilation(Compile(source), out var result, out var errors);
        Assert.Empty(errors);
        Assert.Empty(result.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        var generated = driver.GetRunResult().GeneratedTrees.Single().ToString();
        Assert.Contains("\"count-value\"", generated);
        Assert.Contains("value.@Name", generated);
        Assert.Contains("value.@Flag", generated);
    }

    [Fact]
    public void IgnoredUnsupportedMembersAreNotTraversedAndMultipleContextsCompile()
    {
        var source = """
            using YamlLib;
            [YamlSerializable(typeof(Model))] public partial class First : YamlSerializerContext {}
            [YamlSerializable(typeof(Model))] public partial class Second : YamlSerializerContext {}
            public class Model { [YamlIgnore] public object Unsupported { get; init; } public int @class { get; set; } }
            """;
        var driver = CSharpGeneratorDriver.Create(new YamlGenerator().AsSourceGenerator()).RunGeneratorsAndUpdateCompilation(Compile(source), out var result, out var errors);
        Assert.Empty(errors);
        Assert.Equal(2, driver.GetRunResult().GeneratedTrees.Length);
        Assert.Empty(result.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    private static CSharpCompilation Compile(string source)
    {
        return CSharpCompilation.Create(
        "GeneratedConsumer", [CSharpSyntaxTree.ParseText(source)], References,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }
}
