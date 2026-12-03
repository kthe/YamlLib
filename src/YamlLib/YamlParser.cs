using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace YamlLib;

/// <summary>Allocation-light, single-pass YAML 1.2 parser that pushes events to a handler.</summary>
public static class YamlParser
{
    public const int DefaultMaxDepth = 256;
    public const int MaximumMaxDepth = 1024;
    public const int DefaultMaxInputLength = 16 * 1024 * 1024;
    public const int DefaultMaxAliasCount = 1024;

    /// <summary>
    /// Parses <paramref name="yaml"/>. Struct handlers are specialized by the JIT, so their calls are not virtual.
    /// </summary>
    public static void Parse<THandler>(
        string yaml,
        ref THandler handler,
        int maxDepth = DefaultMaxDepth,
        int maxInputLength = DefaultMaxInputLength)
        where THandler : IYamlEventHandler
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(maxDepth, 1);
        YamlGuard.ThrowIfGreaterThan(maxDepth, MaximumMaxDepth);
        YamlGuard.ThrowIfLessThan(maxInputLength, 1);
        if (yaml.Length > maxInputLength)
        {
            throw new YamlException($"The input exceeds the maximum length of {maxInputLength} characters.");
        }

        var parser = new YamlParserCore<THandler>(yaml, handler, maxDepth);
        try
        {
            parser.Parse();
        }
        catch (YamlException ex) when (ex.Line == 0)
        {
            parser.ThrowWithLocation(ex);
        }
        finally
        {
            handler = parser.Handler;
            parser.ReleaseBuffer();
        }
    }
}

internal static class YamlChars
{
#if NETSTANDARD2_0 || NETSTANDARD2_1
    public const string BlockPlainStops = ":#\r\n";
    public const string FlowPlainStops = ":#\r\n,[]{}";
    public const string DoubleQuotedStops = "\"\\\r\n";
    public const string SingleQuotedStops = "'\r\n";
    public const string LineBreaks = "\r\n";
#else
    public static readonly SearchValues<char> BlockPlainStops = SearchValues.Create(":#\r\n");
    public static readonly SearchValues<char> FlowPlainStops = SearchValues.Create(":#\r\n,[]{}");
    public static readonly SearchValues<char> DoubleQuotedStops = SearchValues.Create("\"\\\r\n");
    public static readonly SearchValues<char> SingleQuotedStops = SearchValues.Create("'\r\n");
    public static readonly SearchValues<char> LineBreaks = SearchValues.Create("\r\n");
#endif

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFlowIndicator(char c) => c is ',' or '[' or ']' or '{' or '}';

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsBreak(char c) => c is '\n' or '\r';
}

