namespace YamlForge;

public enum YamlScalarStyle
{
    Plain,
    SingleQuoted,
    DoubleQuoted,
    Literal,
    Folded,
}

/// <summary>
/// Receives parser events. Spans are only valid for the duration of the call.
/// Mapping keys and values are reported as alternating nodes between start and end events.
/// </summary>
public interface IYamlEventHandler
{
    void OnDocumentStart();

    void OnDocumentEnd();

    void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow);

    void OnMappingEnd();

    void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow);

    void OnSequenceEnd();

    void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag);

    void OnAlias(ReadOnlySpan<char> name);
}

public sealed class YamlException : FormatException
{
    public YamlException(string message)
        : base(message)
    {
    }

    public YamlException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public YamlException(string message, int line, int column)
        : this(message, line, column, null)
    {
    }

    public YamlException(string message, int line, int column, Exception? innerException)
        : base($"{message} (line {line}, column {column})", innerException)
    {
        Line = line;
        Column = column;
    }

    /// <summary>1-based line, or 0 when unknown.</summary>
    public int Line { get; }

    /// <summary>1-based column, or 0 when unknown.</summary>
    public int Column { get; }
}
