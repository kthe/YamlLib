using System.Buffers;
using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Allocation-light, single-pass YAML 1.2 parser that pushes events to a handler.</summary>
public static class YamlParser
{
    /// <summary>Default maximum nesting depth accepted by <see cref="Parse{THandler}"/>.</summary>
    public const int DefaultMaxDepth = 256;

    /// <summary>Largest nesting depth that can be configured for parsing.</summary>
    public const int MaximumMaxDepth = 1024;

    /// <summary>Default maximum number of UTF-16 characters accepted by <see cref="Parse{THandler}"/>.</summary>
    public const int DefaultMaxInputLength = 16 * 1024 * 1024;

    /// <summary>Default maximum number of alias events accepted by document-model parsing.</summary>
    public const int DefaultMaxAliasCount = 1024;

    /// <summary>
    /// Parses YAML text and reports each document through <paramref name="handler"/>.
    /// </summary>
    /// <typeparam name="THandler">Event handler type. Struct handlers avoid virtual dispatch.</typeparam>
    /// <param name="yaml">YAML text to parse.</param>
    /// <param name="handler">Handler that receives document and node events.</param>
    /// <param name="maxDepth">Maximum nesting depth, from one through <see cref="MaximumMaxDepth"/>.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is outside its supported range.</exception>
    /// <exception cref="YamlException">The input is too long or contains invalid YAML.</exception>
    public static void Parse<THandler>(
        string yaml,
        ref THandler handler,
        int maxDepth = DefaultMaxDepth,
        int maxInputLength = DefaultMaxInputLength)
        where THandler : IYamlEventHandler
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(
            maxDepth,
            1);
        YamlGuard.ThrowIfGreaterThan(
            maxDepth,
            MaximumMaxDepth);
        YamlGuard.ThrowIfLessThan(
            maxInputLength,
            1);
        // Reject oversized input before creating parser state or emitting events.
        if (yaml.Length > maxInputLength)
        {
            throw new YamlException($"The input exceeds the maximum length of {maxInputLength} characters.");
        }

        var parser = new YamlParserCore<THandler>(
            yaml,
            handler,
            maxDepth);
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

/// <summary>Character sets and predicates used by the YAML scanner.</summary>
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

    /// <summary>Tests for a flow collection delimiter.</summary>
    /// <param name="c">Character to test.</param>
    /// <returns>Whether the character is a flow delimiter.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsFlowIndicator(char c)
    {
        bool result = c is ',' or '[' or ']' or '{' or '}';
        return result;
    }

    /// <summary>Tests for a carriage return or line feed.</summary>
    /// <param name="c">Character to test.</param>
    /// <returns>Whether the character is a line break.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsBreak(char c)
    {
        bool result1 = c is '\n' or '\r';
        return result1;
    }
}

