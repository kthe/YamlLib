using System.Globalization;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.NoEmit;
using Perfolizer.Horology;
using Perfolizer.Mathematics.OutlierDetection;
using YamlLib.SizeBenchmarks;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

if (args is ["--verify-fixtures"])
{
    foreach (var size in PerformanceReport.Sizes)
    {
        _ = Fixture.Get(size);
    }

    Console.WriteLine("Verified all three payload sizes across runtime/generated YamlLib, YamlDotNet, and runtime/generated System.Text.Json.");
    return 0;
}

if (args is ["--render-report", var runDirectory, var outputDirectory])
{
    try
    {
        PerformanceReport.Generate(runDirectory, outputDirectory);
        return 0;
    }
    catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or ArgumentException or System.Text.Json.JsonException or KeyNotFoundException)
    {
        Console.Error.WriteLine($"Could not generate the benchmark report: {ex.Message}");
        return 1;
    }
}

// One host per runtime keeps the report quick. Preserve every measured sample.
var job = Job.Default.WithId("Quick")
    .WithToolchain(InProcessNoEmitToolchain.Instance)
    .WithStrategy(RunStrategy.Throughput)
    .WithWarmupCount(2).WithIterationCount(5)
    .WithLaunchCount(1).WithUnrollFactor(1)
    .WithMinInvokeCount(1).WithIterationTime(TimeInterval.FromMilliseconds(10))
    .WithMinIterationTime(TimeInterval.FromMilliseconds(1))
    .WithGcForce(false).WithEvaluateOverhead(false)
    .WithOutlierMode(OutlierMode.DontRemove);

var config = DefaultConfig.Instance.AddJob(job).AddExporter(JsonExporter.Full);
var summaries = BenchmarkSwitcher.FromAssembly(typeof(SizeBenchmarks).Assembly).Run(args, config).ToArray();
return summaries.Length == 1 && !summaries[0].HasCriticalValidationErrors &&
    summaries[0].Reports.Length == PerformanceReport.CasesPerRuntime &&
    summaries[0].Reports.All(report => report.Success && report.ResultStatistics is not null) ? 0 : 1;
