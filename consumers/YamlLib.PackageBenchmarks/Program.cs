using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(TypedPackageBenchmarks).Assembly).Run(args);
