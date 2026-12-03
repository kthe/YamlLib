using System.Buffers;
using System.Text;

namespace YamlLib;

internal static class YamlTextReader
{
    private const int BufferSize = 4096;

    public static string ReadAll(TextReader reader, int maxInputLength)
    {
        YamlGuard.ThrowIfNull(reader);
        YamlGuard.ThrowIfLessThan(maxInputLength, 1);
        var buffer = ArrayPool<char>.Shared.Rent(BufferSize);
        var result = new StringBuilder(Math.Min(maxInputLength, BufferSize));
        try
        {
            int read;
            int remaining;
            while ((remaining = maxInputLength - result.Length) >= 0 &&
                   (read = reader.Read(buffer, 0, NextReadLength(remaining, buffer.Length))) != 0)
            {
                Append(result, buffer, read, maxInputLength);
            }

            return result.ToString();
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    public static async Task<string> ReadAllAsync(
        TextReader reader,
        int maxInputLength,
        CancellationToken cancellationToken)
    {
        YamlGuard.ThrowIfNull(reader);
        YamlGuard.ThrowIfLessThan(maxInputLength, 1);
        var buffer = ArrayPool<char>.Shared.Rent(BufferSize);
        var result = new StringBuilder(Math.Min(maxInputLength, BufferSize));
        try
        {
            int read;
            int remaining;
            while ((remaining = maxInputLength - result.Length) >= 0 &&
                   (read = await reader.ReadAsync(
                       buffer,
                       0,
                       NextReadLength(remaining, buffer.Length)).ConfigureAwait(false)) != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Append(result, buffer, read, maxInputLength);
            }

            return result.ToString();
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    private static void Append(StringBuilder result, char[] buffer, int length, int maxInputLength)
    {
        if (length > maxInputLength - result.Length)
        {
            throw new YamlException($"The input exceeds the maximum length of {maxInputLength} characters.");
        }

        result.Append(buffer, 0, length);
    }

    private static int NextReadLength(int remaining, int bufferLength) =>
        Math.Min(bufferLength, remaining == int.MaxValue ? bufferLength : remaining + 1);
}
