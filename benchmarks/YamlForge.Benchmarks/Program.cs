using BenchmarkDotNet.Running;
using YamlForge.Benchmarks;

if (args is ["--corpus-manifest"])
{
    BenchmarkCorpus.WriteManifest(Console.Out);
    return;
}

if (args is ["--generate-shared-corpus"])
{
    BenchmarkCorpus.GenerateSharedCorpus(BenchmarkCorpus.DefaultDataDirectory);
    Console.WriteLine($"Generated YAML fixtures in {BenchmarkCorpus.DefaultDataDirectory}");
    return;
}

if (args is ["--generate-shared-corpus", var directory])
{
    BenchmarkCorpus.GenerateSharedCorpus(directory);
    Console.WriteLine($"Generated YAML fixtures in {directory}");
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(YamlDocumentBenchmarks).Assembly).Run(args);
