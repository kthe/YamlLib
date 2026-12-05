using System.Buffers;

namespace YamlLib;

/// <summary>Identifies a recorded parser event.</summary>
internal enum YamlTokenKind : byte
{
    /// <summary>A document has started.</summary>
    DocumentStart,
    /// <summary>A mapping has started.</summary>
    MappingStart,
    /// <summary>A mapping has ended.</summary>
    MappingEnd,
    /// <summary>A sequence has started.</summary>
    SequenceStart,
    /// <summary>A sequence has ended.</summary>
    SequenceEnd,
    /// <summary>A scalar value.</summary>
    Scalar,
    /// <summary>An alias reference.</summary>
    Alias,
}

/// <summary>Stores an event and offsets to its associated scalar, anchor, and tag text.</summary>
internal struct YamlToken
{
    /// <summary>Kind of the recorded event.</summary>
    public YamlTokenKind Kind;
    /// <summary>Scalar style when the event is a scalar.</summary>
    public YamlScalarStyle Style;

    // Non-negative offsets point into the source text, negative ones (~offset) into the side buffer.
    /// <summary>Encoded offset of the value text.</summary>
    public int ValueStart;
    /// <summary>Length of the value text.</summary>
    public int ValueLength;
    /// <summary>Encoded offset of the anchor text.</summary>
    public int AnchorStart;
    /// <summary>Length of the anchor text.</summary>
    public int AnchorLength;
    /// <summary>Encoded offset of the tag text.</summary>
    public int TagStart;
    /// <summary>Length of the tag text.</summary>
    public int TagLength;
}

