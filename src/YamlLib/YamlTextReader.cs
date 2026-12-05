using System.Buffers;
using System.Text;

namespace YamlLib;

/// <summary>Reads bounded YAML input from text readers using a pooled buffer.</summary>
internal static class YamlTextReader
{
    private const int BufferSize = 4096;

    /// <summary>Reads all characters, rejecting input beyond the configured limit.</summary>
    /// <param name="reader">Reader to consume without closing.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters.</param>
    /// <returns>The complete input text.</returns>
    public static string ReadAll(
        TextReader reader,
        int maxInputLength)
    {
        YamlGuard.ThrowIfNull(reader);
        YamlGuard.ThrowIfLessThan(
            maxInputLength,
            1);
        var buffer = ArrayPool<char>.Shared.Rent(BufferSize);
        var result = new StringBuilder(Math.Min(
                maxInputLength,
                BufferSize));
        try
        {
            while (true)
            {
                var remaining = maxInputLength - result.Length;

                // Preserve the bounded-reader stopping condition before requesting another chunk.
                if (remaining < 0)
                {
                    break;
                }

                var readLength = NextReadLength(
                    remaining,
                    buffer.Length);
                var read = reader.Read(
                    buffer,
                    0,
                    readLength);

                // End of input requires no append and leaves caller-owned readers open.
                if (read == 0)
                {
                    break;
                }

                Append(
                    result,
                    buffer,
                    read,
                    maxInputLength);
            }

            var text = result.ToString();
            return text;
        }
        finally
        {
            ArrayPool<char>.Shared.Return(
                buffer,
                clearArray: true);
        }
    }

    /// <summary>Asynchronously reads all characters, rejecting input beyond the configured limit.</summary>
    /// <param name="reader">Reader to consume without closing.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters.</param>
    /// <param name="cancellationToken">Token checked after each successful read.</param>
    /// <returns>A task producing the complete input text.</returns>
    public static async Task<string> ReadAllAsync(
        TextReader reader,
        int maxInputLength,
        CancellationToken cancellationToken)
    {
        YamlGuard.ThrowIfNull(reader);
        YamlGuard.ThrowIfLessThan(
            maxInputLength,
            1);
        var buffer = ArrayPool<char>.Shared.Rent(BufferSize);
        var result = new StringBuilder(Math.Min(
                maxInputLength,
                BufferSize));
        try
        {
            while (true)
            {
                var remaining = maxInputLength - result.Length;

                // Preserve the bounded-reader stopping condition before requesting another chunk.
                if (remaining < 0)
                {
                    break;
                }

                var readLength = NextReadLength(
                    remaining,
                    buffer.Length);
                var read = await reader.ReadAsync(
                    buffer,
                    0,
                    readLength).ConfigureAwait(false);

                // Match the synchronous reader's EOF behavior before checking a successful read's cancellation.
                if (read == 0)
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                Append(
                    result,
                    buffer,
                    read,
                    maxInputLength);
            }

            var text = result.ToString();
            return text;
        }
        finally
        {
            ArrayPool<char>.Shared.Return(
                buffer,
                clearArray: true);
        }
    }

    /// <summary>Appends a read chunk after checking the total input limit.</summary>
    /// <param name="result">Accumulated input.</param>
    /// <param name="buffer">Buffer containing the chunk.</param>
    /// <param name="length">Number of characters read.</param>
    /// <param name="maxInputLength">Maximum permitted total length.</param>
    private static void Append(
        StringBuilder result,
        char[] buffer,
        int length,
        int maxInputLength)
    {
        // Detect the extra probe character before appending data beyond the configured input limit.
        if (length > maxInputLength - result.Length)
        {
            throw new YamlException($"The input exceeds the maximum length of {maxInputLength} characters.");
        }

        result.Append(
            buffer,
            0,
            length);
    }

    /// <summary>Calculates a read size that can detect one character beyond the limit.</summary>
    /// <param name="remaining">Characters remaining within the limit.</param>
    /// <param name="bufferLength">Available buffer capacity.</param>
    /// <returns>The maximum number of characters to request.</returns>
    private static int NextReadLength(
        int remaining,
        int bufferLength)
    {
        int result3 = Math.Min(
            bufferLength,
            remaining == int.MaxValue ? bufferLength : remaining + 1);
        return result3;
    }
}
