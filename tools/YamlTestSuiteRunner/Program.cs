using System.Text;
using System.Text.Json;
using YamlForge;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: YamlTestSuiteRunner <suite-directory> <result.json>");
    return 2;
}

var suiteDirectory = Path.GetFullPath(args[0]);
var resultPath = Path.GetFullPath(args[1]);
if (!Directory.Exists(suiteDirectory))
{
    Console.Error.WriteLine($"Suite directory does not exist: {suiteDirectory}");
    return 2;
}

var cases = Directory.EnumerateFiles(suiteDirectory, "in.yaml", SearchOption.AllDirectories)
    .Select(Path.GetDirectoryName)
    .Where(static path => path is not null)
    .Cast<string>()
    .Where(static path => File.Exists(Path.Combine(path, "test.event")))
    .OrderBy(static path => path, StringComparer.Ordinal)
    .ToArray();

var results = new List<CaseResult>(cases.Length);
foreach (var caseDirectory in cases)
{
    var id = Path.GetRelativePath(suiteDirectory, caseDirectory).Replace('\\', '/');
    var yaml = File.ReadAllText(Path.Combine(caseDirectory, "in.yaml"), Encoding.UTF8);
    var expectsError = File.Exists(Path.Combine(caseDirectory, "error"));
    var descriptionPath = Path.Combine(caseDirectory, "===");
    var description = File.Exists(descriptionPath)
        ? File.ReadAllText(descriptionPath, Encoding.UTF8).Trim()
        : "";

    try
    {
        var recorder = new EventRecorder();
        YamlParser.Parse(yaml, ref recorder);
        if (expectsError)
        {
            results.Add(new(id, description, "fail", "Expected invalid YAML to be rejected."));
            continue;
        }

        var expected = NormalizeExpected(File.ReadAllLines(
            Path.Combine(caseDirectory, "test.event"),
            Encoding.UTF8));
        var actual = recorder.Events;
        results.Add(expected.SequenceEqual(actual, StringComparer.Ordinal)
            ? new(id, description, "pass", null)
            : new(id, description, "fail", FirstDifference(expected, actual)));
    }
    catch (YamlException exception)
    {
        results.Add(expectsError
            ? new(id, description, "pass", null)
            : new(id, description, "fail", exception.Message));
    }
    catch (Exception exception)
    {
        results.Add(new(id, description, "fail", $"{exception.GetType().Name}: {exception.Message}"));
    }
}

var report = new
{
    Suite = "yaml-test-suite",
    SuiteCommit = "6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f",
    GeneratedUtc = DateTimeOffset.UtcNow,
    Normalization = new[]
    {
        "Stream start/end events are omitted because IYamlEventHandler exposes document events.",
        "Explicit document start/end marker flags are omitted because IYamlEventHandler does not expose them."
    },
    Total = results.Count,
    Passed = results.Count(static result => result.Status == "pass"),
    Failed = results.Count(static result => result.Status == "fail"),
    Unsupported = 0,
    Results = results
};

Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);
File.WriteAllText(
    resultPath,
    JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine,
    new UTF8Encoding(false));

Console.WriteLine($"YAML Test Suite: {report.Passed} passed, {report.Failed} failed, {report.Unsupported} unsupported.");
return report.Failed == 0 ? 0 : 1;

static string[] NormalizeExpected(IEnumerable<string> lines) =>
    lines
        .Where(static line => line is not "+STR" and not "-STR")
        .Select(static line => line switch
        {
            "+DOC ---" => "+DOC",
            "-DOC ..." => "-DOC",
            _ => line
        })
        .ToArray();

static string FirstDifference(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
{
    var count = Math.Min(expected.Count, actual.Count);
    for (var index = 0; index < count; index++)
    {
        if (!string.Equals(expected[index], actual[index], StringComparison.Ordinal))
        {
            return $"Event {index + 1}: expected '{expected[index]}', actual '{actual[index]}'.";
        }
    }

    return $"Event count differs: expected {expected.Count}, actual {actual.Count}.";
}

internal sealed record CaseResult(string Id, string Description, string Status, string? Detail);

internal struct EventRecorder : IYamlEventHandler
{
    private List<string>? events;

    public readonly IReadOnlyList<string> Events => events ?? [];

    public void OnDocumentStart() => Add("+DOC");
    public void OnDocumentEnd() => Add("-DOC");

    public void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) =>
        Add(Start("+MAP", isFlow ? " {}" : "", anchor, tag));

    public void OnMappingEnd() => Add("-MAP");

    public void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) =>
        Add(Start("+SEQ", isFlow ? " []" : "", anchor, tag));

    public void OnSequenceEnd() => Add("-SEQ");

    public void OnScalar(
        ReadOnlySpan<char> value,
        YamlScalarStyle style,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        var builder = new StringBuilder("=VAL");
        AppendProperties(builder, anchor, tag);
        builder.Append(' ').Append(style switch
        {
            YamlScalarStyle.SingleQuoted => '\'',
            YamlScalarStyle.DoubleQuoted => '"',
            YamlScalarStyle.Literal => '|',
            YamlScalarStyle.Folded => '>',
            _ => ':'
        });
        AppendEscaped(builder, value);
        Add(builder.ToString());
    }

    public void OnAlias(ReadOnlySpan<char> name) => Add($"=ALI *{name.ToString()}");

    private void Add(string value) => (events ??= []).Add(value);

    private static string Start(
        string name,
        string flow,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        var builder = new StringBuilder(name).Append(flow);
        AppendProperties(builder, anchor, tag);
        return builder.ToString();
    }

    private static void AppendProperties(
        StringBuilder builder,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        if (!anchor.IsEmpty)
        {
            builder.Append(" &").Append(anchor);
        }

        if (!tag.IsEmpty)
        {
            builder.Append(" <").Append(ExpandTag(tag)).Append('>');
        }
    }

    private static string ExpandTag(ReadOnlySpan<char> tag) => tag switch
    {
        ['!', '<', .., '>'] => tag[2..^1].ToString(),
        ['!', '!', ..] => "tag:yaml.org,2002:" + tag[2..].ToString(),
        _ => tag.ToString()
    };

    private static void AppendEscaped(StringBuilder builder, ReadOnlySpan<char> value)
    {
        foreach (var character in value)
        {
            builder.Append(character switch
            {
                '\\' => "\\\\",
                '\0' => "\\0",
                '\a' => "\\a",
                '\b' => "\\b",
                '\t' => "\\t",
                '\n' => "\\n",
                '\v' => "\\v",
                '\f' => "\\f",
                '\r' => "\\r",
                '\u001B' => "\\e",
                _ => character.ToString()
            });
        }
    }
}
