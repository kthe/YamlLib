using System.Buffers;

namespace YamlLib;

internal enum YamlTokenKind : byte
{
    DocumentStart,
    MappingStart,
    MappingEnd,
    SequenceStart,
    SequenceEnd,
    Scalar,
    Alias,
}

internal struct YamlToken
{
    public YamlTokenKind Kind;
    public YamlScalarStyle Style;

    // Non-negative offsets point into the source text, negative ones (~offset) into the side buffer.
    public int ValueStart;
    public int ValueLength;
    public int AnchorStart;
    public int AnchorLength;
    public int TagStart;
    public int TagLength;
}

/// <summary>
/// Records parser events into a flat token array so typed deserialization can use simple recursive descent.
/// Slices of the source text are referenced, not copied; only unescaped/folded scalars are copied.
/// </summary>
internal struct YamlTokenRecorder : IYamlEventHandler
{
    private readonly string source;
    private readonly int maxAliasCount;
    private YamlToken[] tokens;
    private int count;
    private char[] chars;
    private int charCount;
    private int aliasCount;

    public YamlTokenRecorder(string source, int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        this.source = source;
        this.maxAliasCount = maxAliasCount;
        tokens = ArrayPool<YamlToken>.Shared.Rent(Math.Min(Math.Max(source.Length / 8, 16), 4096));
        chars = [];
    }

    public readonly int Count => count;

    public int DocumentCount { get; private set; }

    public readonly YamlToken[] Tokens => tokens;

    public readonly ReadOnlySpan<char> Value(in YamlToken token) => Slice(token.ValueStart, token.ValueLength);

    public readonly ReadOnlySpan<char> Anchor(in YamlToken token) => Slice(token.AnchorStart, token.AnchorLength);

    public readonly ReadOnlySpan<char> Tag(in YamlToken token) => Slice(token.TagStart, token.TagLength);

    public void Release()
    {
        if (tokens.Length != 0)
        {
            ArrayPool<YamlToken>.Shared.Return(tokens);
            tokens = [];
        }

        if (chars.Length != 0)
        {
            ArrayPool<char>.Shared.Return(chars, clearArray: true);
            chars = [];
        }
    }

    public void OnDocumentStart()
    {
        DocumentCount++;
        Add(YamlTokenKind.DocumentStart, default, default, default, default);
    }

    public readonly void OnDocumentEnd()
    {
    }

    public void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) =>
        Add(YamlTokenKind.MappingStart, default, default, anchor, tag);

    public void OnMappingEnd() => Add(YamlTokenKind.MappingEnd, default, default, default, default);

    public void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) =>
        Add(YamlTokenKind.SequenceStart, default, default, anchor, tag);

    public void OnSequenceEnd() => Add(YamlTokenKind.SequenceEnd, default, default, default, default);

    public void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag) =>
        Add(YamlTokenKind.Scalar, style, value, anchor, tag);

    public void OnAlias(ReadOnlySpan<char> name)
    {
        if (++aliasCount > maxAliasCount)
        {
            throw new YamlException($"The input exceeds the maximum alias count of {maxAliasCount}.");
        }

        Add(YamlTokenKind.Alias, default, name, default, default);
    }

    private readonly ReadOnlySpan<char> Slice(int start, int length) =>
        start >= 0 ? source.AsSpan(start, length) : chars.AsSpan(~start, length);

    private void Add(YamlTokenKind kind, YamlScalarStyle style, ReadOnlySpan<char> value, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
    {
        if (count == tokens.Length)
        {
            var next = ArrayPool<YamlToken>.Shared.Rent(tokens.Length * 2);
            tokens.AsSpan(0, count).CopyTo(next);
            ArrayPool<YamlToken>.Shared.Return(tokens);
            tokens = next;
        }

        ref var token = ref tokens[count++];
        token.Kind = kind;
        token.Style = style;
        token.ValueStart = Store(value);
        token.ValueLength = value.Length;
        token.AnchorStart = Store(anchor);
        token.AnchorLength = anchor.Length;
        token.TagStart = Store(tag);
        token.TagLength = tag.Length;
    }

    private int Store(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return 0;
        }

        if (source.AsSpan().Overlaps(value, out var offset))
        {
            return offset;
        }

        if (charCount + value.Length > chars.Length)
        {
            var next = ArrayPool<char>.Shared.Rent(Math.Max(Math.Max(256, chars.Length * 2), charCount + value.Length));
            chars.AsSpan(0, charCount).CopyTo(next);
            if (chars.Length != 0)
            {
                ArrayPool<char>.Shared.Return(chars, clearArray: true);
            }

            chars = next;
        }

        value.CopyTo(chars.AsSpan(charCount));
        var start = ~charCount;
        charCount += value.Length;
        return start;
    }
}