/// <summary>Maintains scanning state and emits YAML events to a handler.</summary>
/// <typeparam name="THandler">Type of the event handler.</typeparam>
/// <remarks>Initializes a parser over the supplied text.</remarks>
/// <param name="text">YAML source text.</param>
/// <param name="handler">Handler receiving parser events.</param>
/// <param name="maxDepth">Maximum allowed node nesting.</param>
internal partial struct YamlParserCore<THandler>(
    string text,
    THandler handler,
    int maxDepth)
    where THandler : IYamlEventHandler
{
#if NETSTANDARD2_0 || NETSTANDARD2_1
    private const string DirectiveVersionChars = "0123456789.";
#else
    private static readonly SearchValues<char> DirectiveVersionChars = SearchValues.Create("0123456789.");
#endif

    /// <summary>Identifies the position in which a block node is being parsed.</summary>
    private enum Context
    {
        Root,
        MappingValue,
        SequenceItem,
        ExplicitKey,
    }

    /// <summary>Stores source offsets for a node's anchor and tag.</summary>
    private struct Properties
    {
        public int AnchorStart;
        public int AnchorLength;
        public int TagStart;
        public int TagLength;

        public readonly bool HasAny
        {
            get
            {
                bool result2 = AnchorLength != 0 || TagLength != 0;
                return result2;
            }
        }
    }

    private readonly string text = text;
    private readonly int length = text.Length;
    private readonly int maxDepth = maxDepth;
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


    public THandler Handler = handler;

    private readonly int Column
    {
        get
        {
            int result3 = position - lineStart;
            return result3;
        }
    }

    /// <summary>Returns the pooled scalar buffer after clearing it.</summary>
    public void ReleaseBuffer()
    {
        // The empty array is the unpooled sentinel and must not be returned to the pool.
        if (buffer.Length != 0)
        {
            ArrayPool<char>.Shared.Return(
                buffer,
                clearArray: true);
            buffer = [];
        }
    }

    /// <summary>Parses the stream, processing directives and emitting document events.</summary>
    public void Parse()
    {
        // YAML permits a UTF-8 BOM; treating it as a one-character prefix keeps columns accurate.
        if (length > 0 && text[0] == '\uFEFF')
        {
            lineStart = 1;
            position = lineStart;
        }

        while (true)
        {
            var directives = false;
            while (true)
            {
                SkipToContent();
                // Directives are recognized only at the beginning of a physical line.
                if (position < length && position == lineStart && text[position] == '%')
                {
                    directives = true;
                    ParseDirective();
                    continue;
                }

                break;
            }

            // A trailing directive is malformed, while ordinary end-of-input ends the stream.
            if (position >= length)
            {
                // Directives configure a document and cannot stand alone.
                if (directives)
                {
                    Error("Directives must be followed by a document.");
                }

                return;
            }

            // A standalone document-end marker may separate documents but cannot follow directives.
            if (IsDocumentMarkerAt(
                position,
                '.'))
            {
                // Reject directive state that would otherwise be silently discarded.
                if (directives)
                {
                    Error("Directives must be followed by a document.");
                }

                position += 3;
                ExpectLineEnd();
                continue;
            }

            // Consume an explicit document start marker before parsing its root.
            if (IsDocumentMarkerAt(
                position,
                '-'))
            {
                position += 3;
                // Keep marker separation strict so it cannot merge into scalar content.
                if (!IsBlankAt(position))
                {
                    Error("Expected whitespace after '---'.");
                }
            }
            else if (directives)
            {
                // Reject directives without a start marker instead of silently ignoring them.
                Error("Expected '---' after directives.");
            }

            minIndent = -1;
            Handler.OnDocumentStart();
            ParseNode(
                -1,
                Context.Root);
            SkipToContent();
            Handler.OnDocumentEnd();
            tagHandles?.Clear();
            resolvedTags?.Clear();
            yamlDirective = false;

            // A new start marker begins the next document, including an empty one.
            if (position >= length || IsDocumentMarkerAt(
                position,
                '-'))
            {
                continue;
            }

            // A document-end marker closes this document and permits another to follow.
            if (IsDocumentMarkerAt(
                position,
                '.'))
            {
                position += 3;
                ExpectLineEnd();
                continue;
            }

            Error("Expected the end of the document.");
        }
    }

    /// <summary>Parses a block node while enforcing the nesting limit.</summary>
    /// <param name="parentIndent">Indentation of the enclosing node.</param>
    /// <param name="context">Position of the node in its parent.</param>
    private void ParseNode(
        int parentIndent,
        Context context)
    {
        depth++;
        // Bound recursion before descending so malformed nesting cannot overrun the configured limit.
        if (depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        ParseNodeCore(
            parentIndent,
            context);
        depth--;
    }

    /// <summary>Recognizes node properties and dispatches to the appropriate block or inline parser.</summary>
    /// <param name="parentIndent">Indentation of the enclosing node.</param>
    /// <param name="context">Position of the node in its parent.</param>
    private void ParseNodeCore(
        int parentIndent,
        Context context)
    {
        var separatorHasTab = false;
        while (position < length)
        {
            var ch = text[position];
            // Tabs are tracked separately because their validity depends on parsing context.
            if (ch == '\t')
            {
                separatorHasTab = true;
            }
            else if (ch != ' ')
            {
                // Stop at the first non-space so the parser can consume the content character.
                break;
            }

            position++;
        }

        Properties properties = default;
        var collectionsAllowed = context is Context.SequenceItem or Context.ExplicitKey ||
            (context == Context.Root && IsFirstOnLine());

        // Inline tokens can be dispatched immediately; blank lines need indentation analysis first.
        if (!AtLineEndOrComment())
        {
            // Tabs before collection syntax are invalid even where scalar separators may contain them.
            if (context != Context.Root && separatorHasTab &&
                ((text[position] is '-' or '?' or ':' && IsBlankAt(position + 1)) || IsImplicitKeyAhead()))
            {
                Error("Tabs are not allowed before block collection indicators.");
            }

            // Recognize a block mapping before treating its key as an inline scalar.
            if (collectionsAllowed && IsImplicitKeyAhead())
            {
                ParseBlockMapping(
                    Column,
                    properties);
                return;
            }

            // Read properties before deciding whether a collection indicator is still allowed.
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
            // An omitted node is empty when input ends or indentation returns to its parent.
            if (position >= length || IsDocumentMarker() || (column <= parentIndent && !indentless))
            {
                EmitEmpty(properties);
                return;
            }

            // Tabs on continuation lines are accepted only after sufficient space indentation.
            if (text.AsSpan(
                lineStart,
                position - lineStart).Contains('\t'))
            {
                // Tabs may only separate a scalar from indentation that is already sufficient.
                var spaces = text.AsSpan(lineStart).IndexOfAnyExcept(' ');
                // Reject tabs that could obscure collection boundaries or key structure.
                if (spaces <= parentIndent || IsImplicitKeyAhead() ||
                    (text[position] is '-' or '?' or ':' && IsBlankAt(position + 1)))
                {
                    Error("Tabs are not allowed for indentation.");
                }
            }

            collectionsAllowed = true;
            // The first content after blank lines may start a block mapping.
            if (IsImplicitKeyAhead())
            {
                ParseBlockMapping(
                    column,
                    properties);
                return;
            }

            // Continue collecting multiline properties only while another property marker follows.
            if (text[position] is not ('&' or '!'))
            {
                break;
            }

            // Properties may be spread over several lines before the node itself.
            var more = ParseProperties(flow: false);
            // Merge a later anchor only if this property line actually supplied one.
            if (more.AnchorLength != 0)
            {
                // YAML nodes may have at most one anchor even when properties span lines.
                if (properties.AnchorLength != 0)
                {
                    Error("A node can only have one anchor.");
                }

                properties.AnchorStart = more.AnchorStart;
                properties.AnchorLength = more.AnchorLength;
            }

            // Merge a later tag only if this property line actually supplied one.
            if (more.TagLength != 0)
            {
                // YAML nodes may have at most one tag even when properties span lines.
                if (properties.TagLength != 0)
                {
                    Error("A node can only have one tag.");
                }

                properties.TagStart = more.TagStart;
                properties.TagLength = more.TagLength;
            }
        }

        var c = text[position];
        // Block collection indicators are interpreted only in contexts that allow collections.
        if (c == '-' && IsBlankAt(position + 1))
        {
            // Inline-only contexts must not reinterpret a dash as a block sequence.
            if (!collectionsAllowed)
            {
                Error("Block sequence entries are not allowed here.");
            }

            ParseBlockSequence(
                Column,
                properties);
        }
        // The explicit-key indicator also introduces a block mapping.
        else if (c == '?' && IsBlankAt(position + 1))
        {
            // Inline-only contexts cannot contain explicit block keys.
            if (!collectionsAllowed)
            {
                Error("Explicit mapping keys are not allowed here.");
            }

            ParseBlockMapping(
                Column,
                properties);
        }
        else if (c is '|' or '>')
        {
            // These indicators select block-scalar parsing and its dedicated indentation rules.
            ParseBlockScalar(
                parentIndent,
                properties);
        }
        // All other forms use inline parsing followed by a line-end validation.
        else
        {
            ParseInlineNode(
                properties,
                parentIndent);
            ExpectLineEnd();
        }
    }

    /// <summary>Parses an inline alias, flow collection, quoted scalar, or plain scalar.</summary>
    /// <param name="properties">Anchor and tag already read for the node.</param>
    /// <param name="parentIndent">Parent indentation governing continuation lines.</param>
    private void ParseInlineNode(
        Properties properties,
        int parentIndent)
    {
        minIndent = parentIndent;
        switch (text[position])
        {
            case '*':
                // Alias properties are forbidden by YAML and cannot be attached to a target node.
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
                ParsePlain(
                properties,
                parentIndent,
                flow: false,
                isKey: false);
                break;
        }
    }

    /// <summary>Parses a block mapping, emitting keys and values until indentation decreases.</summary>
    /// <param name="indent">Mapping entry indentation.</param>
    /// <param name="properties">Mapping anchor and tag.</param>
    private void ParseBlockMapping(
        int indent,
        Properties properties)
    {
        Handler.OnMappingStart(
            Anchor(properties),
            Tag(properties),
            isFlow: false);
        while (true)
        {
            // Explicit keys may omit their value, which is represented by an empty scalar.
            if (text[position] == '?' && IsBlankAt(position + 1))
            {
                position++;
                ParseNode(
                    indent,
                    Context.ExplicitKey);
                SkipToContent();
                // Consume an explicit value only at the mapping's own indentation.
                if (position < length && !IsDocumentMarker() && Column == indent &&
                    text[position] == ':' && IsBlankAt(position + 1))
                {
                    position++;
                    ParseNode(
                        indent,
                        Context.ExplicitKey);
                }
                // An absent explicit value is a valid empty node.
                else
                {
                    EmitEmpty(default);
                }
            }
            // Implicit keys must be followed by a separated mapping colon.
            else
            {
                ParseImplicitKey();
                SkipInlineSpace();
                // Require a whitespace-separated colon so plain key text remains unambiguous.
                if (position >= length || text[position] != ':' || !IsBlankAt(position + 1))
                {
                    Error("Expected ':' after a mapping key.");
                }

                position++;
                ParseNode(
                    indent,
                    Context.MappingValue);
            }

            SkipToContent();
            // A document boundary ends the current mapping without consuming the next marker.
            if (position >= length || IsDocumentMarker())
            {
                break;
            }

            var column = Column;
            // Lower indentation closes this mapping and returns control to its parent.
            if (column < indent)
            {
                break;
            }

            // Higher indentation cannot silently create an unintroduced nested key.
            if (column > indent)
            {
                Error("Unexpected indentation; expected a mapping key.");
            }

            CheckIndentation();
            // Sequence indicators cannot replace a mapping key at the same indentation.
            if (IsSequenceEntry())
            {
                Error("Unexpected sequence entry inside a mapping.");
            }
        }

        Handler.OnMappingEnd();
    }

    /// <summary>Parses a single-line implicit mapping key and checks its nesting depth.</summary>
    private void ParseImplicitKey()
    {
        depth++;
        // Implicit keys count toward depth independently of their containing mapping.
        if (depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        Properties properties = default;
        // Key properties are parsed before dispatching its scalar or flow form.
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
                // Aliases cannot carry properties, including when used as mapping keys.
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
                ParsePlain(
                properties,
                -1,
                flow: false,
                isKey: true);
                break;
        }

        // Implicit keys are single-line by definition, unlike explicit keys.
        if (lineStart != keyLine)
        {
            Error("Implicit keys must be on a single line.");
        }

        depth--;
    }

    /// <summary>Parses block sequence entries at the same indentation.</summary>
    /// <param name="indent">Sequence entry indentation.</param>
    /// <param name="properties">Sequence anchor and tag.</param>
    private void ParseBlockSequence(
        int indent,
        Properties properties)
    {
        Handler.OnSequenceStart(
            Anchor(properties),
            Tag(properties),
            isFlow: false);
        while (true)
        {
            position++;
            ParseNode(
                indent,
                Context.SequenceItem);
            SkipToContent();
            // Document boundaries end the sequence and remain available to the stream parser.
            if (position >= length || IsDocumentMarker())
            {
                break;
            }

            var column = Column;
            // Decreased indentation closes this sequence.
            if (column < indent)
            {
                break;
            }

            // Increased indentation without a collection indicator is structurally invalid.
            if (column > indent)
            {
                Error("Unexpected indentation; expected a sequence entry.");
            }

            CheckIndentation();
            // A same-indent non-dash line belongs to the enclosing parse context.
            if (!IsSequenceEntry())
            {
                break;
            }
        }

        Handler.OnSequenceEnd();
    }


}
