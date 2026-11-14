using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>
/// Forward-only writer producing block-style YAML. Strings are written plain whenever that is unambiguous,
/// otherwise quoted, or as literal block scalars for multi-line text.
/// </summary>
public sealed class YamlWriter : IDisposable
{
    private const int IndentSize = 2;
    private const int FlushThreshold = 16 * 1024;

    [ThreadStatic]
    private static YamlWriter? cachedStringWriter;

    // Printable ASCII except ':' and '#', the only ASCII characters whose meaning in a plain scalar depends on context.
#if NETSTANDARD2_0 || NETSTANDARD2_1
    private const string PlainBodyChars =
        " !\"$%&'()*+,-./0123456789;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";
#else
    private static readonly SearchValues<char> PlainBodyChars = SearchValues.Create(
        " !\"$%&'()*+,-./0123456789;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~");
#endif

    private const int OwnedBufferSize = 4096;

    private readonly TextWriter? output;
    private readonly char[]? ownedBuffer;
    private char[] buffer;
    private int length;

    // In-memory mode: filled chunks preceding `buffer`. Growing starts a new chunk instead of copying, so every
    // character is copied once, into the final string.
    private char[][] chunks = [];
    private int[] chunkLengths = [];
    private int chunkCount;
    private int chunkedLength;
    private Frame[] frames = new Frame[16];
    private int depth;
    private bool rootWritten;

    private enum Opener : byte
    {
        Root,
        AfterKey,
        AfterDash,
    }

    private struct Frame
    {
        public bool IsMapping;
        public bool KeyPending;
        public Opener Opener;
        public int Indent;
        public int Count;
    }

    /// <summary>Creates a writer that buffers into memory; call <see cref="ToString"/> for the result.</summary>
    public YamlWriter()
    {
        buffer = ArrayPool<char>.Shared.Rent(1024);
    }

    // The per-thread string writer keeps its first buffer between calls instead of renting it each time.
    private YamlWriter(char[] owned)
    {
        buffer = owned;
        ownedBuffer = owned;
    }

    /// <summary>Creates a writer that writes into <paramref name="output"/>. The output is not disposed.</summary>
    public YamlWriter(TextWriter output)
        : this()
    {
        YamlGuard.ThrowIfNull(output);
        this.output = output;
    }

    /// <summary>Number of open collections.</summary>
    public int CurrentDepth => depth;

    public void WriteStartMapping() => StartCollection(isMapping: true);

    public void WriteStartSequence() => StartCollection(isMapping: false);

    public void WriteEndMapping() => EndCollection(isMapping: true);

    public void WriteEndSequence() => EndCollection(isMapping: false);

    public void WritePropertyName(string name)
    {
        YamlGuard.ThrowIfNull(name);
        WritePropertyName(name.AsSpan());
    }

    public void WritePropertyName(ReadOnlySpan<char> name)
    {
        if (depth == 0 || !frames[depth - 1].IsMapping)
        {
            throw new InvalidOperationException("Property names can only be written inside a mapping.");
        }

        ref var frame = ref frames[depth - 1];
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the previous property.");
        }

