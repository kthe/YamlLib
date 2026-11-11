using System.Security.Cryptography;
using BenchmarkDotNet.Running;
using YamlLib.Benchmarks;

if (args is ["--corpus-manifest"])
{
    BenchmarkCorpus.WriteManifest(Console.Out);
    return;
}

if (args is ["--generate-shared-corpus"])
{
    BenchmarkCorpus.GenerateSharedCorpus(BenchmarkCorpus.DefaultDataDirectory);
    Console.WriteLine($"Generated shared YAML fixtures in {BenchmarkCorpus.DefaultDataDirectory}");
    return;
}

if (args is ["--generate-shared-corpus", var directory])
{
    BenchmarkCorpus.GenerateSharedCorpus(directory);
    Console.WriteLine($"Generated shared YAML fixtures in {directory}");
    return;
}

var summaries = BenchmarkSwitcher.FromAssembly(typeof(YamlDocumentBenchmarks).Assembly).Run(args);
if (summaries.Any())
{
    PublishLatestReport(args);
}

static void PublishLatestReport(string[] args)
{
#if YAMLLIB1
    const string projectName = "YamlLib1";
    const string latestFileName = "lib1_latest.csv";
#elif YAMLLIB2
    const string projectName = "YamlLib2";
    const string latestFileName = "lib2_latest.csv";
#else
#error A benchmark project identity must be defined.
#endif

    var artifactsDirectory = GetArtifactsDirectory(args);
    var reportPath = Path.Combine(
        artifactsDirectory,
        "results",
        "YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv");
    if (!File.Exists(reportPath))
    {
        throw new FileNotFoundException(
            $"BenchmarkDotNet completed without producing the YAML report at '{reportPath}'.",
            reportPath);
    }

    var dataDirectory = BenchmarkCorpus.GetDataDirectory();
    var manifestPath = Path.Combine(dataDirectory, "manifest.tsv");
    if (!File.Exists(manifestPath))
    {
        throw new FileNotFoundException(
            $"Shared YAML corpus manifest not found at '{manifestPath}'.",
            manifestPath);
    }

    var latestDirectory = Path.Combine(dataDirectory, "results");
    Directory.CreateDirectory(latestDirectory);
    var reportBytes = File.ReadAllBytes(reportPath);
    var manifestHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(manifestPath)));
    var reportHash = Convert.ToHexString(SHA256.HashData(reportBytes));
    var latestReportPath = Path.Combine(latestDirectory, latestFileName);
    var metadataPath = Path.ChangeExtension(latestReportPath, ".metadata.json");
    var projectPrefix = projectName == "YamlLib1" ? "lib1" : "lib2";
    ArchiveExistingLatest(latestReportPath, metadataPath, latestDirectory, projectPrefix, projectName);
    var generatedUtc = DateTimeOffset.UtcNow;
    var metadata = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
    {
        Project = projectName,
        GeneratedUtc = generatedUtc,
        ManifestSha256 = manifestHash,
        ReportSha256 = reportHash
    });

    ArchiveSnapshot(latestDirectory, projectPrefix, generatedUtc, reportHash, reportBytes, metadata);
    WriteAtomically(latestReportPath, reportBytes);
    WriteAtomically(metadataPath, metadata);
    Console.WriteLine($"Published {projectName} latest BenchmarkDotNet report: {latestReportPath}");
}

static void ArchiveExistingLatest(
    string latestReportPath,
    string metadataPath,
    string latestDirectory,
    string projectPrefix,
    string projectName)
{
    var hasReport = File.Exists(latestReportPath);
    var hasMetadata = File.Exists(metadataPath);
    if (!hasReport && !hasMetadata)
    {
        return;
    }

    if (!hasReport || !hasMetadata)
    {
        throw new InvalidDataException(
            $"Cannot preserve the previous {projectName} latest report because its report and metadata are incomplete.");
    }

    var reportBytes = File.ReadAllBytes(latestReportPath);
    var metadataBytes = File.ReadAllBytes(metadataPath);
    using var document = System.Text.Json.JsonDocument.Parse(metadataBytes);
    var root = document.RootElement;
    var recordedProject = root.GetProperty("Project").GetString();
    var recordedReportHash = root.GetProperty("ReportSha256").GetString();
    var generatedUtcText = root.GetProperty("GeneratedUtc").GetString();
    var actualReportHash = Convert.ToHexString(SHA256.HashData(reportBytes));
    if (recordedProject != projectName ||
        recordedReportHash != actualReportHash ||
        !DateTimeOffset.TryParse(
            generatedUtcText,
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.RoundtripKind,
            out var generatedUtc))
    {
        throw new InvalidDataException(
            $"Cannot preserve the previous {projectName} latest report because its metadata or report hash is invalid.");
    }

    ArchiveSnapshot(
        latestDirectory,
        projectPrefix,
        generatedUtc,
        actualReportHash,
        reportBytes,
        metadataBytes);
}

static void ArchiveSnapshot(
    string latestDirectory,
    string projectPrefix,
    DateTimeOffset generatedUtc,
    string reportHash,
    byte[] reportBytes,
    byte[] metadataBytes)
{
    var historyDirectory = Path.Combine(latestDirectory, "history");
    Directory.CreateDirectory(historyDirectory);
    var timestamp = generatedUtc.UtcDateTime.ToString(
        "yyyyMMdd'T'HHmmssfffffff",
        System.Globalization.CultureInfo.InvariantCulture);
    var baseName = $"{projectPrefix}_{timestamp}_{reportHash[..12]}";
    var reportPath = Path.Combine(historyDirectory, $"{baseName}.csv");
    var metadataPath = Path.Combine(historyDirectory, $"{baseName}.metadata.json");

    if (File.Exists(reportPath))
    {
        var existingHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(reportPath)));
        if (existingHash != reportHash)
        {
            throw new InvalidDataException($"A different benchmark report already exists at '{reportPath}'.");
        }
    }
    else
    {
        WriteAtomically(reportPath, reportBytes);
    }

    if (File.Exists(metadataPath))
    {
        if (!File.ReadAllBytes(metadataPath).AsSpan().SequenceEqual(metadataBytes))
        {
            throw new InvalidDataException($"Different benchmark metadata already exists at '{metadataPath}'.");
        }
    }
    else
    {
        WriteAtomically(metadataPath, metadataBytes);
    }
}

static string GetArtifactsDirectory(string[] args)
{
    for (var index = 0; index < args.Length; index++)
    {
        if (args[index] is "-a" or "--artifacts")
        {
            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
            {
                throw new ArgumentException("BenchmarkDotNet --artifacts requires a directory path.");
            }

            return Path.GetFullPath(args[index + 1]);
        }

        if (args[index].StartsWith("--artifacts=", StringComparison.Ordinal))
        {
            var path = args[index]["--artifacts=".Length..];
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("BenchmarkDotNet --artifacts requires a directory path.");
            }

            return Path.GetFullPath(path);
        }
    }

    return Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "BenchmarkDotNet.Artifacts"));
}

static void WriteAtomically(string path, byte[] content)
{
    var temporaryPath = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
    try
    {
        File.WriteAllBytes(temporaryPath, content);
        File.Move(temporaryPath, path, overwrite: true);
    }
    finally
    {
        if (File.Exists(temporaryPath))
        {
            File.Delete(temporaryPath);
        }
    }
}
