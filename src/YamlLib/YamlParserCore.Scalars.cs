using System.Globalization;

namespace YamlLib;

/// <summary>Contains parser operations for a portion of the YAML grammar.</summary>
internal partial struct YamlParserCore<THandler>
    where THandler : IYamlEventHandler
{
    /// <summary>Parses a single-quoted scalar, unescaping doubled quotes and folding lines.</summary>
    /// <param name="properties">Scalar anchor and tag.</param>
    private void ParseSingleQuoted(Properties properties)
    {
        position++;
        var start = position;
        var relative = text.AsSpan(start).IndexOfAny(YamlChars.SingleQuotedStops);
        // Emit the common no-escape form directly without using the pooled buffer.
        if (relative >= 0 && text[start + relative] == '\'' &&
            (start + relative + 1 >= length || text[start + relative + 1] != '\''))
        {
            position = start + relative + 1;
            Handler.OnScalar(
                text.AsSpan(
                    start,
                    relative),
                YamlScalarStyle.SingleQuoted,
                Anchor(properties),
                Tag(properties));
            return;
        }

        bufferLength = 0;
        var i = start;
        var segment = start;
        while (true)
        {
            // End-of-input before the closing quote is an unterminated scalar.
            if (i >= length)
            {
                position = i;
                Error("Unterminated single-quoted scalar.");
            }

            var c = text[i];
            // Single quotes escape themselves by doubling, while a lone quote closes the scalar.
            if (c == '\'')
            {
                Append(text.AsSpan(
                        segment,
                        i - segment));
                // Consume a doubled pair as content rather than ending the scalar.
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

            // Fold physical line breaks and trim trailing horizontal whitespace.
            if (YamlChars.IsBreak(c))
            {
                AppendTrimmed(
                    segment,
                    i);
                i = FoldQuotedLines(i);
                segment = i;
                continue;
            }

            i++;
        }

        Handler.OnScalar(
            buffer.AsSpan(
                0,
                bufferLength),
            YamlScalarStyle.SingleQuoted,
            Anchor(properties),
            Tag(properties));
    }

    /// <summary>Parses a double-quoted scalar, decoding escapes and folding lines.</summary>
    /// <param name="properties">Scalar anchor and tag.</param>
    private void ParseDoubleQuoted(Properties properties)
    {
        position++;
        var start = position;
        var relative = text.AsSpan(start).IndexOfAny(YamlChars.DoubleQuotedStops);
        // Straight-through content needs no decoding buffer.
        if (relative >= 0 && text[start + relative] == '"')
        {
            position = start + relative + 1;
            Handler.OnScalar(
                text.AsSpan(
                    start,
                    relative),
                YamlScalarStyle.DoubleQuoted,
                Anchor(properties),
                Tag(properties));
            return;
        }

        bufferLength = 0;
        var i = start;
        var segment = start;
        while (true)
        {
            relative = text.AsSpan(i).IndexOfAny(YamlChars.DoubleQuotedStops);
            // The stop search found no closing quote or escape before input ended.
            if (relative < 0)
            {
                position = length;
                Error("Unterminated double-quoted scalar.");
            }

            i += relative;
            var c = text[i];
            // A closing quote ends the scalar after appending its final raw segment.
            if (c == '"')
            {
                Append(text.AsSpan(
                        segment,
                        i - segment));
                position = i + 1;
                break;
            }

            // Decode escape sequences only after preserving the preceding raw text.
            if (c == '\\')
            {
                Append(text.AsSpan(
                        segment,
                        i - segment));
                i = ParseEscape(i + 1);
                segment = i;
                continue;
            }

            AppendTrimmed(
                segment,
                i);
            i = FoldQuotedLines(i);
            segment = i;
        }

        Handler.OnScalar(
            buffer.AsSpan(
                0,
                bufferLength),
            YamlScalarStyle.DoubleQuoted,
            Anchor(properties),
            Tag(properties));
    }

    /// <summary>Decodes a double-quoted escape or escaped line break into the scalar buffer.</summary>
    /// <param name="i">Offset of the character following the backslash.</param>
    /// <returns>Offset immediately after the escape.</returns>
    private int ParseEscape(int i)
    {
        // A trailing backslash has no character to decode.
        if (i >= length)
        {
            position = i;
            Error("Unterminated escape sequence.");
        }

        var c = text[i];
        char escaped;
        switch (c)
        {
            case '0':
                escaped = '\0';
                break;
            case 'a':
                escaped = '\a';
                break;
            case 'b':
                escaped = '\b';
                break;
            case 't':
            case '\t':
                escaped = '\t';
                break;
            case 'n':
                escaped = '\n';
                break;
            case 'v':
                escaped = '\v';
                break;
            case 'f':
                escaped = '\f';
                break;
            case 'r':
                escaped = '\r';
                break;
            case 'e':
                escaped = '\x1B';
                break;
            case ' ':
                escaped = ' ';
                break;
            case '"':
                escaped = '"';
                break;
            case '/':
                escaped = '/';
                break;
            case '\\':
                escaped = '\\';
                break;
            case 'N':
                escaped = '\u0085';
                break;
            case '_':
                escaped = '\u00A0';
                break;
            case 'L':
                escaped = '\u2028';
                break;
            case 'P':
                escaped = '\u2029';
                break;
            case 'x':
                var hexEnd = ParseHexEscape(
                i + 1,
                2);
                return hexEnd;
            case 'u':
                var unicodeEnd = ParseHexEscape(
                i + 1,
                4);
                return unicodeEnd;
            case 'U':
                var unicodeScalarEnd = ParseHexEscape(
                i + 1,
                8);
                return unicodeScalarEnd;
            case '\r':
            case '\n':
                // Escaped line breaks fold to whitespace unless further blank lines intervene.
                i = ConsumeBreak(i);
                lineStart = i;
                while (true)
                {
                    while (i < length && text[i] is ' ' or '\t')
                    {
                        i++;
                    }

                    // Preserve extra escaped blank lines while continuing indentation scanning.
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
                // Reject unknown escapes instead of silently changing their text.
                position = i;
                Error($"Invalid escape sequence '\\{c}'.");
                return i;
        }

        Append(escaped);
        var nextPosition = i + 1;
        return nextPosition;
    }

    /// <summary>Decodes a hexadecimal Unicode scalar escape into UTF-16.</summary>
    /// <param name="i">Offset of the first hexadecimal digit.</param>
    /// <param name="digits">Required number of hexadecimal digits.</param>
    /// <returns>Offset immediately after the digits.</returns>
    private int ParseHexEscape(
        int i,
        int digits)
    {
        uint value = 0;
        // Parse only after confirming the entire fixed-width escape is present.
        if (i + digits > length ||
#if NETSTANDARD2_0
            !uint.TryParse(
            text.Substring(
                i,
                digits),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out value))
#else
            !uint.TryParse(
            text.AsSpan(
                i,
                digits),
            NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture,
            out value))
#endif
        {
            position = i;
            Error("Invalid hexadecimal escape sequence.");
        }

        // UTF-16 surrogate code points are not Unicode scalar values.
        if (value > 0x10FFFF || value is >= 0xD800 and <= 0xDFFF)
        {
            position = i;
            Error("Escape sequence is not a valid Unicode scalar value.");
        }

        Span<char> chars = stackalloc char[2];
        // BMP values occupy one UTF-16 code unit; larger scalars require a surrogate pair.
        if (value <= 0xFFFF)
        {
            chars[0] = (char)value;
            Append(chars[..1]);
        }
        // Encode supplementary Unicode values as a valid UTF-16 surrogate pair.
        else
        {
            value -= 0x10000;
            chars[0] = (char)(0xD800 + (value >> 10));
            chars[1] = (char)(0xDC00 + (value & 0x3FF));
            Append(chars);
        }
        var end = i + digits;
        return end;
    }

    /// <summary>Folds quoted scalar continuation lines and validates their indentation.</summary>
    /// <param name="i">Offset of the first line break.</param>
    /// <returns>Offset of the next scalar content.</returns>
    private int FoldQuotedLines(int i)
    {
        var breaks = 0;
        while (true)
        {
            i = ConsumeBreak(i);
            lineStart = i;
            // A document boundary cannot be part of a quoted scalar continuation.
            if (IsDocumentMarkerAt(
                i,
                '-') || IsDocumentMarkerAt(
                i,
                '.'))
            {
                position = i;
                Error("Document markers are not allowed inside quoted scalars.");
            }

            while (i < length && text[i] == ' ')
            {
                i++;
            }

            // Nonblank continuation content must be indented beyond its parent node.
            if (i < length && i - lineStart <= minIndent && !YamlChars.IsBreak(text[i]))
            {
                position = i;
                Error("Continuation lines of a quoted scalar must be indented.");
            }

            while (i < length && text[i] is ' ' or '\t')
            {
                i++;
            }

            // Continue counting blank lines so folding can preserve their multiplicity.
            if (i < length && YamlChars.IsBreak(text[i]))
            {
                breaks++;
                continue;
            }

            break;
        }

        // One break folds to a space; additional breaks remain explicit newlines.
        if (breaks == 0)
        {
            Append(' ');
        }
        // Preserve additional blank lines instead of folding them to one space.
        else
        {
            AppendRepeat(
                '\n',
                breaks);
        }

        return i;
    }

    /// <summary>Parses literal or folded block scalar content, including indentation and chomping indicators.</summary>
    /// <param name="parentIndent">Indentation of the enclosing node.</param>
    /// <param name="properties">Scalar anchor and tag.</param>
    private void ParseBlockScalar(
        int parentIndent,
        Properties properties)
    {
        var literal = text[position] == '|';
        position++;
        var chomp = 0;
        var explicitIndent = 0;
        for (var n = 0; n < 2 && position < length; n++)
        {
            var c = text[position];
            // Chomping and indentation indicators may each appear once in either order.
            if (c is '+' or '-' && chomp == 0)
            {
                chomp = c == '+' ? 1 : -1;
            }
            else if (c is >= '1' and <= '9' && explicitIndent == 0)
            {
                // Keep the first explicit indentation indicator; a repeated digit is validated later.
                explicitIndent = c - '0';
            }
            // Any other header character ends indicator scanning and is validated below.
            else
            {
                break;
            }

            position++;
        }

        // Require a separator after the optional header indicators.
        if (!IsBlankAt(position))
        {
            Error("Invalid block scalar header.");
        }

        ExpectLineEnd();
        // Consume the header line break when content follows it.
        if (position < length)
        {
            position = ConsumeBreak(position);
            lineStart = position;
        }

        var contentIndent = explicitIndent == 0 ? -1 : Math.Max(
            parentIndent,
            0) + explicitIndent;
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
            // A column-zero document marker belongs to the outer stream parser.
            if (spaces == 0 && (IsDocumentMarkerAt(
                start,
                '-') || IsDocumentMarkerAt(
                start,
                '.')))
            {
                break;
            }

            var lineEnds = i >= length || YamlChars.IsBreak(text[i]);
            // Blank or under-indented lines are pending breaks, not scalar content.
            if (lineEnds && (contentIndent < 0 || spaces <= contentIndent))
            {
                // At EOF, preserve a final whitespace-only line for chomping decisions.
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

                // Infer indentation from content while remembering leading empty-line depth.
                if (contentIndent < 0 && spaces > maxEmptyIndent)
                {
                    maxEmptyIndent = spaces;
                }

                pendingBreaks++;
                lineStart = ConsumeBreak(i);
                position = lineStart;
                continue;
            }

            // Infer content indentation from the first nonblank line when unspecified.
            if (contentIndent < 0)
            {
                // Content cannot start at or above the enclosing node's indentation.
                if (spaces <= parentIndent)
                {
                    // A tab cannot stand in for indentation spaces.
                    if (text[i] == '\t')
                    {
                        position = i;
                        Error("Tabs are not allowed for indentation.");
                    }

                    break;
                }

                // Leading blank lines may not be deeper than the first content line.
                if (spaces < maxEmptyIndent)
                {
                    Error("Leading empty lines of a block scalar are more indented than its content.");
                }

                contentIndent = spaces;
            }

            // A dedented line terminates the block scalar for its parent parser.
            if (spaces < contentIndent)
            {
                break;
            }

            var contentStart = start + contentIndent;
            var relative = text.AsSpan(contentStart).IndexOfAny(YamlChars.LineBreaks);
            var end = relative < 0 ? length : contentStart + relative;
            var line = text.AsSpan(
                contentStart,
                end - contentStart);
            var moreIndented = line.Length > 0 && line[0] is ' ' or '\t';

            // The first content line receives only the pending leading line breaks.
            if (!hasContent)
            {
                AppendRepeat(
                    '\n',
                    pendingBreaks);
            }
            else if (literal || previousMoreIndented || moreIndented)
            {
                // Preserve line breaks for literal scalars and more-indented content.
                AppendRepeat(
                    '\n',
                    pendingBreaks + 1);
            }
            else if (pendingBreaks == 0)
            {
                // Fold one break between ordinary adjacent lines into YAML's separating space.
                Append(' ');
            }
            // Blank lines between ordinary lines remain newline characters.
            else
            {
                AppendRepeat(
                    '\n',
                    pendingBreaks);
            }

            Append(line);
            hasContent = true;
            previousMoreIndented = moreIndented;
            pendingBreaks = 0;
            // End-of-input after content records a final line break for chomping.
            if (end >= length)
            {
                position = length;
                lastLineBroken = true;
                break;
            }

            lineStart = ConsumeBreak(end);
            position = lineStart;
            lastLineBroken = true;
        }

        // Clip/default chomping retains one final break only when content ended on a break.
        if (chomp >= 0 && hasContent && lastLineBroken)
        {
            Append('\n');
        }

        // Keep all trailing blank breaks only for the explicit keep indicator.
        if (chomp > 0)
        {
            AppendRepeat(
                '\n',
                pendingBreaks);
        }

        Handler.OnScalar(
            buffer.AsSpan(
                0,
                bufferLength),
            literal ? YamlScalarStyle.Literal : YamlScalarStyle.Folded,
            Anchor(properties),
            Tag(properties));
    }

    /// <summary>Parses and emits an alias reference.</summary>
    private void ParseAlias()
    {
        position++;
        var start = position;
        ScanName();
        // An alias requires a name; a bare '*' cannot be resolved.
        if (position == start)
        {
            Error("Expected an alias name.");
        }

        Handler.OnAlias(text.AsSpan(
                start,
                position - start));
    }

    /// <summary>Parses anchor and tag properties, resolving tag handles where necessary.</summary>
    /// <param name="flow">Whether flow delimiters may follow the properties.</param>
    /// <returns>Offsets and lengths describing the properties.</returns>
    private Properties ParseProperties(bool flow)
    {
        Properties properties = default;
        while (position < length)
        {
            var c = text[position];
            // Anchors and tags have separate duplicate rules and parsing paths.
            if (c == '&')
            {
                // Reject a second anchor instead of silently replacing the first.
                if (properties.AnchorLength != 0)
                {
                    Error("A node can only have one anchor.");
                }

                position++;
                var start = position;
                ScanName();
                // Empty anchor names cannot identify later aliases.
                if (position == start)
                {
                    Error("Expected an anchor name.");
                }

                properties.AnchorStart = start;
                properties.AnchorLength = position - start;
            }
            // Tags use handle resolution and may contain verbatim syntax.
            else if (c == '!')
            {
                // Reject a second tag rather than changing the node's declared type.
                if (properties.TagLength != 0)
                {
                    Error("A node can only have one tag.");
                }

                var start = position;
                // Verbatim tags end at '>'; shorthand tags use the name scanner instead.
                if (position + 1 < length && text[position + 1] == '<')
                {
                    var close = text.AsSpan(position).IndexOfAny(
                        '>',
                        '\n',
                        '\r');
                    // Require a closing bracket before accepting a verbatim tag.
                    if (close < 0 || text[position + close] != '>')
                    {
                        Error("Unterminated verbatim tag.");
                    }

                    position += close + 1;
                }
                // Scan shorthand handles and suffixes up to YAML separation.
                else
                {
                    position++;
                    ScanName();
                }

                properties.TagStart = start;
                properties.TagLength = position - start;
                // Resolve only tags that use a handle or include a suffix needing expansion.
                if (tagHandles is { Count: > 0 } || properties.TagLength > 2)
                {
                    ResolveTagHandle(ref properties);
                }
            }
            // A non-property character ends the property sequence without consumption.
            else
            {
                break;
            }

            // Properties must be separated from their node except at flow delimiters.
            if (!IsBlankAt(position) && !(flow && YamlChars.IsFlowIndicator(text[position])))
            {
                Error("Expected whitespace after a node property.");
            }

            // Flow comments and line breaks are skipped with flow indentation rules.
            if (flow)
            {
                SkipToContent();
            }
            // Block property sequences skip only inline whitespace before node parsing.
            else
            {
                SkipInlineSpace();
            }
        }

        return properties;
    }

    /// <summary>Advances past an anchor, alias, or shorthand tag name.</summary>
    private void ScanName()
    {
        while (position < length && !IsBlankAt(position) && !YamlChars.IsFlowIndicator(text[position]))
        {
            position++;
        }
    }
}
