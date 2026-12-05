using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace YamlLib.SizeBenchmarks;

internal sealed record RunMetadata(
    string StartedUtc, string Commit, string SourceState, int[] RuntimeMajors,
    double BuildSeconds, double ElapsedSeconds, bool IsReference);

internal sealed record InputSize(
    string Name, int Records, int YamlBytes, int JsonBytes, string YamlSha256, string JsonSha256);

internal sealed record Measurement(
    string Operation, string Size, string Library, int Runtime, double Mean, double Error, long Allocation);

/// <summary>Records the actual assembly informational versions loaded by a benchmark host.</summary>
/// <param name="YamlLib">The source-built YAML library version, including source revision.</param>
/// <param name="YamlDotNet">The YamlDotNet informational version.</param>
/// <param name="SystemTextJson">The shared-framework JSON library informational version.</param>
/// <param name="BenchmarkDotNet">The benchmark runner informational version.</param>
internal sealed record BenchmarkVersions(
    string YamlLib,
    string YamlDotNet,
    string SystemTextJson,
    string BenchmarkDotNet);

internal sealed record BenchmarkHost(
    string Runtime, string Os, string Cpu, string Architecture, string BenchmarkDotNet,
    string Sdk, BenchmarkVersions Versions);

internal static class PerformanceReport
{
    /// <summary>Captures loaded library versions outside the measured operations.</summary>
    /// <param name="fixtureDirectory">The directory containing this runtime's input fixtures.</param>
    public static void WriteVersions(string fixtureDirectory)
    {
        var versions = new BenchmarkVersions(
            InformationalVersion(typeof(YamlSerializer).Assembly),
            InformationalVersion(typeof(YamlDotNet.Serialization.SerializerBuilder).Assembly),
            InformationalVersion(typeof(JsonSerializer).Assembly),
            InformationalVersion(typeof(BenchmarkDotNet.Configs.ManualConfig).Assembly));
        var json = JsonSerializer.Serialize(versions);
        var path = Path.Combine(fixtureDirectory, "versions.json");
        File.WriteAllText(path, json);
    }

    /// <summary>Gets the package/build version rather than the assembly's compatibility version.</summary>
    /// <param name="assembly">The assembly actually loaded for the measurement.</param>
    /// <returns>The informational version, including any source revision.</returns>
    /// <exception cref="InvalidOperationException">The assembly has no informational version.</exception>
    private static string InformationalVersion(Assembly assembly)
    {
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? throw new InvalidOperationException($"Missing informational version for {assembly.FullName}.");
        return version;
    }

    /// <summary>Builds a compact chart legend from captured host metadata.</summary>
    /// <param name="host">The host and dependency versions belonging to the measured runtime.</param>
    /// <returns>The runtime, library, benchmark runner, and SDK version labels.</returns>
    internal static string VersionLegend(BenchmarkHost host)
    {
        var runtime = host.Runtime.Split('(')[0].Trim();
        var versions = host.Versions;
        var legend = $"{runtime}: YamlLib {versions.YamlLib.Split('+')[0]} (source); "
            + $"YamlDotNet {versions.YamlDotNet.Split('+')[0]}; "
            + $"System.Text.Json {versions.SystemTextJson.Split('+')[0]}; "
            + $"BenchmarkDotNet {versions.BenchmarkDotNet.Split('+')[0]}; SDK {host.Sdk}";
        return legend;
    }

    internal static readonly string[] Operations = ["Read", "Write"];
    internal static readonly string[] Sizes = ["Small", "Medium", "Large"];
    internal static readonly string[] Libraries =
    [
        "YamlDotNet",
        "YamlLib",
        "YamlLib (generated)",
        "System.Text.Json",
        "System.Text.Json (generated)",
    ];
    internal static int CasesPerRuntime
    {
        get
        {
            return Operations.Length * Sizes.Length * Libraries.Length;
        }
    }

