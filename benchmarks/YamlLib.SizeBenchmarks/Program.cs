using BenchmarkDotNet.Configs;
using Perfolizer.Horology;
using Perfolizer.Mathematics.OutlierDetection;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.NoEmit;

// One host per runtime; no generated project or child process per benchmark.
// Short adaptive iterations keep this a bounded screen, not a precision ranking.
var forwarded = args.Where(a => a != "--thorough").ToArray();
var job = args.Contains("--thorough")
    ? Job.Default.WithId("Thorough")
    : Job.Default.WithId("Quick")
        .WithToolchain(InProcessNoEmitToolchain.Default)
        .WithStrategy(RunStrategy.Throughput)
        .WithWarmupCount(2).WithIterationCount(5)
        .WithLaunchCount(1).WithUnrollFactor(1)
        .WithMinInvokeCount(1).WithIterationTime(TimeInterval.FromMilliseconds(10))
        .WithMinIterationTime(TimeInterval.FromMilliseconds(1))
        .WithGcForce(false).WithEvaluateOverhead(false)
        .WithOutlierMode(OutlierMode.DontRemove);
var config = DefaultConfig.Instance.AddJob(job).AddExporter(JsonExporter.Full);
var summaries = BenchmarkSwitcher.FromAssembly(typeof(SizeBenchmarks).Assembly).Run(forwarded, config).ToArray();
return summaries.Length > 0 && summaries.All(s => !s.HasCriticalValidationErrors &&
    s.Reports.Count() == 18 && s.Reports.All(r => r.Success && r.ResultStatistics is not null)) ? 0 : 1;
