using BenchmarkDotNet.Running;
using YamlLib.Benchmarks;

BenchmarkSwitcher.FromAssembly(typeof(YamlDocumentBenchmarks).Assembly).Run(args);