    public static void Generate(string runDirectory, string outputDirectory)
    {
        var metadata = JsonSerializer.Deserialize<RunMetadata>(File.ReadAllText(Path.Combine(runDirectory, "run.json")))
            ?? throw new InvalidDataException("Missing run metadata.");
        var runtimes = metadata.RuntimeMajors;
        if (runtimes is not ([10] or [11] or [10, 11]) || (metadata.IsReference && runtimes.Length != 2))
        {
            throw new InvalidDataException("Unexpected runtime matrix.");
        }

        InputSize[]? inputs = null;
        var hosts = new List<BenchmarkHost>();
        var measurements = new List<Measurement>();
        foreach (var runtime in runtimes)
        {
            var directory = Path.Combine(runDirectory, $"net{runtime}");
            var runtimeInputs = ReadInputs(Path.Combine(directory, "fixtures"));
            if (inputs is not null && !inputs.SequenceEqual(runtimeInputs))
            {
                throw new InvalidDataException("The generated inputs differ across runtimes.");
            }

            inputs = runtimeInputs;
            ReadMeasurements(directory, runtime, hosts, measurements);
        }

        // Index only a complete matrix. Missing or duplicate measurements prevent publication.
        var index = measurements.ToDictionary(row => (row.Operation, row.Size, row.Library, row.Runtime));
        var ordered = (from operation in Operations
                       from size in Sizes
                       from library in Libraries
                       from runtime in runtimes
                       select index[(operation, size, library, runtime)]).ToArray();
        if (ordered.Length != index.Count)
        {
            throw new InvalidDataException("Unexpected rows in the measurement matrix.");
        }

        var baselines = ordered.Where(row => row.Library == Libraries[0] && row.Runtime == runtimes[0])
            .ToDictionary(row => (row.Operation, row.Size));
        if (baselines.Values.Any(row => row.Allocation == 0))
        {
            throw new InvalidDataException("Missing YamlDotNet baseline allocation.");
        }

        var csv = BuildCsv(ordered);
        var speed = PerformanceCharts.Draw(inputs!, ordered, baselines, runtimes[0], hosts, speed: true);
        var allocation = PerformanceCharts.Draw(inputs!, ordered, baselines, runtimes[0], hosts, speed: false);
        var html = BuildHtml(metadata, hosts, inputs!, ordered, csv, speed, allocation);

        Directory.CreateDirectory(outputDirectory);
        if (metadata.IsReference)
        {
            Publish(Path.Combine(outputDirectory, "speed.svg"), speed);
            Publish(Path.Combine(outputDirectory, "allocation.svg"), allocation);
            Publish(Path.Combine(outputDirectory, "measurements.csv"), csv);
        }
        Publish(Path.Combine(outputDirectory, "report.html"), html);
    }

    private static InputSize[] ReadInputs(string directory)
    {
        (int Bytes, int Records)[] expected = [(768, 2), (4096, 16), (262144, 1024)];
        return [.. Sizes.Select((size, index) =>
        {
            var yaml = File.ReadAllBytes(Path.Combine(directory, size + ".yaml"));
            var json = File.ReadAllBytes(Path.Combine(directory, size + ".json"));
            if (yaml.Length != expected[index].Bytes || json.Length == 0)
            {
                throw new InvalidDataException($"Invalid UTF-8 input size for {size}.");
            }

            return new InputSize(size, expected[index].Records, yaml.Length, json.Length,
                Convert.ToHexString(SHA256.HashData(yaml)), Convert.ToHexString(SHA256.HashData(json)));
        })];
    }

