namespace YamlLib;

/// <summary>Style used to represent a YAML scalar.</summary>
public enum YamlScalarStyle
{
    /// <summary>An unquoted scalar.</summary>
    Plain,
    /// <summary>A scalar enclosed in single quotes.</summary>
    SingleQuoted,
    /// <summary>A scalar enclosed in double quotes.</summary>
    DoubleQuoted,
    /// <summary>A literal block scalar, preserving line breaks.</summary>
    Literal,
    /// <summary>A folded block scalar, folding most line breaks to spaces.</summary>
    Folded,
}

/// <summary>
/// Receives parser events. Spans are only valid for the duration of the call.
/// Mapping keys and values are reported as alternating nodes between start and end events.
/// </summary>
public interface IYamlEventHandler
{
    /// <summary>Signals the start of a YAML document.</summary>
    void OnDocumentStart();

    /// <summary>Signals the end of a YAML document.</summary>
    void OnDocumentEnd();

    /// <summary>Signals the start of a mapping.</summary>
    /// <param name="anchor">Anchor name, or an empty span when absent.</param>
    /// <param name="tag">Tag, or an empty span when absent.</param>
    /// <param name="isFlow"><see langword="true"/> when the mapping uses flow style.</param>
    void OnMappingStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow);

    /// <summary>Signals the end of the current mapping.</summary>
    void OnMappingEnd();

    /// <summary>Signals the start of a sequence.</summary>
    /// <param name="anchor">Anchor name, or an empty span when absent.</param>
    /// <param name="tag">Tag, or an empty span when absent.</param>
    /// <param name="isFlow"><see langword="true"/> when the sequence uses flow style.</param>
    void OnSequenceStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow);

    /// <summary>Signals the end of the current sequence.</summary>
    void OnSequenceEnd();

    /// <summary>Reports a scalar value.</summary>
    /// <param name="value">Scalar text, valid only for the duration of this call.</param>
    /// <param name="style">The scalar's YAML style.</param>
    /// <param name="anchor">Anchor name, or an empty span when absent.</param>
    /// <param name="tag">Tag, or an empty span when absent.</param>
    void OnScalar(
        ReadOnlySpan<char> value,
        YamlScalarStyle style,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag);

    /// <summary>Reports an alias reference.</summary>
    /// <param name="name">Alias name, valid only for the duration of this call.</param>
    void OnAlias(ReadOnlySpan<char> name);
}

/// <summary>Exception thrown when YAML input is invalid or cannot be represented.</summary>
public sealed class YamlException : FormatException
{
    /// <summary>Initializes an exception with a message.</summary>
    /// <param name="message">Description of the error.</param>
    public YamlException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes an exception with a message and inner exception.</summary>
    /// <param name="message">Description of the error.</param>
    /// <param name="innerException">The exception that caused this error.</param>
    public YamlException(
        string message,
        Exception innerException)
        : base(
        message,
        innerException)
    {
    }

    /// <summary>Initializes an exception with a message and source location.</summary>
    /// <param name="message">Description of the error.</param>
    /// <param name="line">One-based source line, or zero when unknown.</param>
    /// <param name="column">One-based source column, or zero when unknown.</param>
    public YamlException(
        string message,
        int line,
        int column)
        : this(
        message,
        line,
        column,
        null)
    {
    }

    /// <summary>Initializes an exception with a message, source location, and inner exception.</summary>
    /// <param name="message">Description of the error.</param>
    /// <param name="line">One-based source line, or zero when unknown.</param>
    /// <param name="column">One-based source column, or zero when unknown.</param>
    /// <param name="innerException">The exception that caused this error, if any.</param>
    public YamlException(
        string message,
        int line,
        int column,
        Exception? innerException)
        : base(
        $"{message} (line {line}, column {column})",
        innerException)
    {
        Line = line;
        Column = column;
    }

    /// <summary>Gets the one-based source line, or zero when the location is unknown.</summary>
    public int Line
    {
        get;
    }

    /// <summary>Gets the one-based source column, or zero when the location is unknown.</summary>
    public int Column
    {
        get;
    }
}