internal struct YamlParserCore<THandler>
    where THandler : IYamlEventHandler
{
    private enum Context
    {
        Root,
        MappingValue,
        SequenceItem,
        ExplicitKey,
    }

    private struct Properties
    {
        public int AnchorStart;
        public int AnchorLength;
        public int TagStart;
        public int TagLength;

        public readonly bool HasAny => AnchorLength != 0 || TagLength != 0;
    }

    private readonly string text;
    private readonly int length;
    private readonly int maxDepth;
    private int position;
    private int lineStart;
    private int depth;
    private char[] buffer = [];
    private int bufferLength;
    private int minIndent = -1;
    private int skipFrom = -1;
    private int skipTo;
    private int skipLineStart;
    private bool yamlDirective;
    private Dictionary<string, string>? tagHandles;
    private List<string>? resolvedTags;

    public THandler Handler;

    public YamlParserCore(string text, THandler handler, int maxDepth)
    {
        this.text = text;
        length = text.Length;
        this.maxDepth = maxDepth;
        Handler = handler;
    }

    private int Column => position - lineStart;

    public void ReleaseBuffer()
    {
        if (buffer.Length != 0)
        {
            ArrayPool<char>.Shared.Return(buffer, clearArray: true);
            buffer = [];
        }
    }

    public void Parse()
    {
        if (length > 0 && text[0] == '\uFEFF')
        {
            position = lineStart = 1;
        }

        while (true)
        {
            var directives = false;
            while (true)
            {
                SkipToContent();
                if (position < length && position == lineStart && text[position] == '%')
                {
                    directives = true;
                    ParseDirective();
                    continue;
                }

                break;
            }

            if (position >= length)
            {
                if (directives)
                {
                    Error("Directives must be followed by a document.");
                }

                return;
            }

            if (IsDocumentMarkerAt(position, '.'))
            {
                if (directives)
                {
                    Error("Directives must be followed by a document.");
                }

                position += 3;
                ExpectLineEnd();
                continue;
            }

            if (IsDocumentMarkerAt(position, '-'))
            {
                position += 3;
                if (!IsBlankAt(position))
                {
                    Error("Expected whitespace after '---'.");
                }
            }
            else if (directives)
            {
                Error("Expected '---' after directives.");
            }

            minIndent = -1;
            Handler.OnDocumentStart();
            ParseNode(-1, Context.Root);
            SkipToContent();
            Handler.OnDocumentEnd();
            tagHandles?.Clear();
            resolvedTags?.Clear();
            yamlDirective = false;

            if (position >= length || IsDocumentMarkerAt(position, '-'))
            {
                continue;
            }

            if (IsDocumentMarkerAt(position, '.'))
            {
                position += 3;
                ExpectLineEnd();
                continue;
            }

            Error("Expected the end of the document.");
        }
    }

    private void ParseNode(int parentIndent, Context context)
    {
        if (++depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        ParseNodeCore(parentIndent, context);
        depth--;
    }

    private void ParseNodeCore(int parentIndent, Context context)
    {
        var separatorHasTab = false;
        while (position < length)
        {
            var ch = text[position];
            if (ch == '\t')
            {
                separatorHasTab = true;
            }
            else if (ch != ' ')
            {
                break;
            }

            position++;
        }

        Properties properties = default;
        var collectionsAllowed = context is Context.SequenceItem or Context.ExplicitKey ||
            (context == Context.Root && IsFirstOnLine());

        if (!AtLineEndOrComment())
        {
            if (context != Context.Root && separatorHasTab &&
                ((text[position] is '-' or '?' or ':' && IsBlankAt(position + 1)) || IsImplicitKeyAhead()))
            {
                Error("Tabs are not allowed before block collection indicators.");
            }

            if (collectionsAllowed && IsImplicitKeyAhead())
            {
                ParseBlockMapping(Column, properties);
                return;
            }

            if (text[position] is '&' or '!')
            {
                properties = ParseProperties(flow: false);
                collectionsAllowed = false;
            }
        }

        while (AtLineEndOrComment())
        {
            SkipToContent();
            var column = Column;
            var indentless = context is Context.MappingValue or Context.ExplicitKey && column == parentIndent && IsSequenceEntry();
            if (position >= length || IsDocumentMarker() || (column <= parentIndent && !indentless))
            {
                EmitEmpty(properties);
                return;
            }

            if (text.AsSpan(lineStart, position - lineStart).Contains('\t'))
            {
                // Tabs may only separate a scalar from indentation that is already sufficient.
                var spaces = text.AsSpan(lineStart).IndexOfAnyExcept(' ');
                if (spaces <= parentIndent || IsImplicitKeyAhead() ||
                    (text[position] is '-' or '?' or ':' && IsBlankAt(position + 1)))
                {
                    Error("Tabs are not allowed for indentation.");
                }
            }

            collectionsAllowed = true;
            if (IsImplicitKeyAhead())
            {
                ParseBlockMapping(column, properties);
                return;
            }

            if (text[position] is not ('&' or '!'))
            {
                break;
            }

            // Properties may be spread over several lines before the node itself.
            var more = ParseProperties(flow: false);
            if (more.AnchorLength != 0)
            {
                if (properties.AnchorLength != 0)
                {
                    Error("A node can only have one anchor.");
                }

                properties.AnchorStart = more.AnchorStart;
                properties.AnchorLength = more.AnchorLength;
            }

            if (more.TagLength != 0)
            {
                if (properties.TagLength != 0)
                {
                    Error("A node can only have one tag.");
                }

                properties.TagStart = more.TagStart;
                properties.TagLength = more.TagLength;
            }
        }

        var c = text[position];
        if (c == '-' && IsBlankAt(position + 1))
        {
            if (!collectionsAllowed)
            {
                Error("Block sequence entries are not allowed here.");
            }

            ParseBlockSequence(Column, properties);
        }
        else if (c == '?' && IsBlankAt(position + 1))
        {
            if (!collectionsAllowed)
            {
                Error("Explicit mapping keys are not allowed here.");
            }

            ParseBlockMapping(Column, properties);
        }
        else if (c is '|' or '>')
        {
            ParseBlockScalar(parentIndent, properties);
        }
        else
        {
            ParseInlineNode(properties, parentIndent);
            ExpectLineEnd();
        }
    }

    private void ParseInlineNode(Properties properties, int parentIndent)
    {
        minIndent = parentIndent;
        switch (text[position])
        {
            case '*':
                if (properties.HasAny)
                {
                    Error("An alias cannot have properties.");
                }

                ParseAlias();
                break;
            case '[':
            case '{':
                ParseFlowCollection(properties);
                break;
            case '"':
                ParseDoubleQuoted(properties);
                break;
            case '\'':
                ParseSingleQuoted(properties);
                break;
            case ',':
            case ']':
            case '}':
            case '@':
            case '`':
            case '%':
                Error($"Unexpected character '{text[position]}'.");
                break;
            default:
                ParsePlain(properties, parentIndent, flow: false, isKey: false);
                break;
        }
    }

    private void ParseBlockMapping(int indent, Properties properties)
    {
        Handler.OnMappingStart(Anchor(properties), Tag(properties), isFlow: false);
        while (true)
        {
            if (text[position] == '?' && IsBlankAt(position + 1))
            {
                position++;
                ParseNode(indent, Context.ExplicitKey);
                SkipToContent();
                if (position < length && !IsDocumentMarker() && Column == indent &&
                    text[position] == ':' && IsBlankAt(position + 1))
                {
                    position++;
                    ParseNode(indent, Context.ExplicitKey);
                }
                else
                {
                    EmitEmpty(default);
                }
            }
            else
            {
                ParseImplicitKey();
                SkipInlineSpace();
                if (position >= length || text[position] != ':' || !IsBlankAt(position + 1))
                {
                    Error("Expected ':' after a mapping key.");
                }

                position++;
                ParseNode(indent, Context.MappingValue);
            }

            SkipToContent();
            if (position >= length || IsDocumentMarker())
            {
                break;
            }

            var column = Column;
            if (column < indent)
            {
                break;
            }

            if (column > indent)
            {
                Error("Unexpected indentation; expected a mapping key.");
            }

            CheckIndentation();
            if (IsSequenceEntry())
            {
                Error("Unexpected sequence entry inside a mapping.");
            }
        }

        Handler.OnMappingEnd();
    }

    private void ParseImplicitKey()
    {
        if (++depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        Properties properties = default;
        if (text[position] is '&' or '!')
        {
            properties = ParseProperties(flow: false);
        }

        var keyLine = lineStart;
        var c = position < length ? text[position] : '\0';
        switch (c)
        {
            case '"':
                ParseDoubleQuoted(properties);
                break;
            case '\'':
                ParseSingleQuoted(properties);
                break;
            case '[':
            case '{':
                ParseFlowCollection(properties);
                break;
            case '*':
                if (properties.HasAny)
                {
                    Error("An alias cannot have properties.");
                }

                ParseAlias();
                break;
            case ':' when IsBlankAt(position + 1):
                EmitEmpty(properties);
                break;
            default:
                ParsePlain(properties, -1, flow: false, isKey: true);
                break;
        }

        if (lineStart != keyLine)
        {
            Error("Implicit keys must be on a single line.");
        }

        depth--;
    }

    private void ParseBlockSequence(int indent, Properties properties)
    {
        Handler.OnSequenceStart(Anchor(properties), Tag(properties), isFlow: false);
        while (true)
        {
            position++;
            ParseNode(indent, Context.SequenceItem);
            SkipToContent();
            if (position >= length || IsDocumentMarker())
            {
                break;
            }

            var column = Column;
            if (column < indent)
            {
                break;
            }

            if (column > indent)
            {
                Error("Unexpected indentation; expected a sequence entry.");
            }

            CheckIndentation();
            if (!IsSequenceEntry())
            {
                break;
            }
        }

        Handler.OnSequenceEnd();
    }

    private void ParseFlowCollection(Properties properties)
    {
        if (++depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        if (text[position] == '[')
        {
            ParseFlowSequence(properties);
        }
        else
        {
            ParseFlowMapping(properties);
        }

        depth--;
    }

    private void ParseFlowSequence(Properties properties)
    {
        Handler.OnSequenceStart(Anchor(properties), Tag(properties), isFlow: true);
        position++;
        while (true)
        {
            SkipFlowSpace();
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            if (text[position] == ']')
            {
                position++;
                break;
            }

            if (text[position] == ',')
            {
                Error("Unexpected ',' in a flow sequence.");
            }

            if (text[position] == '?' && IsBlankOrFlowAt(position + 1))
            {
                position++;
                SkipFlowSpace();
                ParseFlowPair();
            }
            else if (IsFlowPairAhead())
            {
                ParseFlowPair();
            }
            else
            {
                ParseFlowNode();
            }

            SkipFlowSpace();
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            if (text[position] == ',')
            {
                position++;
                continue;
            }

            if (text[position] == ']')
            {
                position++;
                break;
            }

            Error("Expected ',' or ']' in a flow sequence.");
        }

        Handler.OnSequenceEnd();
    }

    private void ParseFlowPair()
    {
        Handler.OnMappingStart(default, default, isFlow: true);
        if (position < length && text[position] == ':' && IsBlankOrFlowAt(position + 1))
        {
            EmitEmpty(default);
        }
        else
        {
            ParseFlowNode();
        }

        SkipFlowSpace();
        if (position < length && text[position] == ':')
        {
            position++;
            SkipFlowSpace();
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            if (text[position] is ',' or ']')
            {
                EmitEmpty(default);
            }
            else
            {
                ParseFlowNode();
            }
        }
        else
        {
            EmitEmpty(default);
        }

        Handler.OnMappingEnd();
    }

    private void ParseFlowMapping(Properties properties)
    {
        Handler.OnMappingStart(Anchor(properties), Tag(properties), isFlow: true);
        position++;
        while (true)
        {
            SkipFlowSpace();
            if (position >= length)
            {
                Error("Unterminated flow mapping.");
            }

            if (text[position] == '}')
            {
                position++;
                break;
            }

            if (text[position] == '?' && IsBlankOrFlowAt(position + 1))
            {
                position++;
                SkipFlowSpace();
                if (position >= length)
                {
                    Error("Unterminated flow mapping.");
                }
            }
            else if (text[position] == ',')
            {
                Error("Unexpected ',' in a flow mapping.");
            }

            if ((text[position] == ':' && IsBlankOrFlowAt(position + 1)) || text[position] is ',' or '}')
            {
                EmitEmpty(default);
            }
            else
            {
                ParseFlowNode();
            }

            SkipFlowSpace();
            if (position < length && text[position] == ':')
            {
                position++;
                SkipFlowSpace();
                if (position >= length)
                {
                    Error("Unterminated flow mapping.");
                }

                if (text[position] is ',' or '}')
                {
                    EmitEmpty(default);
                }
                else
                {
                    ParseFlowNode();
                }

                SkipFlowSpace();
            }
            else
            {
                EmitEmpty(default);
            }

            if (position >= length)
            {
                Error("Unterminated flow mapping.");
            }

            if (text[position] == ',')
            {
                position++;
                continue;
            }

            if (text[position] == '}')
            {
                position++;
                break;
            }

            Error("Expected ',' or '}' in a flow mapping.");
        }

        Handler.OnMappingEnd();
    }

    private void ParseFlowNode()
    {
        Properties properties = default;
        if (text[position] is '&' or '!')
        {
            properties = ParseProperties(flow: true);
        }

        if (position >= length)
        {
            Error("Unexpected end of input in a flow collection.");
        }

        var c = text[position];
        switch (c)
        {
            case '*':
                if (properties.HasAny)
                {
                    Error("An alias cannot have properties.");
                }

                ParseAlias();
                break;
            case '[':
            case '{':
                ParseFlowCollection(properties);
                break;
            case '"':
                ParseDoubleQuoted(properties);
                break;
            case '\'':
                ParseSingleQuoted(properties);
                break;
            case ',':
            case ']':
            case '}':
                EmitEmpty(properties);
                break;
            case ':' when properties.HasAny && IsBlankOrFlowAt(position + 1):
                EmitEmpty(properties);
                break;
            case '|':
            case '>':
                Error("Block scalars are not allowed inside flow collections.");
                break;
            case '@':
            case '`':
                Error($"Unexpected character '{c}'.");
                break;
            default:
                if (c is '-' or ':' or '?' && IsBlankOrFlowAt(position + 1))
                {
                    Error($"Unexpected '{c}' inside a flow collection.");
                }

                ParsePlain(properties, -1, flow: true, isKey: false);
                break;
        }
    }

    private void ParsePlain(Properties properties, int parentIndent, bool flow, bool isKey)
    {
        if (text[position] == '#')
        {
            Error("A comment must be separated from other tokens by whitespace.");
        }

        var start = position;
        var end = ScanPlainSegment(flow);
        var multiline = false;
        if (!isKey)
        {
            while (true)
            {
                var i = position;
                while (i < length && text[i] is ' ' or '\t')
                {
                    i++;
                }

                if (i >= length || !YamlChars.IsBreak(text[i]))
                {
                    break;
                }

                var breakPosition = i;
                var breaks = 0;
                int nextLineStart;
                int spacesEnd;
                while (true)
                {
                    i = ConsumeBreak(i);
                    nextLineStart = i;
                    while (i < length && text[i] == ' ')
                    {
                        i++;
                    }

                    spacesEnd = i;
                    while (i < length && text[i] is ' ' or '\t')
                    {
                        i++;
                    }

                    if (i < length && YamlChars.IsBreak(text[i]))
                    {
                        breaks++;
                        continue;
                    }

                    break;
                }

                // SkipToContent from this break would land at the same place; remember it so the next line's
                // indentation is not scanned again when the scalar ends here.
                skipFrom = breakPosition;
                skipTo = i;
                skipLineStart = nextLineStart;

                if (i >= length || IsDocumentMarkerAt(nextLineStart, '-') || IsDocumentMarkerAt(nextLineStart, '.'))
                {
                    break;
                }

                var c = text[i];
                if (c == '#')
                {
                    break;
                }

                if (flow)
                {
                    if (YamlChars.IsFlowIndicator(c))
                    {
                        break;
                    }
                }
                else if (spacesEnd - nextLineStart <= parentIndent)
                {
                    break;
                }

                if (c == ':' && IsBlankOrFlowAt(i + 1))
                {
                    break;
                }

                if (!multiline)
                {
                    bufferLength = 0;
                    Append(text.AsSpan(start, end - start));
                    multiline = true;
                }

                if (breaks == 0)
                {
                    Append(' ');
                }
                else
                {
                    AppendRepeat('\n', breaks);
                }

                lineStart = nextLineStart;
                position = i;
                end = ScanPlainSegment(flow);
                Append(text.AsSpan(i, end - i));
            }
        }

        Handler.OnScalar(
            multiline ? buffer.AsSpan(0, bufferLength) : text.AsSpan(start, end - start),
            YamlScalarStyle.Plain,
            Anchor(properties),
            Tag(properties));
    }

    private int ScanPlainSegment(bool flow)
    {
        var start = position;
        var i = position;
        var stops = flow ? YamlChars.FlowPlainStops : YamlChars.BlockPlainStops;
        while (true)
        {
            var relative = text.AsSpan(i).IndexOfAny(stops);
            if (relative < 0)
            {
                i = length;
                break;
            }

            i += relative;
            var c = text[i];
            if (c == ':')
            {
                if (IsBlankAt(i + 1) || (flow && i + 1 < length && YamlChars.IsFlowIndicator(text[i + 1])))
                {
                    break;
                }

                i++;
                continue;
            }

            if (c == '#')
            {
                if (i > start && text[i - 1] is ' ' or '\t')
                {
                    break;
                }

                i++;
                continue;
            }

            break;
        }

        var end = i;
        while (end > start && text[end - 1] is ' ' or '\t')
        {
            end--;
        }

        position = end;
        return end;
    }

    private void ParseSingleQuoted(Properties properties)
    {
        var start = ++position;
        var relative = text.AsSpan(start).IndexOfAny(YamlChars.SingleQuotedStops);
        if (relative >= 0 && text[start + relative] == '\'' &&
            (start + relative + 1 >= length || text[start + relative + 1] != '\''))
        {
            position = start + relative + 1;
            Handler.OnScalar(text.AsSpan(start, relative), YamlScalarStyle.SingleQuoted, Anchor(properties), Tag(properties));
            return;
        }

        bufferLength = 0;
        var i = start;
        var segment = start;
        while (true)
        {
            if (i >= length)
            {
                position = i;
                Error("Unterminated single-quoted scalar.");
            }

            var c = text[i];
            if (c == '\'')
            {
                Append(text.AsSpan(segment, i - segment));
                if (i + 1 < length && text[i + 1] == '\'')
                {
                    Append('\'');
                    i += 2;
                    segment = i;
                    continue;
                }

                position = i + 1;
                break;
            }

            if (YamlChars.IsBreak(c))
            {
                AppendTrimmed(segment, i);
                i = FoldQuotedLines(i);
                segment = i;
                continue;
            }

            i++;
        }

        Handler.OnScalar(buffer.AsSpan(0, bufferLength), YamlScalarStyle.SingleQuoted, Anchor(properties), Tag(properties));
    }

    private void ParseDoubleQuoted(Properties properties)
    {
        var start = ++position;
        var relative = text.AsSpan(start).IndexOfAny(YamlChars.DoubleQuotedStops);
        if (relative >= 0 && text[start + relative] == '"')
        {
            position = start + relative + 1;
            Handler.OnScalar(text.AsSpan(start, relative), YamlScalarStyle.DoubleQuoted, Anchor(properties), Tag(properties));
            return;
        }

        bufferLength = 0;
        var i = start;
        var segment = start;
        while (true)
        {
            relative = text.AsSpan(i).IndexOfAny(YamlChars.DoubleQuotedStops);
            if (relative < 0)
            {
                position = length;
                Error("Unterminated double-quoted scalar.");
            }

            i += relative;
            var c = text[i];
            if (c == '"')
            {
                Append(text.AsSpan(segment, i - segment));
                position = i + 1;
                break;
            }

            if (c == '\\')
            {
                Append(text.AsSpan(segment, i - segment));
                i = ParseEscape(i + 1);
                segment = i;
                continue;
            }

            AppendTrimmed(segment, i);
            i = FoldQuotedLines(i);
            segment = i;
        }

        Handler.OnScalar(buffer.AsSpan(0, bufferLength), YamlScalarStyle.DoubleQuoted, Anchor(properties), Tag(properties));
    }

    private int ParseEscape(int i)
    {
        if (i >= length)
        {
            position = i;
            Error("Unterminated escape sequence.");
        }

        var c = text[i];
        switch (c)
        {
            case '0': Append('\0'); return i + 1;
            case 'a': Append('\a'); return i + 1;
            case 'b': Append('\b'); return i + 1;
            case 't':
            case '\t': Append('\t'); return i + 1;
            case 'n': Append('\n'); return i + 1;
            case 'v': Append('\v'); return i + 1;
            case 'f': Append('\f'); return i + 1;
            case 'r': Append('\r'); return i + 1;
            case 'e': Append('\x1B'); return i + 1;
            case ' ': Append(' '); return i + 1;
            case '"': Append('"'); return i + 1;
            case '/': Append('/'); return i + 1;
            case '\\': Append('\\'); return i + 1;
            case 'N': Append('\u0085'); return i + 1;
            case '_': Append('\u00A0'); return i + 1;
            case 'L': Append('\u2028'); return i + 1;
            case 'P': Append('\u2029'); return i + 1;
            case 'x': return ParseHexEscape(i + 1, 2);
            case 'u': return ParseHexEscape(i + 1, 4);
            case 'U': return ParseHexEscape(i + 1, 8);
            case '\r':
            case '\n':
                i = ConsumeBreak(i);
                lineStart = i;
                while (true)
                {
                    while (i < length && text[i] is ' ' or '\t')
                    {
                        i++;
                    }

                    if (i < length && YamlChars.IsBreak(text[i]))
                    {
                        Append('\n');
                        i = ConsumeBreak(i);
                        lineStart = i;
                        continue;
                    }

                    return i;
                }

            default:
                position = i;
                Error($"Invalid escape sequence '\\{c}'.");
                return i;
        }
    }

    private int ParseHexEscape(int i, int digits)
    {
        uint value = 0;
        if (i + digits > length ||
#if NETSTANDARD2_0 || NETSTANDARD2_1
            !uint.TryParse(text.Substring(i, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
#else
            !uint.TryParse(text.AsSpan(i, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
#endif
        {
            position = i;
            Error("Invalid hexadecimal escape sequence.");
        }

        if (value > 0x10FFFF || value is >= 0xD800 and <= 0xDFFF)
        {
            position = i;
            Error("Escape sequence is not a valid Unicode scalar value.");
        }

        Span<char> chars = stackalloc char[2];
        if (value <= 0xFFFF)
        {
            chars[0] = (char)value;
            Append(chars[..1]);
        }
        else
        {
            value -= 0x10000;
            chars[0] = (char)(0xD800 + (value >> 10));
            chars[1] = (char)(0xDC00 + (value & 0x3FF));
            Append(chars);
        }
        return i + digits;
    }

    private int FoldQuotedLines(int i)
    {
        var breaks = 0;
        while (true)
        {
            i = ConsumeBreak(i);
            lineStart = i;
            if (IsDocumentMarkerAt(i, '-') || IsDocumentMarkerAt(i, '.'))
            {
                position = i;
                Error("Document markers are not allowed inside quoted scalars.");
            }

            while (i < length && text[i] == ' ')
            {
                i++;
            }

            if (i < length && i - lineStart <= minIndent && !YamlChars.IsBreak(text[i]))
            {
                position = i;
                Error("Continuation lines of a quoted scalar must be indented.");
            }

            while (i < length && text[i] is ' ' or '\t')
            {
                i++;
            }

            if (i < length && YamlChars.IsBreak(text[i]))
            {
                breaks++;
                continue;
            }

            break;
        }

        if (breaks == 0)
        {
            Append(' ');
        }
        else
        {
            AppendRepeat('\n', breaks);
        }

        return i;
    }

    private void ParseBlockScalar(int parentIndent, Properties properties)
    {
        var literal = text[position] == '|';
        position++;
        var chomp = 0;
        var explicitIndent = 0;
        for (var n = 0; n < 2 && position < length; n++)
        {
            var c = text[position];
            if (c is '+' or '-' && chomp == 0)
            {
                chomp = c == '+' ? 1 : -1;
            }
            else if (c is >= '1' and <= '9' && explicitIndent == 0)
            {
                explicitIndent = c - '0';
            }
            else
            {
                break;
            }

            position++;
        }

        if (!IsBlankAt(position))
        {
            Error("Invalid block scalar header.");
        }

        ExpectLineEnd();
        if (position < length)
        {
            position = ConsumeBreak(position);
            lineStart = position;
        }

        var contentIndent = explicitIndent == 0 ? -1 : Math.Max(parentIndent, 0) + explicitIndent;
        bufferLength = 0;
        var pendingBreaks = 0;
        var maxEmptyIndent = 0;
        var hasContent = false;
        var lastLineBroken = false;
        var previousMoreIndented = false;

        while (position < length)
        {
            var start = position;
            var i = start;
            while (i < length && text[i] == ' ')
            {
                i++;
            }

            var spaces = i - start;
            if (spaces == 0 && (IsDocumentMarkerAt(start, '-') || IsDocumentMarkerAt(start, '.')))
            {
                break;
            }

            var lineEnds = i >= length || YamlChars.IsBreak(text[i]);
            if (lineEnds && (contentIndent < 0 || spaces <= contentIndent))
            {
                if (i >= length)
                {
                    // A whitespace-only last line without a break still counts as an empty line.
                    if (spaces > 0)
                    {
                        pendingBreaks++;
                    }

                    position = i;
                    break;
                }

                if (contentIndent < 0 && spaces > maxEmptyIndent)
                {
                    maxEmptyIndent = spaces;
                }

                pendingBreaks++;
                position = lineStart = ConsumeBreak(i);
                continue;
            }

            if (contentIndent < 0)
            {
                if (spaces <= parentIndent)
                {
                    if (text[i] == '\t')
                    {
                        position = i;
                        Error("Tabs are not allowed for indentation.");
                    }

                    break;
                }

                if (spaces < maxEmptyIndent)
                {
                    Error("Leading empty lines of a block scalar are more indented than its content.");
                }

                contentIndent = spaces;
            }

            if (spaces < contentIndent)
            {
                break;
            }

            var contentStart = start + contentIndent;
            var relative = text.AsSpan(contentStart).IndexOfAny(YamlChars.LineBreaks);
            var end = relative < 0 ? length : contentStart + relative;
            var line = text.AsSpan(contentStart, end - contentStart);
            var moreIndented = line.Length > 0 && line[0] is ' ' or '\t';

            if (!hasContent)
            {
                AppendRepeat('\n', pendingBreaks);
            }
            else if (literal || previousMoreIndented || moreIndented)
            {
                AppendRepeat('\n', pendingBreaks + 1);
            }
            else if (pendingBreaks == 0)
            {
                Append(' ');
            }
            else
            {
                AppendRepeat('\n', pendingBreaks);
            }

            Append(line);
            hasContent = true;
            previousMoreIndented = moreIndented;
            pendingBreaks = 0;
            if (end >= length)
            {
                position = length;
                lastLineBroken = true;
                break;
            }

            position = lineStart = ConsumeBreak(end);
            lastLineBroken = true;
        }

        if (chomp >= 0 && hasContent && lastLineBroken)
        {
            Append('\n');
        }

        if (chomp > 0)
        {
            AppendRepeat('\n', pendingBreaks);
        }

        Handler.OnScalar(
            buffer.AsSpan(0, bufferLength),
            literal ? YamlScalarStyle.Literal : YamlScalarStyle.Folded,
            Anchor(properties),
            Tag(properties));
    }

    private void ParseAlias()
    {
        var start = ++position;
        ScanName();
        if (position == start)
        {
            Error("Expected an alias name.");
        }

        Handler.OnAlias(text.AsSpan(start, position - start));
    }

    private Properties ParseProperties(bool flow)
    {
        Properties properties = default;
        while (position < length)
        {
            var c = text[position];
            if (c == '&')
            {
                if (properties.AnchorLength != 0)
                {
                    Error("A node can only have one anchor.");
                }

                var start = ++position;
                ScanName();
                if (position == start)
                {
                    Error("Expected an anchor name.");
                }

                properties.AnchorStart = start;
                properties.AnchorLength = position - start;
            }
            else if (c == '!')
            {
                if (properties.TagLength != 0)
                {
                    Error("A node can only have one tag.");
                }

                var start = position;
                if (position + 1 < length && text[position + 1] == '<')
                {
                    var close = text.AsSpan(position).IndexOfAny('>', '\n', '\r');
                    if (close < 0 || text[position + close] != '>')
                    {
                        Error("Unterminated verbatim tag.");
                    }

                    position += close + 1;
                }
                else
                {
                    position++;
                    ScanName();
                }

                properties.TagStart = start;
                properties.TagLength = position - start;
                if (tagHandles is { Count: > 0 } || properties.TagLength > 2)
                {
                    ResolveTagHandle(ref properties);
                }
            }
            else
            {
                break;
            }

            if (!IsBlankAt(position) && !(flow && YamlChars.IsFlowIndicator(text[position])))
            {
                Error("Expected whitespace after a node property.");
            }

            if (flow)
            {
                SkipToContent();
            }
            else
            {
                SkipInlineSpace();
            }
        }

        return properties;
    }

    private void ScanName()
    {
        while (position < length && !IsBlankAt(position) && !YamlChars.IsFlowIndicator(text[position]))
        {
            position++;
        }
    }

    private bool IsImplicitKeyAhead()
    {
        var i = SkipPropertiesAhead(position);
        if (i >= length)
        {
            return false;
        }

        var c = text[i];
        switch (c)
        {
            case '"':
            case '\'':
                i = SkipQuotedOnLine(i, c);
                break;
            case '[':
            case '{':
                i = SkipFlowOnLine(i);
                break;
            case '*':
                i++;
                while (i < length && !IsBlankAt(i) && !YamlChars.IsFlowIndicator(text[i]))
                {
                    i++;
                }

                break;
            case '\r':
            case '\n':
            case '#':
            case '|':
            case '>':
                return false;
            case ':' when IsBlankAt(i + 1):
                return true;
            default:
                if (c is '-' or '?' && IsBlankAt(i + 1))
                {
                    return false;
                }

                while (true)
                {
                    var relative = text.AsSpan(i).IndexOfAny(YamlChars.BlockPlainStops);
                    if (relative < 0)
                    {
                        return false;
                    }

                    i += relative;
                    var stop = text[i];
                    if (stop == ':')
                    {
                        if (IsBlankAt(i + 1))
                        {
                            return true;
                        }
                    }
                    else if (stop != '#' || text[i - 1] is ' ' or '\t')
                    {
                        return false;
                    }

                    i++;
                }
        }

        if (i < 0)
        {
            return false;
        }

        while (i < length && text[i] is ' ' or '\t')
        {
            i++;
        }

        return i < length && text[i] == ':' && IsBlankAt(i + 1);
    }

    private bool IsFlowPairAhead()
    {
        var i = SkipPropertiesAhead(position);
        if (i >= length)
        {
            return false;
        }

        var c = text[i];
        if (c is '"' or '\'')
        {
            i = SkipQuotedOnLine(i, c);
        }
        else if (c is '[' or '{')
        {
            i = SkipFlowOnLine(i);
        }
        else if (c == '*')
        {
            i++;
            while (i < length && !IsBlankAt(i) && !YamlChars.IsFlowIndicator(text[i]))
            {
                i++;
            }
        }
        else if (YamlChars.IsFlowIndicator(c) || c == '#')
        {
            return false;
        }
        else if (c == ':')
        {
            return IsBlankOrFlowAt(i + 1);
        }
        else
        {
            for (; i < length; i++)
            {
                var ch = text[i];
                if (YamlChars.IsBreak(ch) || YamlChars.IsFlowIndicator(ch))
                {
                    return false;
                }

                if (ch == ':' && IsBlankOrFlowAt(i + 1))
                {
                    return true;
                }

                if (ch == '#' && text[i - 1] is ' ' or '\t')
                {
                    return false;
                }
            }

            return false;
        }

        if (i < 0)
        {
            return false;
        }

        while (i < length && text[i] is ' ' or '\t')
        {
            i++;
        }

        return i < length && text[i] == ':';
    }

    private int SkipPropertiesAhead(int i)
    {
        while (i < length && text[i] is '&' or '!')
        {
            i++;
            while (i < length && !IsBlankAt(i) && !YamlChars.IsFlowIndicator(text[i]))
            {
                i++;
            }

            while (i < length && text[i] is ' ' or '\t')
            {
                i++;
            }
        }

        return i;
    }

    private int SkipQuotedOnLine(int i, char quote)
    {
        for (i++; i < length; i++)
        {
            var c = text[i];
            if (YamlChars.IsBreak(c))
            {
                return -1;
            }

            if (quote == '"' && c == '\\')
            {
                i++;
            }
            else if (c == quote)
            {
                if (quote == '\'' && i + 1 < length && text[i + 1] == '\'')
                {
                    i++;
                    continue;
                }

                return i + 1;
            }
        }

        return -1;
    }

    private int SkipFlowOnLine(int i)
    {
        var nesting = 0;
        while (i < length)
        {
            var c = text[i];
            switch (c)
            {
                case '\r':
                case '\n':
                    return -1;
                case '[':
                case '{':
                    nesting++;
                    break;
                case ']':
                case '}':
                    if (--nesting == 0)
                    {
                        return i + 1;
                    }

                    break;
                case '"':
                case '\'':
                    i = SkipQuotedOnLine(i, c);
                    if (i < 0)
                    {
                        return -1;
                    }

                    continue;
            }

            i++;
        }

        return -1;
    }

    private void EmitEmpty(Properties properties) =>
        Handler.OnScalar(default, YamlScalarStyle.Plain, Anchor(properties), Tag(properties));

    private ReadOnlySpan<char> Anchor(Properties properties) =>
        text.AsSpan(properties.AnchorStart, properties.AnchorLength);

    private ReadOnlySpan<char> Tag(Properties properties) =>
        properties.TagStart >= 0
            ? text.AsSpan(properties.TagStart, properties.TagLength)
            : resolvedTags![~properties.TagStart];

    private void ParseDirective()
    {
        var start = position;
        SkipComment();
        var line = text.AsSpan(start, position - start);
        var comment = line.IndexOf(" #");
        if (comment >= 0)
        {
            line = line[..comment];
        }

        Span<Range> parts = stackalloc Range[4];
        if (line.StartsWith("%YAML") && (line.Length == 5 || line[5] is ' ' or '\t'))
        {
            var version = line[5..].Trim();
            if (yamlDirective)
            {
                Error("Duplicate %YAML directive.");
            }

            if (version.SplitAny(parts, " \t", StringSplitOptions.RemoveEmptyEntries) != 1
                || version.IndexOfAnyExcept("0123456789.") >= 0 || version.Count('.') != 1)
            {
                Error("Invalid %YAML directive.");
            }

            yamlDirective = true;
            return;
        }

        if (!line.StartsWith("%TAG") || (line.Length > 4 && line[4] is not (' ' or '\t')))
        {
            return; // Reserved directives carry no information for this parser.
        }

        var rest = line[4..].Trim();
        var count = rest.SplitAny(parts, " \t", StringSplitOptions.RemoveEmptyEntries);
        if (count != 2 || rest[parts[0]] is not ['!', ..] || rest[parts[0]][^1] != '!')
        {
            Error("Invalid %TAG directive.");
        }

        tagHandles ??= new(StringComparer.Ordinal);
        if (!tagHandles.TryAdd(rest[parts[0]].ToString(), rest[parts[1]].ToString()))
        {
            Error("Duplicate %TAG directive.");
        }
    }

    private void ResolveTagHandle(ref Properties properties)
    {
        var tag = text.AsSpan(properties.TagStart, properties.TagLength);
        if (tag.Length < 2)
        {
            return;
        }

        if (tag[1] == '<')
        {
            if (tag.Contains('%'))
            {
                StoreResolvedTag(ref properties, $"!<{Uri.UnescapeDataString(tag[2..^1].ToString())}>");
            }

            return;
        }

        var second = tag[1..].IndexOf('!');
        var handleLength = second < 0 ? 1 : second + 2;
        var handle = tag[..handleLength];
#if NETSTANDARD2_0 || NETSTANDARD2_1
        if (tagHandles is null || !tagHandles.TryGetValue(handle.ToString(), out var prefix))
#else
        if (tagHandles is null || !tagHandles.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(handle, out var prefix))
#endif
        {
            if (handleLength > 2)
            {
                Error($"Undefined tag handle '{handle.ToString()}'.");
            }

            if (tag.Contains('%'))
            {
                StoreResolvedTag(ref properties, Uri.UnescapeDataString(tag.ToString()));
            }

            return;
        }

        StoreResolvedTag(
            ref properties,
            $"!<{Uri.UnescapeDataString(string.Concat(prefix, tag[handleLength..].ToString()))}>");
    }

    private void StoreResolvedTag(ref Properties properties, string value)
    {
        resolvedTags ??= [];
        resolvedTags.Add(value);
        properties.TagStart = ~(resolvedTags.Count - 1);
        properties.TagLength = resolvedTags[^1].Length;
    }

    private void SkipFlowSpace()
    {
        var line = lineStart;
        SkipToContent();
        if (lineStart != line && position < length)
        {
            if (IsDocumentMarker())
            {
                Error("Document markers are not allowed inside flow collections.");
            }

            if (text.AsSpan(lineStart).IndexOfAnyExcept(' ') <= minIndent)
            {
                Error("Flow collection content must be indented.");
            }
        }
    }

    private void SkipToContent()
    {
        while (position < length)
        {
            switch (text[position])
            {
                case ' ':
                case '\t':
                    position++;
                    break;
                case '\n':
                case '\r':
                    if (position == skipFrom)
                    {
                        position = skipTo;
                        lineStart = skipLineStart;
                        break;
                    }

                    position = lineStart = ConsumeBreak(position);
                    break;
                case '#':
                    if (position > lineStart && text[position - 1] is not (' ' or '\t'))
                    {
                        return;
                    }

                    SkipComment();
                    break;
                default:
                    return;
            }
        }
    }

    private void SkipComment()
    {
        var relative = text.AsSpan(position).IndexOfAny(YamlChars.LineBreaks);
        position = relative < 0 ? length : position + relative;
    }

    private void SkipInlineSpace()
    {
        while (position < length && text[position] is ' ' or '\t')
        {
            position++;
        }
    }

    private void ExpectLineEnd()
    {
        SkipInlineSpace();
        if (position >= length)
        {
            return;
        }

        var c = text[position];
        if (c == '#')
        {
            if (position > lineStart && text[position - 1] is not (' ' or '\t'))
            {
                Error("Comments must be separated from other tokens by whitespace.");
            }

            SkipComment();
            return;
        }

        if (!YamlChars.IsBreak(c))
        {
            Error(c == ':' ? "Mapping values are not allowed here." : "Unexpected content after a node.");
        }
    }

    private bool AtLineEndOrComment()
    {
        if (position >= length)
        {
            return true;
        }

        var c = text[position];
        return YamlChars.IsBreak(c) || (c == '#' && (position == lineStart || text[position - 1] is ' ' or '\t'));
    }

    private bool IsFirstOnLine()
    {
        for (var i = lineStart; i < position; i++)
        {
            if (text[i] != ' ')
            {
                return false;
            }
        }

        return true;
    }

    private void CheckIndentation()
    {
        if (text.AsSpan(lineStart, position - lineStart).Contains('\t'))
        {
            Error("Tabs are not allowed for indentation.");
        }
    }

    private bool IsSequenceEntry() => position < length && text[position] == '-' && IsBlankAt(position + 1);

    private bool IsDocumentMarker() => IsDocumentMarkerAt(position, '-') || IsDocumentMarkerAt(position, '.');

    private bool IsDocumentMarkerAt(int i, char marker) =>
        i + 2 < length &&
        text[i] == marker && text[i + 1] == marker && text[i + 2] == marker &&
        IsBlankAt(i + 3) &&
        (i == 0 || YamlChars.IsBreak(text[i - 1]) || (i == 1 && text[0] == '\uFEFF'));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsBlankAt(int i) => i >= length || text[i] is ' ' or '\t' or '\n' or '\r';

    private bool IsBlankOrFlowAt(int i) => IsBlankAt(i) || YamlChars.IsFlowIndicator(text[i]);

    private int ConsumeBreak(int i) => text[i] == '\r' && i + 1 < length && text[i + 1] == '\n' ? i + 2 : i + 1;

    private void AppendTrimmed(int start, int end)
    {
        while (end > start && text[end - 1] is ' ' or '\t')
        {
            end--;
        }

        Append(text.AsSpan(start, end - start));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Append(char c)
    {
        if (bufferLength == buffer.Length)
        {
            Grow(1);
        }

        buffer[bufferLength++] = c;
    }

    private void Append(ReadOnlySpan<char> value)
    {
        if (bufferLength + value.Length > buffer.Length)
        {
            Grow(value.Length);
        }

        value.CopyTo(buffer.AsSpan(bufferLength));
        bufferLength += value.Length;
    }

    private void AppendRepeat(char c, int count)
    {
        if (count <= 0)
        {
            return;
        }

        if (bufferLength + count > buffer.Length)
        {
            Grow(count);
        }

        buffer.AsSpan(bufferLength, count).Fill(c);
        bufferLength += count;
    }

    private void Grow(int additional)
    {
        var next = ArrayPool<char>.Shared.Rent(Math.Max(Math.Max(256, buffer.Length * 2), bufferLength + additional));
        buffer.AsSpan(0, bufferLength).CopyTo(next);
        ReleaseBuffer();
        buffer = next;
    }

    [DoesNotReturn]
    public void ThrowWithLocation(YamlException inner)
    {
        var (line, column) = GetLocation();
        throw new YamlException(inner.Message, line, column, inner.InnerException);
    }

    [DoesNotReturn]
    private void Error(string message)
    {
        var (line, column) = GetLocation();
        throw new YamlException(message, line, column);
    }

    private (int Line, int Column) GetLocation()
    {
        var end = Math.Min(position, length);
        var line = 1;
        for (var i = 0; i < end; i++)
        {
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 >= length || text[i + 1] != '\n')))
            {
                line++;
            }
        }

        var start = end;
        while (start > 0 && !YamlChars.IsBreak(text[start - 1]))
        {
            start--;
        }

        return (line, end - start + 1);
    }
}
