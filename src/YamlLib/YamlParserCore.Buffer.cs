using System.Buffers;
using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Contains scalar-buffer operations for the YAML parser.</summary>
internal partial struct YamlParserCore<THandler>
    where THandler : IYamlEventHandler
{
    /// <summary>Appends a source segment after trimming its trailing spaces and tabs.</summary>
    /// <param name="start">Inclusive source offset.</param>
    /// <param name="end">Exclusive source offset.</param>
    private void AppendTrimmed(
        int start,
        int end)
    {
        while (end > start && text[end - 1] is ' ' or '\t')
        {
            end--;
        }

        Append(text.AsSpan(
                start,
                end - start));
    }

    /// <summary>Appends a character to the scalar buffer.</summary>
    /// <param name="c">Character to append.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Append(char c)
    {
        // Grow only when the scalar buffer has no unused slot for this character.
        if (bufferLength == buffer.Length)
        {
            Grow(1);
        }

        var bufferIndex = bufferLength;
        bufferLength++;
        buffer[bufferIndex] = c;
    }

    /// <summary>Appends text to the scalar buffer.</summary>
    /// <param name="value">Text to append.</param>
    private void Append(ReadOnlySpan<char> value)
    {
        // Reserve enough contiguous space before copying the source span.
        if (bufferLength + value.Length > buffer.Length)
        {
            Grow(value.Length);
        }

        value.CopyTo(buffer.AsSpan(bufferLength));
        bufferLength += value.Length;
    }

    /// <summary>Appends repeated characters to the scalar buffer.</summary>
    /// <param name="c">Character to append.</param>
    /// <param name="count">Number of repetitions.</param>
    private void AppendRepeat(
        char c,
        int count)
    {
        // Empty or negative repeat counts must not alter the scalar buffer.
        if (count <= 0)
        {
            return;
        }

        // Grow before Fill so the requested span is always within the rented buffer.
        if (bufferLength + count > buffer.Length)
        {
            Grow(count);
        }

        buffer.AsSpan(
            bufferLength,
            count).Fill(c);
        bufferLength += count;
    }

    /// <summary>Grows the pooled scalar buffer to accommodate additional characters.</summary>
    /// <param name="additional">Number of additional characters needed.</param>
    private void Grow(int additional)
    {
        var next = ArrayPool<char>.Shared.Rent(Math.Max(
                Math.Max(
                    256,
                    buffer.Length * 2),
                bufferLength + additional));
        buffer.AsSpan(
            0,
            bufferLength).CopyTo(next);
        ReleaseBuffer();
        buffer = next;
    }
}
