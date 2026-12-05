namespace YamlLib;

/// <summary>Contains parser operations for a portion of the YAML grammar.</summary>
internal partial struct YamlParserCore<THandler>
    where THandler : IYamlEventHandler
{
    /// <summary>Parses a flow sequence or mapping while enforcing the nesting limit.</summary>
    /// <param name="properties">Collection anchor and tag.</param>
    private void ParseFlowCollection(Properties properties)
    {
        depth++;
        // Bound flow nesting before entering another collection parser.
        if (depth > maxDepth)
        {
            Error($"Maximum nesting depth of {maxDepth} exceeded.");
        }

        // The opening delimiter selects the collection event shape.
        if (text[position] == '[')
        {
            ParseFlowSequence(properties);
        }
        // A non-sequence opener at this dispatch point is a flow mapping.
        else
        {
            ParseFlowMapping(properties);
        }

        depth--;
    }

    /// <summary>Parses comma-separated flow sequence items, including implicit pairs.</summary>
    /// <param name="properties">Sequence anchor and tag.</param>
    private void ParseFlowSequence(Properties properties)
    {
        Handler.OnSequenceStart(
            Anchor(properties),
            Tag(properties),
            isFlow: true);
        position++;
        while (true)
        {
            SkipFlowSpace();
            // End-of-input before the closing delimiter is a malformed collection.
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            // Consume the closing delimiter only after all sequence items are complete.
            if (text[position] == ']')
            {
                position++;
                break;
            }

            // Leading and repeated commas do not represent omitted sequence items.
            if (text[position] == ',')
            {
                Error("Unexpected ',' in a flow sequence.");
            }

            // Explicit flow pairs use '?' while ordinary pairs can be detected by lookahead.
            if (text[position] == '?' && IsBlankOrFlowAt(position + 1))
            {
                position++;
                SkipFlowSpace();
                ParseFlowPair();
            }
            else if (IsFlowPairAhead())
            {
                // Defer plain nodes until lookahead confirms a key/value separator.
                ParseFlowPair();
            }
            // Items without a pair separator are ordinary flow nodes.
            else
            {
                ParseFlowNode();
            }

            SkipFlowSpace();
            // Whitespace and comments do not make a missing closing bracket valid.
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            // Commas delimit subsequent items; a trailing comma is accepted by the next loop check.
            if (text[position] == ',')
            {
                position++;
                continue;
            }

            // Close the sequence after its final node.
            if (text[position] == ']')
            {
                position++;
                break;
            }

            Error("Expected ',' or ']' in a flow sequence.");
        }

        Handler.OnSequenceEnd();
    }

    /// <summary>Emits a one-entry mapping for a flow-sequence key/value pair.</summary>
    private void ParseFlowPair()
    {
        Handler.OnMappingStart(
            default,
            default,
            isFlow: true);
        // A colon at the pair start denotes an omitted key.
        if (position < length && text[position] == ':' && IsBlankOrFlowAt(position + 1))
        {
            EmitEmpty(default);
        }
        // Otherwise the pair begins with a concrete key node.
        else
        {
            ParseFlowNode();
        }

        SkipFlowSpace();
        // Only a colon introduces a value; otherwise the pair's value is empty.
        if (position < length && text[position] == ':')
        {
            position++;
            SkipFlowSpace();
            // The mapping value cannot be read after end-of-input.
            if (position >= length)
            {
                Error("Unterminated flow sequence.");
            }

            // A delimiter immediately after ':' represents an omitted value.
            if (text[position] is ',' or ']')
            {
                EmitEmpty(default);
            }
            // A non-delimiter starts the concrete mapping value.
            else
            {
                ParseFlowNode();
            }
        }
        // A pair without a colon has an empty value by the flow-pair grammar.
        else
        {
            EmitEmpty(default);
        }

        Handler.OnMappingEnd();
    }

    /// <summary>Parses a flow mapping and supplies empty keys or values when omitted.</summary>
    /// <param name="properties">Mapping anchor and tag.</param>
    private void ParseFlowMapping(Properties properties)
    {
        Handler.OnMappingStart(
            Anchor(properties),
            Tag(properties),
            isFlow: true);
        position++;
        while (true)
        {
            SkipFlowSpace();
            // Require a close brace rather than silently accepting a truncated mapping.
            if (position >= length)
            {
                Error("Unterminated flow mapping.");
            }

            // Consume the mapping terminator once no further pair is pending.
            if (text[position] == '}')
            {
                position++;
                break;
            }

            // Consume the optional explicit-key marker before parsing that key.
            if (text[position] == '?' && IsBlankOrFlowAt(position + 1))
            {
                position++;
                SkipFlowSpace();
                // An explicit key marker without following content is incomplete.
                if (position >= length)
                {
                    Error("Unterminated flow mapping.");
                }
            }
            else if (text[position] == ',')
            {
                // Reject an empty entry because commas cannot represent omitted mapping pairs.
                Error("Unexpected ',' in a flow mapping.");
            }

            // A separator or closing delimiter at this position represents an empty key.
            if ((text[position] == ':' && IsBlankOrFlowAt(position + 1)) || text[position] is ',' or '}')
            {
                EmitEmpty(default);
            }
            // Non-delimiters begin the mapping key node.
            else
            {
                ParseFlowNode();
            }

            SkipFlowSpace();
            // Parse a value only when a colon separates it from the key.
            if (position < length && text[position] == ':')
            {
                position++;
                SkipFlowSpace();
                // A colon without a following value or delimiter is truncated input.
                if (position >= length)
                {
                    Error("Unterminated flow mapping.");
                }

                // A mapping delimiter immediately after ':' denotes an empty value.
                if (text[position] is ',' or '}')
                {
                    EmitEmpty(default);
                }
                // Parse the concrete value when the next character begins a node.
                else
                {
                    ParseFlowNode();
                }

                SkipFlowSpace();
            }
            // Missing ':' is represented by an empty value for this flow mapping entry.
            else
            {
                EmitEmpty(default);
            }

            // End-of-input cannot terminate a flow mapping without its closing brace.
            if (position >= length)
            {
                Error("Unterminated flow mapping.");
            }

            // Commas separate pairs and permit a trailing comma.
            if (text[position] == ',')
            {
                position++;
                continue;
            }

            // Close the mapping after its final pair.
            if (text[position] == '}')
            {
                position++;
                break;
            }

            Error("Expected ',' or '}' in a flow mapping.");
        }

        Handler.OnMappingEnd();
    }

    /// <summary>Parses a node within a flow collection, including its properties.</summary>
    private void ParseFlowNode()
    {
        Properties properties = default;
        // Parse properties before interpreting the node's leading character.
        if (text[position] is '&' or '!')
        {
            properties = ParseProperties(flow: true);
        }

        // Properties alone cannot form a flow node.
        if (position >= length)
        {
            Error("Unexpected end of input in a flow collection.");
        }

        var c = text[position];
        switch (c)
        {
            case '*':
                // YAML aliases cannot have their own anchor or tag properties.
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
                // Delimiters can stand for an omitted flow key or value.
                EmitEmpty(properties);
                break;
            case ':' when properties.HasAny && IsBlankOrFlowAt(position + 1):
                // A property-only node before ':' is an empty key.
                EmitEmpty(properties);
                break;
            case '|':
            case '>':
                // Block scalars consume physical lines and are not legal in flow context.
                Error("Block scalars are not allowed inside flow collections.");
                break;
            case '@':
            case '`':
                // These indicators are reserved and never begin a YAML node.
                Error($"Unexpected character '{c}'.");
                break;
            default:
                // Leading separators are ambiguous in flow context unless followed by content.
                if (c is '-' or ':' or '?' && IsBlankOrFlowAt(position + 1))
                {
                    Error($"Unexpected '{c}' inside a flow collection.");
                }

                ParsePlain(
                properties,
                -1,
                flow: true,
                isKey: false);
                break;
        }
    }

    /// <summary>Parses a plain scalar, folding eligible continuation lines.</summary>
    /// <param name="properties">Scalar anchor and tag.</param>
    /// <param name="parentIndent">Parent indentation governing block continuation.</param>
    /// <param name="flow">Whether the scalar occurs in a flow collection.</param>
    /// <param name="isKey">Whether the scalar is an implicit key restricted to one line.</param>
    private void ParsePlain(
        Properties properties,
        int parentIndent,
        bool flow,
        bool isKey)
    {
        // A comment marker inside a plain scalar requires preceding separation.
        if (text[position] == '#')
        {
            Error("A comment must be separated from other tokens by whitespace.");
        }

        var start = position;
        var end = ScanPlainSegment(flow);
        var multiline = false;
        // Only values may fold across lines; implicit keys remain single-line.
        if (!isKey)
        {
            while (true)
            {
                var i = position;
                while (i < length && text[i] is ' ' or '\t')
                {
                    i++;
                }

                // Folding begins only when horizontal whitespace leads directly to a line break.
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

                    // Count blank continuation lines so their fold amount is preserved.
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

                // Document boundaries terminate the scalar instead of becoming its text.
                if (i >= length || IsDocumentMarkerAt(
                    nextLineStart,
                    '-') || IsDocumentMarkerAt(
                    nextLineStart,
                    '.'))
                {
                    break;
                }

                var c = text[i];
                // A comment begins after the scalar's line break, not inside its value.
                if (c == '#')
                {
                    break;
                }

                // Flow delimiters terminate flow scalars but not block scalars.
                if (flow)
                {
                    // Preserve the delimiter for the enclosing collection parser.
                    if (YamlChars.IsFlowIndicator(c))
                    {
                        break;
                    }
                }
                else if (spacesEnd - nextLineStart <= parentIndent)
                {
                    // Stop continuation when the next line is not nested beneath this node.
                    break;
                }

                // A separated colon belongs to the enclosing mapping grammar.
                if (c == ':' && IsBlankOrFlowAt(i + 1))
                {
                    break;
                }

                // Initialize the pooled buffer only when the scalar actually crosses a line.
                if (!multiline)
                {
                    bufferLength = 0;
                    Append(text.AsSpan(
                            start,
                            end - start));
                    multiline = true;
                }

                // A single line break folds to a space under YAML plain-scalar rules.
                if (breaks == 0)
                {
                    Append(' ');
                }
                // Multiple line breaks preserve blank lines as newlines.
                else
                {
                    AppendRepeat(
                        '\n',
                        breaks);
                }

                lineStart = nextLineStart;
                position = i;
                end = ScanPlainSegment(flow);
                Append(text.AsSpan(
                        i,
                        end - i));
            }
        }

        Handler.OnScalar(
            multiline ? buffer.AsSpan(
                0,
                bufferLength) : text.AsSpan(
                start,
                end - start),
            YamlScalarStyle.Plain,
            Anchor(properties),
            Tag(properties));
    }

    /// <summary>Scans one plain scalar line up to a separator, comment, or flow delimiter.</summary>
    /// <param name="flow">Whether flow delimiters terminate the segment.</param>
    /// <returns>The end offset after trimming trailing whitespace.</returns>
    private int ScanPlainSegment(bool flow)
    {
        var start = position;
        var i = position;
        var stops = flow ? YamlChars.FlowPlainStops : YamlChars.BlockPlainStops;
        while (true)
        {
            var relative = text.AsSpan(i).IndexOfAny(stops);
            // No stop character means the scalar extends to the end of input.
            if (relative < 0)
            {
                i = length;
                break;
            }

            i += relative;
            var c = text[i];
            // A colon is structural only when followed by whitespace or a flow delimiter.
            if (c == ':')
            {
                // Preserve unseparated colons as part of plain text.
                if (IsBlankAt(i + 1) || (flow && i + 1 < length && YamlChars.IsFlowIndicator(text[i + 1])))
                {
                    break;
                }

                i++;
                continue;
            }

            // Hash begins a comment only when separated from preceding scalar content.
            if (c == '#')
            {
                // An embedded hash remains scalar text.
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
}
