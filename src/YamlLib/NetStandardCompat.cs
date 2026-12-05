#if NETSTANDARD2_0 || NETSTANDARD2_1

namespace YamlLib;

/// <summary>Provides operations missing from the supported .NET Standard targets.</summary>
internal static class NetStandardCompat
{
    /// <summary>Adds an entry only if its key is absent.</summary>
    /// <typeparam name="T">Dictionary value type.</typeparam>
    /// <param name="dictionary">Dictionary to update.</param>
    /// <param name="key">Key to add.</param>
    /// <param name="value">Value to associate with the key.</param>
    /// <returns>Whether the entry was added.</returns>
    public static bool TryAdd<T>(
        this Dictionary<string, T> dictionary,
        string key,
        T value)
    {
        // Match TryAdd's non-overwriting behavior on targets without the required instance overload.
        if (dictionary.ContainsKey(key))
        {
            return false;
        }

        dictionary.Add(
            key,
            value);
        return true;
    }

    /// <summary>Tests whether a span contains a character.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="value">Character to find.</param>
    /// <returns>Whether the character occurs.</returns>
    public static bool Contains(
        this ReadOnlySpan<char> source,
        char value)
    {
        bool result1 = source.IndexOf(value) >= 0;
        return result1;
    }

    /// <summary>Counts occurrences of a character in a span.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="value">Character to count.</param>
    /// <returns>The number of occurrences.</returns>
    public static int Count(
        this ReadOnlySpan<char> source,
        char value)
    {
        var count = 0;
        foreach (var item in source)
        {
            // Only matching positions contribute to the occurrence total.
            if (item == value)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Tests whether a character is an ASCII decimal digit.</summary>
    /// <param name="value">Character to test.</param>
    /// <returns>Whether the character is an ASCII digit.</returns>
    public static bool IsAsciiDigit(char value)
    {
        bool result2 = value >= '0' && value <= '9';
        return result2;
    }
    /// <summary>Tests whether a double is neither infinite nor NaN.</summary>
    /// <param name="value">Number to test.</param>
    /// <returns>Whether the number is finite.</returns>
    public static bool IsFinite(double value)
    {
        bool result3 = !double.IsNaN(value) && !double.IsInfinity(value);
        return result3;
    }
    /// <summary>Tests whether a float is neither infinite nor NaN.</summary>
    /// <param name="value">Number to test.</param>
    /// <returns>Whether the number is finite.</returns>
    public static bool IsFinite(float value)
    {
        bool result4 = !float.IsNaN(value) && !float.IsInfinity(value);
        return result4;
    }

    /// <summary>Parses an enum name or numeric value without case sensitivity.</summary>
    /// <param name="type">Enumeration type.</param>
    /// <param name="value">Text to parse.</param>
    /// <param name="result">Receives the parsed enum, or null on failure.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParseEnum(
        Type type,
        ReadOnlySpan<char> value,
        out object? result)
    {
        try
        {
            result = Enum.Parse(
                type,
                value.ToString(),
                ignoreCase: true);
            return true;
        }
        catch (System.ArgumentException)
        {
            result = null;
            return false;
        }
        catch (OverflowException)
        {
            result = null;
            return false;
        }
    }

    /// <summary>Formats an integer into a destination span.</summary>
    /// <param name="value">Integer to format.</param>
    /// <param name="destination">Buffer receiving formatted characters.</param>
    /// <param name="written">Number of characters written, or zero if the buffer is too small.</param>
    /// <param name="format">Optional format string.</param>
    /// <param name="provider">Optional formatting provider.</param>
    /// <returns>Whether the formatted value fit in the destination.</returns>
    public static bool TryFormat(
        this int value,
        Span<char> destination,
        out int written,
        ReadOnlySpan<char> format = default,
        IFormatProvider? provider = null)
    {
        var text = value.ToString(
            format.IsEmpty ? null : format.ToString(),
            provider);
        written = text.Length;
        // TryFormat reports insufficient capacity without copying a truncated representation.
        if (written > destination.Length)
        {
            written = 0;
            return false;
        }

        text.AsSpan().CopyTo(destination);
        return true;
    }

    /// <summary>Creates an enumerator over the lines of a span.</summary>
    /// <param name="source">Text to enumerate.</param>
    /// <returns>A line enumerator.</returns>
    public static SpanLineEnumerator EnumerateLines(this ReadOnlySpan<char> source)
    {
        SpanLineEnumerator result5 = new(source);
        return result5;
    }

    /// <summary>Splits a span on any separator and records ranges that fit in the destination.</summary>
    /// <param name="source">Text to split.</param>
    /// <param name="destination">Buffer for resulting ranges.</param>
    /// <param name="separators">Characters delimiting parts.</param>
    /// <param name="options">Whether empty entries are removed.</param>
    /// <returns>The number of parts found, including any that exceed destination capacity.</returns>
    public static int SplitAny(
        this ReadOnlySpan<char> source,
        Span<Range> destination,
        string separators,
        StringSplitOptions options)
    {
        var count = 0;
        var i = 0;
        while (i < source.Length)
        {
            // Skip runs of delimiters only when the caller excludes empty fields.
            if (options == StringSplitOptions.RemoveEmptyEntries)
            {
                while (i < source.Length && separators.Contains(source[i]))
                {
                    i++;
                }
            }

            var start = i;
            while (i < source.Length && separators.IndexOf(source[i]) < 0)
            {
                i++;
            }

            // Preserve empty fields when requested, while retaining the total count beyond buffer capacity.
            if (start != i || options != StringSplitOptions.RemoveEmptyEntries)
            {
                // Count every part, but write ranges only while the caller's destination has room.
                if (count < destination.Length)
                {
                    destination[count] = new Range(
                        start,
                        i);
                }

                count++;
            }

            // Consume the delimiter after the completed field without stepping past the source.
            if (i < source.Length)
            {
                i++;
            }
        }

        return count;
    }

    /// <summary>Finds the first character different from a specified character.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="value">Character to exclude.</param>
    /// <returns>The index, or minus one if no different character exists.</returns>
    public static int IndexOfAnyExcept(
        this ReadOnlySpan<char> source,
        char value)
    {
        for (var i = 0; i < source.Length; i++)
        {
            // Stop at the first mismatch so the returned index preserves scan order.
            if (source[i] != value)
            {
                return i;
            }
        }

        int result6 = -1;
        return result6;
    }

    /// <summary>Finds the first character outside an allowed set.</summary>
    /// <param name="source">String to search.</param>
    /// <param name="allowed">Allowed characters.</param>
    /// <returns>The index, or minus one if all characters are allowed.</returns>
    public static int IndexOfAnyExcept(
        this string source,
        string allowed)
    {
        for (var i = 0; i < source.Length; i++)
        {
            // Stop at the first disallowed character, not a later mismatch.
            if (allowed.IndexOf(source[i]) < 0)
            {
                return i;
            }
        }

        int result7 = -1;
        return result7;
    }

    /// <summary>Finds the first character outside an allowed set.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="allowed">Allowed characters.</param>
    /// <returns>The index, or minus one if all characters are allowed.</returns>
    public static int IndexOfAnyExcept(
        this ReadOnlySpan<char> source,
        string allowed)
    {
        for (var i = 0; i < source.Length; i++)
        {
            // Stop at the first disallowed character, not a later mismatch.
            if (allowed.IndexOf(source[i]) < 0)
            {
                return i;
            }
        }

        int result8 = -1;
        return result8;
    }

    /// <summary>Finds the first character belonging to a set.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="values">Characters to find.</param>
    /// <returns>The index, or minus one if none occurs.</returns>
    public static int IndexOfAny(
        this ReadOnlySpan<char> source,
        string values)
    {
        for (var i = 0; i < source.Length; i++)
        {
            // Preserve the first matching position for callers that consume the preceding prefix.
            if (values.Contains(source[i]))
            {
                return i;
            }
        }

        int result9 = -1;
        return result9;
    }

    /// <summary>Tests whether a span contains a character outside an allowed set.</summary>
    /// <param name="source">Span to search.</param>
    /// <param name="allowed">Allowed characters.</param>
    /// <returns>Whether an unallowed character occurs.</returns>
    public static bool ContainsAnyExcept(
        this ReadOnlySpan<char> source,
        string allowed)
    {
        for (var i = 0; i < source.Length; i++)
        {
            // A single disallowed character is enough to reject the complete span.
            if (allowed.IndexOf(source[i]) < 0)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Enumerates newline-separated spans, excluding line terminators.</summary>
internal ref struct SpanLineEnumerator
{
    private ReadOnlySpan<char> remaining;
    private bool finished;
    private bool trailingEmpty;
    /// <summary>Initializes an enumerator over the supplied text.</summary>
    /// <param name="source">Text to enumerate.</param>
    public SpanLineEnumerator(ReadOnlySpan<char> source) => remaining = source;
    /// <summary>Gets the current line without its terminator.</summary>
    public ReadOnlySpan<char> Current
    {
        get; private set;
    }
    /// <summary>Returns the enumerator for use in a foreach loop.</summary>
    /// <returns>A copy of this enumerator.</returns>
    public readonly SpanLineEnumerator GetEnumerator()
    {
        return this;
    }
    /// <summary>Advances to the next line, including a trailing empty line after a newline.</summary>
    /// <returns>Whether another line was found.</returns>
    public bool MoveNext()
    {
        // A terminating newline contributes one final empty line, including after CRLF.
        if (trailingEmpty)
        {
            trailingEmpty = false;
            finished = true;
            Current = [];
            return true;
        }

        // Exhausted or initially empty input has no additional line to expose.
        if (finished || remaining.IsEmpty)
        {
            return false;
        }

        var newline = remaining.IndexOf('\n');
        // The final unterminated line consumes the remaining input exactly once.
        if (newline < 0)
        {
            Current = remaining;
            finished = true;
        }
        else
        {
            // Retain the suffix for the next iteration and remember a terminal empty line.
            Current = remaining[..newline];
            remaining = remaining[(newline + 1)..];
            trailingEmpty = remaining.IsEmpty;
        }

        // Treat CRLF as one line ending without retaining its carriage return.
        if (!Current.IsEmpty && Current[^1] == '\r')
        {
            Current = Current[..^1];
        }

        return true;
    }
}
#endif