        StartEntry(ref frame);
        frame.Count++;
        WriteScalarText(name, isKey: true, contentIndent: 0);
        Write(':');
        frame.KeyPending = true;
    }

    /// <summary>
    /// Writes a complete mapping entry whose key and value are both scalar text. When <paramref name="rawValue"/> is
    /// true the value is written verbatim (null/bool/number text); otherwise it is quoted as needed like a string.
    /// </summary>
    internal void WriteScalarEntry(string key, string value, bool rawValue)
    {
        if (depth == 0 || !frames[depth - 1].IsMapping)
        {
            throw new InvalidOperationException("Property names can only be written inside a mapping.");
        }

        ref var frame = ref frames[depth - 1];
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the previous property.");
        }

        StartEntry(ref frame);
        frame.Count++;
        WriteScalarText(key, isKey: true, contentIndent: 0);
        if (rawValue || Classify(value, isKey: false) == ScalarKind.Plain)
        {
            var needed = value.Length + 3;
            Ensure(needed);
            var span = buffer.AsSpan(length, needed);
            span[0] = ':';
            span[1] = ' ';
            value.AsSpan().CopyTo(span[2..]);
            span[^1] = '\n';
            length += needed;
            if (output is not null && length >= FlushThreshold)
            {
                FlushIfNeeded();
            }

            return;
        }

        Write(": ");
        if (!WriteScalarText(value, isKey: false, contentIndent: frame.Indent + IndentSize))
        {
            WriteNewLine();
        }
    }
    /// <summary>Writes a sequence item holding scalar text; see <see cref="WriteScalarEntry"/>.</summary>
    internal void WriteScalarItem(string value, bool rawValue)
    {
        if (depth == 0 || frames[depth - 1].IsMapping || (!rawValue && Classify(value, isKey: false) != ScalarKind.Plain))
        {
            if (rawValue)
            {
                WriteRawValue(value);
            }
            else
            {
                WriteStringValue(value.AsSpan());
            }

            return;
        }

        ref var frame = ref frames[depth - 1];
        StartEntry(ref frame);
        frame.Count++;
        var needed = value.Length + 3;
        Ensure(needed);
        var span = buffer.AsSpan(length, needed);
        span[0] = '-';
        span[1] = ' ';
        value.AsSpan().CopyTo(span[2..]);
        span[^1] = '\n';
        length += needed;
        if (output is not null && length >= FlushThreshold)
        {
            FlushIfNeeded();
        }
    }
    public void WriteStringValue(string? value)
    {
        if (value is null)
        {
            WriteNullValue();
        }
        else
        {
            WriteStringValue(value.AsSpan());
        }
    }

    public void WriteStringValue(ReadOnlySpan<char> value)
    {
        var indent = BeginScalar();
        if (WriteScalarText(value, isKey: false, contentIndent: indent))
        {
            return;
        }

        EndScalar();
    }

    public void WriteNullValue() => WriteRawValue("null");

    public void WriteBooleanValue(bool value) => WriteRawValue(value ? "true" : "false");

    public void WriteNumberValue(int value) => WriteFormattable(value);

    public void WriteNumberValue(long value) => WriteFormattable(value);

    public void WriteNumberValue(ulong value) => WriteFormattable(value);

    public void WriteNumberValue(decimal value) => WriteFormattable(value);

    public void WriteNumberValue(double value)
    {
        if (!double.IsNaN(value) && !double.IsInfinity(value))
        {
            WriteFormattable(value);
        }
        else
        {
            WriteRawValue(double.IsNaN(value) ? ".nan" : value > 0 ? ".inf" : "-.inf");
        }
    }

    public void WriteNumberValue(float value)
    {
        if (!float.IsNaN(value) && !float.IsInfinity(value))
        {
            WriteFormattable(value);
        }
        else
        {
            WriteNumberValue((double)value);
        }
    }

    /// <summary>Writes a scalar exactly as given, without quoting. The caller is responsible for validity.</summary>
    public void WriteRawValue(ReadOnlySpan<char> value)
    {
        BeginScalar();
        Write(value);
        EndScalar();
    }

    /// <summary>Writes buffered output to the underlying <see cref="TextWriter"/>.</summary>
    public void Flush()
    {
        if (output is not null && length > 0)
        {
            output.Write(buffer, 0, length);
            length = 0;
        }

        output?.Flush();
    }

    public override string ToString()
    {
        if (output is not null)
        {
            return base.ToString()!;
        }

        if (chunkCount == 0)
        {
            return new string(buffer, 0, length);
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        var destinationArray = new char[chunkedLength + length];
        var destination = destinationArray.AsSpan();
        var offset = 0;
        for (var i = 0; i < chunkCount; i++)
        {
            var used = chunkLengths[i];
            chunks[i].AsSpan(0, used).CopyTo(destination[offset..]);
            offset += used;
        }

        buffer.AsSpan(0, length).CopyTo(destination[offset..]);
        return new string(destinationArray);
#else
        return string.Create(chunkedLength + length, this, static (destination, writer) =>
        {
            var offset = 0;
            for (var i = 0; i < writer.chunkCount; i++)
            {
                var used = writer.chunkLengths[i];
                writer.chunks[i].AsSpan(0, used).CopyTo(destination[offset..]);
                offset += used;
            }

            writer.buffer.AsSpan(0, writer.length).CopyTo(destination[offset..]);
        });
#endif
    }

    public void Dispose()
    {
        ReturnChunks();
        if (buffer.Length == 0)
        {
            return;
        }

        try
        {
            if (output is not null && length > 0) output.Write(buffer, 0, length);
        }
        finally
        {
            ReleaseArray(buffer, length);
            buffer = [];
            length = 0;
        }
    }

    private void ReleaseArray(char[] array, int used)
    {
        // Flushed TextWriter buffers can contain data beyond the current position.
        // Clear document data before either thread-local reuse or shared-pool return.
        array.AsSpan(0, output is null ? used : array.Length).Clear();
        if (!ReferenceEquals(array, ownedBuffer))
        {
            ArrayPool<char>.Shared.Return(array);
        }
    }

    private void ReturnChunks()
    {
        for (var i = 0; i < chunkCount; i++)
        {
            ReleaseArray(chunks[i], chunkLengths[i]);
            chunks[i] = null!;
        }

        chunkCount = 0;
        chunkedLength = 0;
    }

    /// <summary>Gets an in-memory writer, reusing this thread's idle writer state when available.</summary>
    internal static YamlWriter RentStringWriter()
    {
        var writer = cachedStringWriter;
        if (writer is null)
        {
            return new YamlWriter(new char[OwnedBufferSize]);
        }

        cachedStringWriter = null;
        writer.buffer = writer.ownedBuffer!;
        return writer;
    }

    /// <summary>Releases the buffer of a writer from <see cref="RentStringWriter"/> and keeps its state for reuse.</summary>
    internal static void ReturnStringWriter(YamlWriter writer)
    {
        writer.Dispose();
        writer.length = 0;
        writer.depth = 0;
        writer.rootWritten = false;
        if (writer.frames.Length > 64)
        {
            writer.frames = new Frame[16];
        }
        if (writer.chunks.Length > 64)
        {
            writer.chunks = [];
            writer.chunkLengths = [];
        }

        cachedStringWriter = writer;
    }

#if NETSTANDARD2_0 || NETSTANDARD2_1
    private void WriteFormattable<T>(T value)
        where T : IFormattable => WriteRawValue(value.ToString(null, CultureInfo.InvariantCulture));
#else
    private void WriteFormattable<T>(T value)
        where T : ISpanFormattable
    {
        Span<char> chars = stackalloc char[64];
        if (!value.TryFormat(chars, out var written, default, CultureInfo.InvariantCulture))
        {
            WriteRawValue(value.ToString(null, CultureInfo.InvariantCulture));
            return;
        }

        WriteRawValue(chars[..written]);
    }
#endif

    private void StartCollection(bool isMapping)
    {
        Opener opener;
        int indent;
        if (depth == 0)
        {
            EnsureRootAvailable();
            opener = Opener.Root;
            indent = 0;
        }
        else
        {
            ref var parent = ref frames[depth - 1];
            if (parent.IsMapping)
            {
                RequireKey(ref parent);
                parent.KeyPending = false;
                opener = Opener.AfterKey;
            }
            else
            {
                StartEntry(ref parent);
                parent.Count++;
                Write("- ");
                opener = Opener.AfterDash;
            }

            indent = parent.Indent + IndentSize;
        }

        if (depth == frames.Length)
        {
            Array.Resize(ref frames, depth * 2);
        }

        frames[depth++] = new Frame { IsMapping = isMapping, Opener = opener, Indent = indent };
    }

    private void EndCollection(bool isMapping)
    {
        if (depth == 0 || frames[depth - 1].IsMapping != isMapping)
        {
            throw new InvalidOperationException($"No open {(isMapping ? "mapping" : "sequence")} to end.");
        }

        ref var frame = ref frames[depth - 1];
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the last property.");
        }

        if (frame.Count == 0)
        {
            if (frame.Opener == Opener.AfterKey)
            {
                Write(' ');
            }

            Write(isMapping ? "{}" : "[]");
            WriteNewLine();
        }

        depth--;
        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

    private void StartEntry(ref Frame frame)
    {
        if (frame.Count == 0)
        {
            if (frame.Opener == Opener.AfterKey)
            {
                WriteNewLine();
                WriteIndent(frame.Indent);
            }
        }
        else
        {
            WriteIndent(frame.Indent);
        }
    }

    /// <summary>Positions the writer for a scalar value and returns the indentation for block scalar content.</summary>
    private int BeginScalar()
    {
        if (depth == 0)
        {
            EnsureRootAvailable();
            return IndentSize;
        }

        ref var frame = ref frames[depth - 1];
        if (frame.IsMapping)
        {
            RequireKey(ref frame);
            frame.KeyPending = false;
            Write(' ');
        }
        else
        {
            StartEntry(ref frame);
            frame.Count++;
            Write("- ");
        }

        return frame.Indent + IndentSize;
    }

    private void EndScalar()
    {
        WriteNewLine();
        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

    private void EnsureRootAvailable()
    {
        if (rootWritten)
        {
            throw new InvalidOperationException("A YAML document can only contain one root value.");
        }

        rootWritten = true;
    }

    private static void RequireKey(ref Frame frame)
    {
        if (!frame.KeyPending)
        {
            throw new InvalidOperationException("A property name must be written before a mapping value.");
        }
    }

    /// <summary>Writes the scalar; returns true when it ended with its own line break (block scalar).</summary>
    private bool WriteScalarText(ReadOnlySpan<char> value, bool isKey, int contentIndent)
    {
        switch (Classify(value, isKey))
        {
            case ScalarKind.Plain:
                Write(value);
                return false;
            case ScalarKind.SingleQuoted:
                WriteSingleQuoted(value);
                return false;
            case ScalarKind.Literal:
                WriteLiteral(value, contentIndent);
                return true;
            default:
                WriteDoubleQuoted(value);
                return false;
        }
    }

    private enum ScalarKind
    {
        Plain,
        SingleQuoted,
        DoubleQuoted,
        Literal,
    }

    private static ScalarKind Classify(ReadOnlySpan<char> value, bool isKey)
    {
        if (value.IsEmpty)
        {
            return ScalarKind.SingleQuoted;
        }

        // Fast path: printable ASCII without ':' or '#' can only be disqualified by its first/last character or by
        // looking like a null/bool literal, so one vectorized scan replaces the per-character checks below.
        if (!value.ContainsAnyExcept(PlainBodyChars))
        {
            return IsPlainSafeEnds(value) ? ScalarKind.Plain : ScalarKind.SingleQuoted;
        }

        var hasBreak = false;
        var needsEscape = false;
        foreach (var c in value)
        {
            if (c == '\n')
            {
                hasBreak = true;
            }
            else if (!IsPrintable(c))
            {
                needsEscape = true;
                break;
            }
        }

        if (needsEscape)
        {
            return ScalarKind.DoubleQuoted;
        }

        if (hasBreak)
        {
            return !isKey && CanBeLiteral(value) ? ScalarKind.Literal : ScalarKind.DoubleQuoted;
        }

        return IsPlainSafe(value) ? ScalarKind.Plain : ScalarKind.SingleQuoted;
    }

    private static bool IsPrintable(char c) =>
        c is '\t' or (>= ' ' and <= '~') or
        (>= '\u00A0' and <= '\uD7FF' and not '\u2028' and not '\u2029') or
        (>= '\uD800' and <= '\uFFFD' and not '\uFEFF');

    private static bool CanBeLiteral(ReadOnlySpan<char> value)
    {
        foreach (var line in value.EnumerateLines())
        {
            if (line.IsEmpty)
            {
                continue;
            }

            return line[0] is not (' ' or '\t');
        }

        return false;
    }

    private static bool IsPlainSafe(ReadOnlySpan<char> value)
    {
        if (!IsPlainSafeEnds(value))
        {
            return false;
        }

        return !value.Contains(": ", StringComparison.Ordinal) && !value.Contains(" #", StringComparison.Ordinal) &&
            !value.Contains(":\t", StringComparison.Ordinal) && !value.Contains("\t#", StringComparison.Ordinal);
    }

    private static bool IsPlainSafeEnds(ReadOnlySpan<char> value)
    {
        var first = value[0];
        if (first is '-' or '?' or ':' or ',' or '[' or ']' or '{' or '}' or '#' or '&' or '*' or '!' or '|' or '>' or
            '\'' or '"' or '%' or '@' or '`' or ' ' or '\t' or '.' or '+' or '~' or (>= '0' and <= '9'))
        {
            return false;
        }

        if (value[^1] is ' ' or '\t' or ':')
        {
            return false;
        }

        // Quote null/bool literals, including YAML 1.1 booleans for compatibility with older parsers.
        return value.Length > 5 || !IsReservedWord(value);
    }

    /// <summary>
    /// Case-insensitive match against null, true, false, y, yes, n, no, on, off. Only ASCII letters can match: no
    /// non-ASCII character lower-cases (invariant) to one of the letters involved, so ASCII folding is exact.
    /// </summary>
    private static bool IsReservedWord(ReadOnlySpan<char> value)
    {
        var a = value[0] | 0x20;
        switch (value.Length)
        {
            case 1:
                return a is 'y' or 'n';
            case 2:
                var b = value[1] | 0x20;
                return (a == 'n' && b == 'o') || (a == 'o' && b == 'n');
            case 3:
                return (a == 'y' && (value[1] | 0x20) == 'e' && (value[2] | 0x20) == 's') ||
                    (a == 'o' && (value[1] | 0x20) == 'f' && (value[2] | 0x20) == 'f');
            case 4:
                return (a == 'n' && (value[1] | 0x20) == 'u' && (value[2] | 0x20) == 'l' && (value[3] | 0x20) == 'l') ||
                    (a == 't' && (value[1] | 0x20) == 'r' && (value[2] | 0x20) == 'u' && (value[3] | 0x20) == 'e');
            case 5:
                return a == 'f' && (value[1] | 0x20) == 'a' && (value[2] | 0x20) == 'l' && (value[3] | 0x20) == 's' &&
                    (value[4] | 0x20) == 'e';
            default:
                return false;
        }
    }

    private void WriteSingleQuoted(ReadOnlySpan<char> value)
    {
        Write('\'');
        while (true)
        {
            var index = value.IndexOf('\'');
            if (index < 0)
            {
                Write(value);
                break;
            }

            Write(value[..(index + 1)]);
            Write('\'');
            value = value[(index + 1)..];
        }

        Write('\'');
    }

    private void WriteDoubleQuoted(ReadOnlySpan<char> value)
    {
        Span<char> hex = stackalloc char[6];
        hex[0] = '\\';
        hex[1] = 'u';
        Write('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"': Write("\\\""); break;
                case '\\': Write("\\\\"); break;
                case '\0': Write("\\0"); break;
                case '\a': Write("\\a"); break;
                case '\b': Write("\\b"); break;
                case '\t': Write("\\t"); break;
                case '\n': Write("\\n"); break;
                case '\v': Write("\\v"); break;
                case '\f': Write("\\f"); break;
                case '\r': Write("\\r"); break;
                case '\x1B': Write("\\e"); break;
                case '\u0085': Write("\\N"); break;
                case '\u00A0': Write("\\_"); break;
                case '\u2028': Write("\\L"); break;
                case '\u2029': Write("\\P"); break;
                default:
                    if (IsPrintable(c))
                    {
                        Write(c);
                    }
                    else
                    {
                        ((int)c).TryFormat(hex[2..], out _, "X4", CultureInfo.InvariantCulture);
                        Write(hex);
                    }

                    break;
            }
        }

        Write('"');
    }

    private void WriteLiteral(ReadOnlySpan<char> value, int indent)
    {
        Write('|');
        if (value[^1] != '\n')
        {
            Write('-');
        }
        else if (value.Length > 1 && value[^2] == '\n')
        {
            Write('+');
        }

        WriteNewLine();
        var body = value[^1] == '\n' ? value[..^1] : value;
        foreach (var line in body.EnumerateLines())
        {
            if (!line.IsEmpty)
            {
                WriteIndent(indent);
                Write(line);
            }

            WriteNewLine();
        }

        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

    private void WriteIndent(int count)
    {
        Ensure(count);
        buffer.AsSpan(length, count).Fill(' ');
        length += count;
    }

    private void WriteNewLine()
    {
        Write('\n');
        if (output is not null && length >= FlushThreshold)
        {
            FlushIfNeeded();
        }
    }

    private void FlushIfNeeded()
    {
        if (output is not null && length > 0)
        {
            output.Write(buffer, 0, length);
            length = 0;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Write(char c)
    {
        if (length == buffer.Length)
        {
            Grow(1);
        }

        buffer[length++] = c;
    }

    private void Write(ReadOnlySpan<char> value)
    {
        Ensure(value.Length);
        value.CopyTo(buffer.AsSpan(length));
        length += value.Length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Ensure(int additional)
    {
        if (length + additional > buffer.Length)
        {
            Grow(additional);
        }
    }

    private void Grow(int additional)
    {
        if (buffer.Length == 0) throw new ObjectDisposedException(nameof(YamlWriter));
        if (output is null)
        {
            if (chunkCount == chunks.Length)
            {
                Array.Resize(ref chunks, Math.Max(8, chunkCount * 2));
                Array.Resize(ref chunkLengths, chunks.Length);
            }

            var size = Math.Max(buffer.Length * 2, additional);
            chunks[chunkCount] = buffer;
            chunkLengths[chunkCount++] = length;
            chunkedLength += length;
            buffer = ArrayPool<char>.Shared.Rent(size);
            length = 0;
            return;
        }

        var next = ArrayPool<char>.Shared.Rent(Math.Max(buffer.Length * 2, length + additional));
        buffer.AsSpan(0, length).CopyTo(next);
        ReleaseArray(buffer, length);
        buffer = next;
    }
}
