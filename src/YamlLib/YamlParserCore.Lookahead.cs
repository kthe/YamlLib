using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Contains parser operations for a portion of the YAML grammar.</summary>
internal partial struct YamlParserCore<THandler>
    where THandler : IYamlEventHandler
{
    /// <summary>Looks ahead on the current line for a block implicit key and separator.</summary>
    /// <returns>Whether an implicit mapping key is detected.</returns>
    private readonly bool IsImplicitKeyAhead()
    {
        var i = SkipPropertiesAhead(position);
        // A property sequence ending at input cannot be a complete implicit key.
        if (i >= length)
        {
            return false;
        }

        var c = text[i];
        switch (c)
        {
            case '"':
            case '\'':
                i = SkipQuotedOnLine(
                i,
                c);
                break;
            case '[':
            case '{':
                i = SkipFlowOnLine(i);
                break;
            case '*':
                // Skip an alias name because its body does not contain a key separator.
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
                // These forms are not single-line implicit keys.
                return false;
            case ':' when IsBlankAt(i + 1):
                // A separated leading colon represents an empty key.
                return true;
            default:
                // A leading block indicator without separation cannot begin a plain key.
                if (c is '-' or '?' && IsBlankAt(i + 1))
                {
                    return false;
                }

                while (true)
                {
                    var relative = text.AsSpan(i).IndexOfAny(YamlChars.BlockPlainStops);
                    // A plain key without a structural stop runs to line end and is incomplete.
                    if (relative < 0)
                    {
                        return false;
                    }

                    i += relative;
                    var stop = text[i];
                    // Colon separates the key only when followed by whitespace.
                    if (stop == ':')
                    {
                        // Embedded colons remain part of the key text.
                        if (IsBlankAt(i + 1))
                        {
                            return true;
                        }
                    }
                    else if (stop != '#' || text[i - 1] is ' ' or '\t')
                    {
                        // Keep hashes inside plain keys; only separated hashes begin comments.
                        return false;
                    }

                    i++;
                }
        }

        // Quoted and flow lookahead report -1 when no same-line closing delimiter exists.
        if (i < 0)
        {
            return false;
        }

        while (i < length && text[i] is ' ' or '\t')
        {
            i++;
        }

        // Accept only a separator with YAML's required whitespace boundary.
        var hasSeparator = i < length && text[i] == ':' && IsBlankAt(i + 1);
        return hasSeparator;
    }

    /// <summary>Looks ahead for a key/value pair within a flow sequence.</summary>
    /// <returns>Whether a flow pair is detected.</returns>
    private readonly bool IsFlowPairAhead()
    {
        var i = SkipPropertiesAhead(position);
        // Empty input after properties cannot introduce a flow pair.
        if (i >= length)
        {
            return false;
        }

        var c = text[i];
        // Quoted and nested keys are skipped as units to ignore colons inside them.
        if (c is '"' or '\'')
        {
            i = SkipQuotedOnLine(
                i,
                c);
        }
        else if (c is '[' or '{')
        {
            // Skip nested content so its internal colons cannot appear to separate this key.
            i = SkipFlowOnLine(i);
        }
        else if (c == '*')
        {
            // Consume aliases as a unit so their name characters are not mistaken for separators.
            i++;
            while (i < length && !IsBlankAt(i) && !YamlChars.IsFlowIndicator(text[i]))
            {
                i++;
            }
        }
        else if (YamlChars.IsFlowIndicator(c) || c == '#')
        {
            // A flow delimiter or comment cannot begin a nonempty plain key.
            return false;
        }
        else if (c == ':')
        {
            // Accept the empty-key form only when the colon has a valid YAML boundary.
            var pairFollows = IsBlankOrFlowAt(i + 1);
            return pairFollows;
        }
        // Scan plain text until a flow delimiter, comment, or mapping colon is reached.
        else
        {
            for (; i < length; i++)
            {
                var ch = text[i];
                // A line or collection boundary ends lookahead before a pair separator.
                if (YamlChars.IsBreak(ch) || YamlChars.IsFlowIndicator(ch))
                {
                    return false;
                }

                // In flow context, a colon may be followed by whitespace or a delimiter.
                if (ch == ':' && IsBlankOrFlowAt(i + 1))
                {
                    return true;
                }

                // A separated comment prevents any later colon from belonging to this key.
                if (ch == '#' && text[i - 1] is ' ' or '\t')
                {
                    return false;
                }
            }

            return false;
        }

        // Unterminated quoted or nested keys cannot be complete pairs on this line.
        if (i < 0)
        {
            return false;
        }

        while (i < length && text[i] is ' ' or '\t')
        {
            i++;
        }

        // The delimiter alone is sufficient after a quoted or nested key in flow context.
        var hasSeparator = i < length && text[i] == ':';
        return hasSeparator;
    }

    /// <summary>Skips node properties during lookahead without changing parser position.</summary>
    /// <param name="i">Starting source offset.</param>
    /// <returns>Offset following the properties and inline whitespace.</returns>
    private readonly int SkipPropertiesAhead(int i)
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

    /// <summary>Skips a quoted scalar during single-line lookahead.</summary>
    /// <param name="i">Offset of the opening quote.</param>
    /// <param name="quote">Quote character.</param>
    /// <returns>Offset after the closing quote, or minus one if not found on the line.</returns>
    private readonly int SkipQuotedOnLine(
        int i,
        char quote)
    {
        for (i++; i < length; i++)
        {
            var c = text[i];
            // Lookahead is intentionally line-bounded to avoid accepting multiline implicit keys.
            if (YamlChars.IsBreak(c))
            {
                int result = -1;
                return result;
            }

            // Backslash escapes the next character only in double-quoted scalars.
            if (quote == '"' && c == '\\')
            {
                i++;
            }
            // Single and double quotes both close here, with doubled single quotes handled below.
            else if (c == quote)
            {
                // A doubled single quote is content, not the closing delimiter.
                if (quote == '\'' && i + 1 < length && text[i + 1] == '\'')
                {
                    i++;
                    continue;
                }

                var end = i + 1;
                return end;
            }
        }

        int result1 = -1;
        return result1;
    }

    /// <summary>Skips a nested flow collection during single-line lookahead.</summary>
    /// <param name="i">Offset of the opening delimiter.</param>
    /// <returns>Offset after the closing delimiter, or minus one if not found on the line.</returns>
    private readonly int SkipFlowOnLine(int i)
    {
        var nesting = 0;
        while (i < length)
        {
            var c = text[i];
            switch (c)
            {
                // A flow collection must close before a physical line break.
                case '\r':
                case '\n':
                    {
                        int result2 = -1;
                        return result2;
                    }
                case '[':
                case '{':
                    nesting++;
                    break;
                case ']':
                case '}':
                    nesting--;
                    // Matching any closing delimiter ends the outer lookahead collection.
                    if (nesting == 0)
                    {
                        var end = i + 1;
                        return end;
                    }

                    break;
                case '"':
                case '\'':
                    i = SkipQuotedOnLine(
                    i,
                    c);
                    // Propagate an unterminated quoted value as an incomplete collection.
                    if (i < 0)
                    {
                        int result3 = -1;
                        return result3;
                    }

                    continue;
            }

            i++;
        }

        int result4 = -1;
        return result4;
    }

    /// <summary>Emits an empty plain scalar for an omitted node.</summary>
    /// <param name="properties">Anchor and tag of the omitted node.</param>
    private void EmitEmpty(Properties properties)
    {
        Handler.OnScalar(
            default,
            YamlScalarStyle.Plain,
            Anchor(properties),
            Tag(properties));
    }

    /// <summary>Retrieves a node's anchor from the source.</summary>
    /// <param name="properties">Node property offsets.</param>
    /// <returns>The anchor span, or an empty span.</returns>
    private readonly ReadOnlySpan<char> Anchor(Properties properties)
    {
        ReadOnlySpan<char> result5 = text.AsSpan(
            properties.AnchorStart,
            properties.AnchorLength);
        return result5;
    }

    /// <summary>Retrieves a source or resolved tag for a node.</summary>
    /// <param name="properties">Node property offsets.</param>
    /// <returns>The tag span, or an empty span.</returns>
    private readonly ReadOnlySpan<char> Tag(Properties properties)
    {
        ReadOnlySpan<char> result6 = properties.TagStart >= 0
            ? text.AsSpan(
            properties.TagStart,
            properties.TagLength)
            : resolvedTags![~properties.TagStart];
        return result6;
    }

    /// <summary>Parses YAML and tag directives, checking duplicates and malformed values.</summary>
    private void ParseDirective()
    {
        var start = position;
        SkipComment();
        var line = text.AsSpan(
            start,
            position - start);
        var comment = line.IndexOf(" #");
        // Remove directive comments before token validation.
        if (comment >= 0)
        {
            line = line[..comment];
        }

        Span<Range> parts = stackalloc Range[4];
        // YAML version directives validate the version but do not alter parser resolution rules.
        if (line.StartsWith("%YAML") && (line.Length == 5 || line[5] is ' ' or '\t'))
        {
            var version = line[5..].Trim();
            // A stream may contain at most one YAML version directive.
            if (yamlDirective)
            {
                Error("Duplicate %YAML directive.");
            }

            // Reject malformed versions rather than accepting partial directive syntax.
            if (version.SplitAny(
                parts,
                " \t",
                StringSplitOptions.RemoveEmptyEntries) != 1
                || version.IndexOfAnyExcept(DirectiveVersionChars) >= 0 || version.Count('.') != 1)
            {
                Error("Invalid %YAML directive.");
            }

            yamlDirective = true;
            return;
        }

        // Reserved directives are ignored, while malformed %TAG prefixes remain errors.
        if (!line.StartsWith("%TAG") || (line.Length > 4 && line[4] is not (' ' or '\t')))
        {
            return; // Reserved directives carry no information for this parser.
        }

        var rest = line[4..].Trim();
        var count = rest.SplitAny(
            parts,
            " \t",
            StringSplitOptions.RemoveEmptyEntries);
        // A TAG directive requires exactly one handle and one prefix with valid delimiters.
        if (count != 2 || rest[parts[0]] is not ['!', ..] || rest[parts[0]][^1] != '!')
        {
            Error("Invalid %TAG directive.");
        }

        tagHandles ??= [with(StringComparer.Ordinal)];
        // Preserve the first mapping and reject duplicate handles explicitly.
        if (!tagHandles.TryAdd(
            rest[parts[0]].ToString(),
            rest[parts[1]].ToString()))
        {
            Error("Duplicate %TAG directive.");
        }
    }

    /// <summary>Expands a tag handle and decodes percent escapes when needed.</summary>
    /// <param name="properties">Properties whose tag reference may be replaced.</param>
    private void ResolveTagHandle(ref Properties properties)
    {
        var tag = text.AsSpan(
            properties.TagStart,
            properties.TagLength);
        // A one-character tag has no handle or suffix to expand.
        if (tag.Length < 2)
        {
            return;
        }

        // Verbatim tags use URI decoding but do not consult %TAG handles.
        if (tag[1] == '<')
        {
            // Avoid allocating a resolved-tag entry when no escapes need decoding.
            if (tag.Contains('%'))
            {
                StoreResolvedTag(
                    ref properties,
                    $"!<{Uri.UnescapeDataString(tag[2..^1].ToString())}>");
            }

            return;
        }

        var second = tag[1..].IndexOf('!');
        var handleLength = second < 0 ? 1 : second + 2;
        var handle = tag[..handleLength];
#if NETSTANDARD2_0 || NETSTANDARD2_1
        // Older targets require a temporary string for span-key dictionary lookup.
        if (tagHandles is null || !tagHandles.TryGetValue(
            handle.ToString(),
            out var prefix))
#else
        // Newer targets can match a handle directly from the source span.
        if (tagHandles is null || !tagHandles.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(
            handle,
            out var prefix))
#endif
        {
            // A default handle may remain unresolved, but a named handle must be declared.
            if (handleLength > 2)
            {
                var handleName = handle.ToString();
                Error($"Undefined tag handle '{handleName}'.");
            }

            // Decode escaped shorthand tags even when no handle expansion applies.
            if (tag.Contains('%'))
            {
                StoreResolvedTag(
                    ref properties,
                    Uri.UnescapeDataString(tag.ToString()));
            }

            return;
        }

        StoreResolvedTag(
            ref properties,
            $"!<{Uri.UnescapeDataString(string.Concat(
                    prefix,
                    tag[handleLength..].ToString()))}>");
    }

    /// <summary>Stores a resolved tag and updates the node's encoded tag reference.</summary>
    /// <param name="properties">Properties to update.</param>
    /// <param name="value">Resolved tag text.</param>
    private void StoreResolvedTag(
        ref Properties properties,
        string value)
    {
        resolvedTags ??= [];
        resolvedTags.Add(value);
        properties.TagStart = ~(resolvedTags.Count - 1);
        properties.TagLength = resolvedTags[^1].Length;
    }

    /// <summary>Skips flow whitespace and comments, validating continuation indentation and document markers.</summary>
    private void SkipFlowSpace()
    {
        var line = lineStart;
        SkipToContent();
        // Validate indentation only when skipping actually crossed a line boundary.
        if (lineStart != line && position < length)
        {
            // Document markers cannot terminate a multiline flow collection.
            if (IsDocumentMarker())
            {
                Error("Document markers are not allowed inside flow collections.");
            }

            // Flow content must remain deeper than the line where its collection began.
            if (text.AsSpan(lineStart).IndexOfAnyExcept(' ') <= minIndent)
            {
                Error("Flow collection content must be indented.");
            }
        }
    }

    /// <summary>Skips whitespace, line breaks, and separated comments to the next content.</summary>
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
                    // Reuse plain-scalar lookahead offsets so the same indentation is not rescanned.
                    if (position == skipFrom)
                    {
                        position = skipTo;
                        lineStart = skipLineStart;
                        break;
                    }

                    lineStart = ConsumeBreak(position);
                    position = lineStart;
                    break;
                case '#':
                    // Treat an adjacent hash as scalar text instead of silently consuming a comment.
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

    /// <summary>Advances to the next line break or end of input.</summary>
    private void SkipComment()
    {
        var relative = text.AsSpan(position).IndexOfAny(YamlChars.LineBreaks);
        position = relative < 0 ? length : position + relative;
    }

    /// <summary>Skips spaces and tabs without crossing a line break.</summary>
    private void SkipInlineSpace()
    {
        while (position < length && text[position] is ' ' or '\t')
        {
            position++;
        }
    }

    /// <summary>Requires only whitespace or a separated comment after the current node.</summary>
    private void ExpectLineEnd()
    {
        SkipInlineSpace();
        // End-of-input already satisfies the requirement for no trailing content.
        if (position >= length)
        {
            return;
        }

        var c = text[position];
        // A comment is allowed after a node only when separated from its preceding token.
        if (c == '#')
        {
            // Reject adjacent hashes so malformed scalar text is not hidden as a comment.
            if (position > lineStart && text[position - 1] is not (' ' or '\t'))
            {
                Error("Comments must be separated from other tokens by whitespace.");
            }

            SkipComment();
            return;
        }

        // Any non-break trailing character would merge two nodes on one line.
        if (!YamlChars.IsBreak(c))
        {
            Error(c == ':' ? "Mapping values are not allowed here." : "Unexpected content after a node.");
        }
    }

    /// <summary>Checks whether the current position ends the line's content.</summary>
    /// <returns>Whether at end of input, a line break, or a separated comment.</returns>
    private readonly bool AtLineEndOrComment()
    {
        // End-of-input is a valid line ending for the current node.
        if (position >= length)
        {
            return true;
        }

        var c = text[position];
        var isLineEnd = YamlChars.IsBreak(c) ||
            (c == '#' && (position == lineStart || text[position - 1] is ' ' or '\t'));
        return isLineEnd;
    }

    /// <summary>Checks whether only indentation spaces precede the current position.</summary>
    /// <returns>Whether the current position is first content on the line.</returns>
    private readonly bool IsFirstOnLine()
    {
        for (var i = lineStart; i < position; i++)
        {
            // Tabs do not count as indentation for block-node classification.
            if (text[i] != ' ')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rejects tabs in the current line's indentation.</summary>
    private readonly void CheckIndentation()
    {
        // Only reject a tab when it occurs in the indentation prefix being checked.
        if (text.AsSpan(
            lineStart,
            position - lineStart).Contains('\t'))
        {
            Error("Tabs are not allowed for indentation.");
        }
    }

    /// <summary>Checks whether the current position begins a block sequence entry.</summary>
    /// <returns>Whether a dash followed by whitespace or end of input is present.</returns>
    private readonly bool IsSequenceEntry()
    {
        bool result7 = position < length && text[position] == '-' && IsBlankAt(position + 1);
        return result7;
    }

    /// <summary>Checks for a document boundary at the current position.</summary>
    /// <returns>Whether a start or end marker is present.</returns>
    private readonly bool IsDocumentMarker()
    {
        bool result8 = IsDocumentMarkerAt(
            position,
            '-') || IsDocumentMarkerAt(
            position,
            '.');
        return result8;
    }

    /// <summary>Checks for a line-start document marker with a valid trailing separator.</summary>
    /// <param name="i">Offset to inspect.</param>
    /// <param name="marker">Marker character, either dash or dot.</param>
    /// <returns>Whether the requested marker is present.</returns>
    private readonly bool IsDocumentMarkerAt(
        int i,
        char marker)
    {
        bool result9 = i + 2 < length &&
        text[i] == marker && text[i + 1] == marker && text[i + 2] == marker &&
        IsBlankAt(i + 3) &&
        (i == 0 || YamlChars.IsBreak(text[i - 1]) || (i == 1 && text[0] == '\uFEFF'));
        return result9;
    }

    /// <summary>Checks for whitespace, a line break, or end of input.</summary>
    /// <param name="i">Offset to inspect.</param>
    /// <returns>Whether the position is blank or beyond the input.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly bool IsBlankAt(int i)
    {
        bool result10 = i >= length || text[i] is ' ' or '\t' or '\n' or '\r';
        return result10;
    }

    /// <summary>Checks for blank input or a flow delimiter.</summary>
    /// <param name="i">Offset to inspect.</param>
    /// <returns>Whether the position is blank or a flow delimiter.</returns>
    private readonly bool IsBlankOrFlowAt(int i)
    {
        bool result11 = IsBlankAt(i) || YamlChars.IsFlowIndicator(text[i]);
        return result11;
    }

    /// <summary>Advances over a line break, treating CRLF as one break.</summary>
    /// <param name="i">Offset of the line break.</param>
    /// <returns>Offset immediately after the break.</returns>
    private readonly int ConsumeBreak(int i)
    {
        int result12 = text[i] == '\r' && i + 1 < length && text[i + 1] == '\n' ? i + 2 : i + 1;
        return result12;
    }

    /// <summary>Rethrows a YAML error with the current source location.</summary>
    /// <param name="inner">Original error whose message and inner exception are retained.</param>
    [DoesNotReturn]
    public readonly void ThrowWithLocation(YamlException inner)
    {
        var (line, column) = GetLocation();
        throw new YamlException(
            inner.Message,
            line,
            column,
            inner.InnerException);
    }

    /// <summary>Throws a YAML error at the current source location.</summary>
    /// <param name="message">Description of the parsing error.</param>
    [DoesNotReturn]
    private readonly void Error(string message)
    {
        var (line, column) = GetLocation();
        throw new YamlException(
            message,
            line,
            column);
    }

    /// <summary>Calculates the one-based line and column at the current position.</summary>
    /// <returns>The source line and column.</returns>
    private readonly (int Line, int Column) GetLocation()
    {
        var end = Math.Min(
            position,
            length);
        var line = 1;
        for (var i = 0; i < end; i++)
        {
            // Count CRLF once while treating lone CR and LF as individual line breaks.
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

        var location = (line, end - start + 1);
        return location;
    }
}
