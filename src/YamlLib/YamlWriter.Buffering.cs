using System.Buffers;
using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Contains output buffer management for <see cref="YamlWriter"/>.</summary>
public sealed partial class YamlWriter
{
    /// <summary>Appends <paramref name="count"/> spaces to the output buffer.</summary>
    /// <param name="count">Number of spaces to append.</param>
    private void WriteIndent(int count)
    {
        Ensure(count);
        buffer.AsSpan(
            length,
            count).Fill(' ');
        length += count;
    }

    /// <summary>Writes a line feed and flushes a sufficiently full external buffer.</summary>
    private void WriteNewLine()
    {
        Write('\n');
        // Flush large external output while preserving in-memory documents for ToString.
        if (output is not null && length >= FlushThreshold)
        {
            FlushIfNeeded();
        }
    }

    /// <summary>Writes buffered characters to the external destination when one exists.</summary>
    private void FlushIfNeeded()
    {
        // Keep the output buffer empty after successful writes to an external destination.
        if (output is not null && length > 0)
        {
            output.Write(
                buffer,
                0,
                length);
            length = 0;
        }
    }

    /// <summary>Appends a character to the output buffer.</summary>
    /// <param name="c">Character to append.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Write(char c)
    {
        // Start a larger buffer or chunk before writing past the current capacity.
        if (length == buffer.Length)
        {
            Grow(1);
        }

        var bufferIndex = length;
        length++;
        buffer[bufferIndex] = c;
    }

    /// <summary>Appends text to the output buffer.</summary>
    /// <param name="value">Text to append.</param>
    private void Write(ReadOnlySpan<char> value)
    {
        Ensure(value.Length);
        value.CopyTo(buffer.AsSpan(length));
        length += value.Length;
    }

    /// <summary>Ensures that the buffer can hold additional characters.</summary>
    /// <param name="additional">Number of characters to accommodate.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Ensure(int additional)
    {
        // Reserve capacity before a span copy or fill can reach its end.
        if (length + additional > buffer.Length)
        {
            Grow(additional);
        }
    }

    /// <summary>Grows the output buffer or starts a new in-memory chunk.</summary>
    /// <param name="additional">Number of characters to accommodate.</param>
    /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
    /// <remarks>Modern runtimes report the full CLR type name in disposed-writer diagnostics; .NET Standard retains the short name.</remarks>
    private void Grow(int additional)
    {
#if NETSTANDARD2_0 || NETSTANDARD2_1
        // The empty buffer is the disposed sentinel on compatibility targets.
        if (buffer.Length == 0)
        {
            throw new ObjectDisposedException(nameof(YamlWriter));
        }
#else
        ObjectDisposedException.ThrowIf(
            buffer.Length == 0,
            this);
#endif

        // In-memory output retains completed chunks; external output replaces its buffer.
        if (output is null)
        {
            // Grow chunk metadata geometrically alongside each new buffered segment.
            if (chunkCount == chunks.Length)
            {
                Array.Resize(
                    ref chunks,
                    Math.Max(
                        8,
                        chunkCount * 2));
                Array.Resize(
                    ref chunkLengths,
                    chunks.Length);
            }

            var size = Math.Max(
                buffer.Length * 2,
                additional);
            var chunkIndex = chunkCount;
            chunks[chunkIndex] = buffer;
            chunkLengths[chunkIndex] = length;
            chunkCount++;
            chunkedLength += length;
            buffer = ArrayPool<char>.Shared.Rent(size);
            length = 0;
            return;
        }

        var next = ArrayPool<char>.Shared.Rent(Math.Max(
                buffer.Length * 2,
                length + additional));
        buffer.AsSpan(
            0,
            length).CopyTo(next);
        ReleaseArray(
            buffer,
            length);
        buffer = next;
    }
}
