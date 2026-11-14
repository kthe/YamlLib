using BenchmarkDotNet.Running;

if (args.Length > 0 && args[0] == "--generate-large-yaml")
{
    var sizes = args.Length == 1 ? [16, 64, 128] : args.Skip(1).Select(int.Parse).ToArray();
    foreach (var size in sizes)
    {
        var output = Path.Combine(LargeDocumentGenerator.FindRepositoryRoot(), "artifacts", "public-benchmark-data", "large-typed-yaml", $"typed-{size}mib.yml");
        LargeDocumentGenerator.Create(size, output);
    }
    return;
}

if (args.Length == 2 && args[0] == "--verify-large-typed")
{
    var benchmark = new LargeTypedYamlBenchmarks { TargetMiB = int.Parse(args[1]) };
    benchmark.Setup();
    Console.WriteLine($"Typed round-trip equivalence passed for the {args[1]} MiB target.");
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(RealWorldYamlBenchmarks).Assembly).Run(args);