/// <summary>
/// Records parser events into a flat token array so typed deserialization can use simple recursive descent.
/// Slices of the source text are referenced, not copied; only unescaped/folded scalars are copied.
/// </summary>
/// <remarks>Creates a recorder backed by the supplied source text.</remarks>
/// <param name="source">Original YAML text whose slices may be referenced.</param>
/// <param name="maxAliasCount">Maximum number of alias events accepted.</param>
internal struct YamlTokenRecorder(
    string source,
    int maxAliasCount = YamlParser.DefaultMaxAliasCount) : IYamlEventHandler
{
    private readonly string source = source;
    private readonly int maxAliasCount = maxAliasCount;
    private YamlToken[] tokens = ArrayPool<YamlToken>.Shared.Rent(Math.Min(
            Math.Max(
                source.Length / 8,
                16),
            4096));
    private int count;
    private char[] chars = [];
    private int charCount;
    private int aliasCount;

    /// <summary>Gets the number of recorded tokens.</summary>
    public readonly int Count
    {
        get
        {
            return count;
        }
    }

    /// <summary>Gets the number of documents encountered.</summary>
    public int DocumentCount
    {
        get; private set;
    }

    /// <summary>Gets the rented token array; only the first <see cref="Count"/> elements are valid.</summary>
    public readonly YamlToken[] Tokens
    {
        get
        {
            return tokens;
        }
    }

    /// <summary>Gets the value text associated with a token.</summary>
    /// <param name="token">Token whose value is requested.</param>
    /// <returns>A span into the source or recorder buffer.</returns>
    public readonly ReadOnlySpan<char> Value(in YamlToken token)
    {
        ReadOnlySpan<char> result = Slice(
            token.ValueStart,
            token.ValueLength);
        return result;
    }

    /// <summary>Gets the anchor text associated with a token.</summary>
    /// <param name="token">Token whose anchor is requested.</param>
    /// <returns>A span into the source or recorder buffer.</returns>
    public readonly ReadOnlySpan<char> Anchor(in YamlToken token)
    {
        ReadOnlySpan<char> result1 = Slice(
            token.AnchorStart,
            token.AnchorLength);
        return result1;
    }

    /// <summary>Gets the tag text associated with a token.</summary>
    /// <param name="token">Token whose tag is requested.</param>
    /// <returns>A span into the source or recorder buffer.</returns>
    public readonly ReadOnlySpan<char> Tag(in YamlToken token)
    {
        ReadOnlySpan<char> result2 = Slice(
            token.TagStart,
            token.TagLength);
        return result2;
    }

    /// <summary>Returns the rented token and character buffers.</summary>
    public void Release()
    {
        // Empty arrays mark buffers that were never rented or have already been returned.
        if (tokens.Length != 0)
        {
            ArrayPool<YamlToken>.Shared.Return(tokens);
            tokens = [];
        }

        // Unescaped scalar text may contain sensitive document data and must be cleared on return.
        if (chars.Length != 0)
        {
            ArrayPool<char>.Shared.Return(
                chars,
                clearArray: true);
            chars = [];
        }
    }

    /// <inheritdoc/>
    public void OnDocumentStart()
    {
        DocumentCount++;
        Add(
            YamlTokenKind.DocumentStart,
            default,
            default,
            default,
            default);
    }

    /// <inheritdoc/>
    public readonly void OnDocumentEnd()
    {
    }

    /// <inheritdoc/>
    public void OnMappingStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow)
    {
        Add(
            YamlTokenKind.MappingStart,
            default,
            default,
            anchor,
            tag);
    }

    /// <inheritdoc/>
    public void OnMappingEnd()
    {
        Add(
            YamlTokenKind.MappingEnd,
            default,
            default,
            default,
            default);
    }

    /// <inheritdoc/>
    public void OnSequenceStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow)
    {
        Add(
            YamlTokenKind.SequenceStart,
            default,
            default,
            anchor,
            tag);
    }

    /// <inheritdoc/>
    public void OnSequenceEnd()
    {
        Add(
            YamlTokenKind.SequenceEnd,
            default,
            default,
            default,
            default);
    }

    /// <inheritdoc/>
    public void OnScalar(
        ReadOnlySpan<char> value,
        YamlScalarStyle style,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        Add(
            YamlTokenKind.Scalar,
            style,
            value,
            anchor,
            tag);
    }

    /// <inheritdoc/>
    public void OnAlias(ReadOnlySpan<char> name)
    {
        aliasCount++;

        // Reject alias-heavy input before recording another event or resolving its target.
        if (aliasCount > maxAliasCount)
        {
            throw new YamlException($"The input exceeds the maximum alias count of {maxAliasCount}.");
        }

        Add(
            YamlTokenKind.Alias,
            default,
            name,
            default,
            default);
    }

    /// <summary>Retrieves a slice from the source or the side buffer using its encoded offset.</summary>
    /// <param name="start">Source offset, or bitwise-complemented side-buffer offset.</param>
    /// <param name="length">Number of characters in the slice.</param>
    /// <returns>The requested text span.</returns>
    private readonly ReadOnlySpan<char> Slice(
        int start,
        int length)
    {
        ReadOnlySpan<char> result3 = start >= 0 ? source.AsSpan(
            start,
            length) : chars.AsSpan(
            ~start,
            length);
        return result3;
    }

    /// <summary>Appends an event token and stores references to its text.</summary>
    /// <param name="kind">Event kind.</param>
    /// <param name="style">Scalar style, when applicable.</param>
    /// <param name="value">Scalar or alias text.</param>
    /// <param name="anchor">Anchor text.</param>
    /// <param name="tag">Tag text.</param>
    private void Add(
        YamlTokenKind kind,
        YamlScalarStyle style,
        ReadOnlySpan<char> value,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        // Tokens must remain contiguous because the object reader traverses them by index.
        if (count == tokens.Length)
        {
            var next = ArrayPool<YamlToken>.Shared.Rent(tokens.Length * 2);
            tokens.AsSpan(
                0,
                count).CopyTo(next);
            ArrayPool<YamlToken>.Shared.Return(tokens);
            tokens = next;
        }

        ref var token = ref tokens[count];
        count++;
        token.Kind = kind;
        token.Style = style;
        token.ValueStart = Store(value);
        token.ValueLength = value.Length;
        token.AnchorStart = Store(anchor);
        token.AnchorLength = anchor.Length;
        token.TagStart = Store(tag);
        token.TagLength = tag.Length;
    }

    /// <summary>References source text directly or copies transformed text into the side buffer.</summary>
    /// <param name="value">Text to store.</param>
    /// <returns>Its source offset or bitwise-complemented side-buffer offset.</returns>
    private int Store(ReadOnlySpan<char> value)
    {
        // Empty text needs no buffer allocation and has a canonical zero offset.
        if (value.IsEmpty)
        {
            return 0;
        }

        // Reference original input directly; only transformed text needs an owned copy.
        if (source.AsSpan().Overlaps(
            value,
            out var offset))
        {
            return offset;
        }

        // Grow the side buffer before copying a folded or unescaped scalar into it.
        if (charCount + value.Length > chars.Length)
        {
            var next = ArrayPool<char>.Shared.Rent(Math.Max(
                    Math.Max(
                        256,
                        chars.Length * 2),
                    charCount + value.Length));
            chars.AsSpan(
                0,
                charCount).CopyTo(next);
            // Clear the old buffer's document text after preserving the live prefix in the new buffer.
            if (chars.Length != 0)
            {
                ArrayPool<char>.Shared.Return(
                    chars,
                    clearArray: true);
            }

            chars = next;
        }

        value.CopyTo(chars.AsSpan(charCount));
        var start = ~charCount;
        charCount += value.Length;
        return start;
    }
}
