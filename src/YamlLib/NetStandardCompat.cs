#if NETSTANDARD2_0 || NETSTANDARD2_1
using System;

namespace YamlLib
{
    internal static class NetStandardCompat
    {
        public static bool TryAdd<T>(this Dictionary<string, T> dictionary, string key, T value)
        {
            if (dictionary.ContainsKey(key)) return false;
            dictionary.Add(key, value);
            return true;
        }

        public static bool Contains(this ReadOnlySpan<char> source, char value) => source.IndexOf(value) >= 0;

        public static int Count(this ReadOnlySpan<char> source, char value)
        {
            var count = 0;
            foreach (var item in source) if (item == value) count++;
            return count;
        }

        public static bool IsAsciiDigit(char value) => value >= '0' && value <= '9';
        public static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        public static bool TryParseEnum(Type type, ReadOnlySpan<char> value, out object? result)
        {
            try { result = Enum.Parse(type, value.ToString(), ignoreCase: true); return true; }
            catch (System.ArgumentException) { result = null; return false; }
            catch (OverflowException) { result = null; return false; }
        }

        public static bool TryFormat(this int value, Span<char> destination, out int written,
            ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            var text = value.ToString(format.IsEmpty ? null : format.ToString(), provider);
            written = text.Length;
            if (written > destination.Length) { written = 0; return false; }
            text.AsSpan().CopyTo(destination);
            return true;
        }

        public static SpanLineEnumerator EnumerateLines(this ReadOnlySpan<char> source) => new(source);

        public static int SplitAny(this ReadOnlySpan<char> source, Span<Range> destination,
            string separators, StringSplitOptions options)
        {
            var count = 0;
            var i = 0;
            while (i < source.Length)
            {
                if (options == StringSplitOptions.RemoveEmptyEntries)
                    while (i < source.Length && separators.IndexOf(source[i]) >= 0) i++;
                var start = i;
                while (i < source.Length && separators.IndexOf(source[i]) < 0) i++;
                if (start != i || options != StringSplitOptions.RemoveEmptyEntries)
                {
                    if (count < destination.Length) destination[count] = new Range(start, i);
                    count++;
                }
                if (i < source.Length) i++;
            }
            return count;
        }

        public static int IndexOfAnyExcept(this ReadOnlySpan<char> source, char value)
        {
            for (var i = 0; i < source.Length; i++)
                if (source[i] != value) return i;
            return -1;
        }

        public static int IndexOfAnyExcept(this string source, string allowed)
        {
            for (var i = 0; i < source.Length; i++)
                if (allowed.IndexOf(source[i]) < 0) return i;
            return -1;
        }

        public static int IndexOfAnyExcept(this ReadOnlySpan<char> source, string allowed)
        {
            for (var i = 0; i < source.Length; i++)
                if (allowed.IndexOf(source[i]) < 0) return i;
            return -1;
        }

        public static int IndexOfAny(this ReadOnlySpan<char> source, string values)
        {
            for (var i = 0; i < source.Length; i++)
                if (values.IndexOf(source[i]) >= 0) return i;
            return -1;
        }

        public static bool ContainsAnyExcept(this ReadOnlySpan<char> source, string allowed)
        {
            for (var i = 0; i < source.Length; i++)
                if (allowed.IndexOf(source[i]) < 0) return true;
            return false;
        }
    }

    internal ref struct SpanLineEnumerator
    {
        private ReadOnlySpan<char> remaining;
        private bool finished;
        private bool trailingEmpty;
        public SpanLineEnumerator(ReadOnlySpan<char> source) => remaining = source;
        public ReadOnlySpan<char> Current { get; private set; }
        public SpanLineEnumerator GetEnumerator() => this;
        public bool MoveNext()
        {
            if (trailingEmpty)
            {
                trailingEmpty = false;
                finished = true;
                Current = ReadOnlySpan<char>.Empty;
                return true;
            }
            if (finished || remaining.IsEmpty) return false;
            var newline = remaining.IndexOf('\n');
            if (newline < 0)
            {
                Current = remaining;
                finished = true;
            }
            else
            {
                Current = remaining[..newline];
                remaining = remaining[(newline + 1)..];
                trailingEmpty = remaining.IsEmpty;
            }
            if (!Current.IsEmpty && Current[^1] == '\r') Current = Current[..^1];
            return true;
        }
    }
}
#endif