    private static void ReadMeasurements(
        string directory, int runtime, List<BenchmarkHost> hosts, List<Measurement> measurements)
    {
        var path = Path.Combine(directory, "results", $"{typeof(SizeBenchmarks).FullName}-report-full.json");
        using var export = JsonDocument.Parse(File.ReadAllText(path));
        var host = export.RootElement.GetProperty("HostEnvironmentInfo");
        var runtimeName = host.GetProperty("RuntimeVersion").GetString() ?? "";
        if (!runtimeName.StartsWith($".NET {runtime}.0", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unexpected benchmark runtime: {runtimeName}.");
        }

        var versionsPath = Path.Combine(directory, "fixtures", "versions.json");
        var versions = JsonSerializer.Deserialize<BenchmarkVersions>(File.ReadAllText(versionsPath))
            ?? throw new InvalidDataException($"Missing captured library versions: {versionsPath}. Rerun the benchmark.");
        // Missing fields must not produce an apparently complete provenance legend.
        if (new[] { versions.YamlLib, versions.YamlDotNet, versions.SystemTextJson, versions.BenchmarkDotNet }
            .Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidDataException($"Incomplete captured library versions: {versionsPath}. Rerun the benchmark.");
        }

        hosts.Add(new BenchmarkHost(
            runtimeName,
            HostField("OsVersion"),
            HostField("ProcessorName"),
            HostField("Architecture"),
            HostField("BenchmarkDotNetVersion"),
            HostField("DotNetCliVersion"),
            versions));

        string HostField(string field) => host.GetProperty(field).GetString() ?? "Unavailable";

        var results = export.RootElement.GetProperty("Benchmarks");
        if (results.GetArrayLength() != CasesPerRuntime)
        {
            throw new InvalidDataException($"Expected {CasesPerRuntime} completed benchmarks on .NET {runtime}.");
        }

        foreach (var result in results.EnumerateArray())
        {
            var method = result.GetProperty("Method").GetString() ?? "";
            var operation = Operations.Single(op => method.StartsWith(op, StringComparison.Ordinal));
            var library = method[operation.Length..] switch
            {
                "YamlLib" => "YamlLib",
                "YamlLibGenerated" => "YamlLib (generated)",
                "YamlDotNet" => "YamlDotNet",
                "Json" => "System.Text.Json",
                "JsonGenerated" => "System.Text.Json (generated)",
                _ => throw new InvalidDataException($"Unknown benchmark method {method}.")
            };
            var size = Sizes.Single(size => result.GetProperty("Parameters").GetString() == $"Size={size}");
            var stats = result.GetProperty("Statistics");
            var mean = stats.GetProperty("Mean").GetDouble();
            var error = stats.GetProperty("ConfidenceInterval").GetProperty("Margin").GetDouble();
            var bytes = result.GetProperty("Memory").GetProperty("BytesAllocatedPerOperation").GetInt64();
            if (stats.GetProperty("N").GetInt32() != 5 || !double.IsFinite(mean) || mean <= 0 ||
                !double.IsFinite(error) || error < 0 || bytes < 0)
            {
                throw new InvalidDataException($"Incomplete timing or allocation for {method}, {size}, .NET {runtime}.");
            }

            measurements.Add(new Measurement(operation, size, library, runtime, mean, error, bytes));
        }
    }

    private static string BuildCsv(IEnumerable<Measurement> rows)
    {
        var csv = new StringBuilder("Operation,Size,Library,Runtime,MeanNanosecondsPerOperation,ConfidenceIntervalHalfWidthNanoseconds,AllocatedBytesPerOperation\n");
        foreach (var row in rows)
        {
            csv.Append(CultureInfo.InvariantCulture,
                $"{row.Operation},{row.Size},{row.Library},.NET {row.Runtime},{row.Mean:R},{row.Error:R},{row.Allocation}\n");
        }

        return csv.ToString();
    }

    private static string BuildHtml(RunMetadata run, IEnumerable<BenchmarkHost> hosts, InputSize[] inputs,
        Measurement[] rows, string csv, string speed, string allocation)
    {
        var details = new StringBuilder();
        foreach (var host in hosts)
        {
            details.Append($"<li>{Encode(host.Runtime)} · {Encode(host.Cpu)} · {Encode(host.Os)} · {Encode(host.Architecture)} · BenchmarkDotNet {Encode(host.BenchmarkDotNet)}</li>");
            details.Append($"<li>{Encode(VersionLegend(host))}</li>");
            var versions = JsonSerializer.Serialize(host.Versions);
            details.Append($"<li>Full assembly informational versions: <code>{Encode(versions)}</code></li>");
        }

        var values = new StringBuilder();
        foreach (var row in rows)
        {
            values.Append(CultureInfo.InvariantCulture,
                $"<tr><td>{row.Operation} {row.Size.ToLowerInvariant()}</td><td>{row.Library}</td><td>.NET {row.Runtime}</td><td>{row.Mean:R}</td><td>{row.Error:R}</td><td>{row.Allocation}</td></tr>");
        }

        var inputRows = new StringBuilder();
        var fixtures = new StringBuilder();
        foreach (var input in inputs)
        {
            inputRows.Append(CultureInfo.InvariantCulture,
                $"<tr><th scope=\"row\">{input.Name}</th><td>{input.YamlBytes:N0} B</td><td>{input.JsonBytes:N0} B</td><td>{input.Records:N0}</td></tr>");
            fixtures.Append($"<li><strong>{input.Name}</strong><br>YAML SHA-256 <code>{input.YamlSha256}</code><br>JSON SHA-256 <code>{input.JsonSha256}</code></li>");
        }

        var title = run.IsReference ? "YamlLib performance — repository reference" : "YamlLib performance — local run";
        var csvData = Convert.ToBase64String(Encoding.UTF8.GetBytes(csv));
        var duration = FormattableString.Invariant($"{run.ElapsedSeconds:F1} s through measurements ({run.BuildSeconds:F1} s for setup/build)");
        return $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{title}}</title>
            <style>
            body{font:16px/1.5 system-ui,sans-serif;color:#20314a;background:#fff;margin:0}
            main{max-width:1120px;padding:24px;margin:auto} h1,h2{line-height:1.2}
            .chart,.data{overflow:auto} .chart svg{display:block;width:100%;height:auto;min-width:1100px}
            details{margin:1rem 0} summary{cursor:pointer;font-weight:650} table{width:100%;border-collapse:collapse}
            th,td{padding:7px 10px;border-bottom:1px solid #dfe5ec;text-align:left;white-space:nowrap}
            td:nth-child(n+4),th:nth-child(n+4),.inputs td,.inputs thead th:not(:first-child){text-align:right;font-variant-numeric:tabular-nums}
            code{overflow-wrap:anywhere} a{color:#1c548d}
            </style>
            </head>
            <body><main>
            <h1>{{title}}</h1>
            <p>{{Encode(run.StartedUtc)}} · {{duration}} · Source <code>{{Encode(run.Commit)}}</code> ({{Encode(run.SourceState)}})</p>
            <h2>What this measures</h2>
            <p>YamlLib runtime, YamlLib source-generated, and YamlDotNet read identical YAML. Runtime and source-generated System.Text.Json read equivalent JSON. All paths read text into the same C# model and write that model back to a string. The mixed records contain whole numbers, decimals, fractional values, booleans, text, and optional values.</p>
            <div class="data"><table class="inputs">
            <thead><tr><th scope="col">Input</th><th scope="col">YAML</th><th scope="col">JSON</th><th scope="col">Records</th></tr></thead>
            <tbody>{{inputRows}}</tbody></table></div>
            <h2>How it runs</h2>
            <p>Before timing, the benchmark checks that each reader preserves every value and that all YAML readers accept all YAML writers’ output. Runtime and generated output must be byte-for-byte identical for both YamlLib and System.Text.Json. The generated serializers require generated contracts, so these measurements cannot silently fall back to reflection. Timing uses two warmups and five measured iterations per case with a 10 ms iteration target, tiered compilation disabled, and warmed serializer settings. File I/O and first-use metadata construction are outside the measurement.</p>
            <h2>Why generation results differ</h2>
            <p>YamlLib source generation replaces first-use reflection and expression compilation with generated member and collection delegates. Once a contract is cached, both modes still use the same YAML parser, token recorder, object materializer, writer, safety checks, and type dispatch. Source generation therefore should not be expected to produce the same steady-state speedup as a direct System.Text.Json generated converter. A similar timing here is not evidence that generation is unused: it confirms that the current runtime and generated paths share most warmed work.</p>
            <p>YamlLib generation provides compile-time diagnostics and a strict no-reflection contract boundary; this report does not measure those properties. It does not prove Native AOT or trimming compatibility. If steady-state YAML speed becomes a source-generation goal, a separate direct generated reader/writer path must be designed and measured against this shared-path baseline.</p>
            <p>Each case uses <strong>YamlDotNet on .NET {{run.RuntimeMajors[0]}}</strong> as its reference. Longer speed bars mean higher throughput, with mean time at the right. Shorter memory bars mean fewer managed bytes allocated, with the allocated amount at the right. Scroll the charts horizontally on narrow screens. See the 99.9% confidence intervals under <strong>Exact values</strong> when comparing close timings.</p>
            <div class="chart">{{speed}}</div>
            <div class="chart">{{allocation}}</div>
            <details open>
            <summary>Machine and BenchmarkDotNet settings</summary>
            <ul>{{details}}</ul>
            <p>Library versions are captured from each measured host, not the machine rendering this report. YamlLib is built from the source checkout identified above, not restored from a published package. BenchmarkDotNet runs in process and retains every sample. The methods batch eight calls and BenchmarkDotNet reports one operation at a time. CPU utilization and peak memory are outside the measurement.</p>

            </details>
            <details><summary>Input fingerprints</summary><ul>{{fixtures}}</ul></details>
            <details><summary>Exact values</summary>
            <p><a download="measurements.csv" href="data:text/csv;base64,{{csvData}}">Download measurements CSV</a></p>
            <div class="data"><table>
            <thead><tr><th>Case</th><th>Library</th><th>Runtime</th><th>Mean (ns/op)</th><th>99.9% interval ± (ns/op)</th><th>Allocated (B/op)</th></tr></thead>
            <tbody>{{values}}</tbody></table></div></details>
            </main></body></html>
            """;
    }

    private static string Encode(string text)
    {
        return WebUtility.HtmlEncode(text);
    }

    private static void Publish(string path, string content)
    {
        var temporary = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
