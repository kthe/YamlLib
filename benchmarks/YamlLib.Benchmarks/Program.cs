using BenchmarkDotNet.Running;
using YamlLib.Benchmarks;

if (args is ["--corpus-manifest"])
{
    BenchmarkCorpus.WriteManifest(Console.Out);
    return;
}

if (args is ["--generate-shared-corpus", var directory])
{
    BenchmarkCorpus.GenerateSharedCorpus(directory);
    Console.WriteLine($"Generated YAML fixtures in {directory}");
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(YamlDocumentBenchmarks).Assembly).Run(args);
