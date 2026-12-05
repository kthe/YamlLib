using System.Buffers;
using System.Globalization;

namespace YamlLib;

/// <summary>
/// Forward-only writer producing block-style YAML. Strings are written plain whenever that is unambiguous,
/// otherwise quoted, or as literal block scalars for multi-line text.
/// </summary>
public sealed partial class YamlWriter : IDisposable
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

    /// <summary>Describes how a collection was introduced in its parent.</summary>
    private enum Opener : byte
    {
        Root,
        AfterKey,
        AfterDash,
    }

    /// <summary>Tracks the state and indentation of an open collection.</summary>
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

    /// <summary>Creates an in-memory writer with a reusable owned buffer.</summary>
    /// <param name="owned">Initial buffer retained for thread-local reuse.</param>
    private YamlWriter(char[] owned)
    {
        buffer = owned;
        ownedBuffer = owned;
    }

    /// <summary>Creates a writer that writes to a text writer.</summary>
    /// <param name="output">Destination writer, which is not disposed by this instance.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
    public YamlWriter(TextWriter output)
        : this()
    {
        YamlGuard.ThrowIfNull(output);
        this.output = output;
    }

    /// <summary>Gets the number of currently open mappings and sequences.</summary>
    public int CurrentDepth
    {
        get
        {
            return depth;
        }
    }

    /// <summary>Starts a mapping.</summary>
    /// <exception cref="InvalidOperationException">The current mapping is missing a key or value.</exception>
    public void WriteStartMapping()
    {
        StartCollection(isMapping: true);
    }

    /// <summary>Starts a sequence.</summary>
    /// <exception cref="InvalidOperationException">The current mapping is missing a key or value.</exception>
    public void WriteStartSequence()
    {
        StartCollection(isMapping: false);
    }

    /// <summary>Ends the current mapping.</summary>
    /// <exception cref="InvalidOperationException">No mapping is open or its last key has no value.</exception>
    public void WriteEndMapping()
    {
        EndCollection(isMapping: true);
    }

    /// <summary>Ends the current sequence.</summary>
    /// <exception cref="InvalidOperationException">No sequence is open.</exception>
    public void WriteEndSequence()
    {
        EndCollection(isMapping: false);
    }

    /// <summary>Writes a mapping key.</summary>
    /// <param name="name">Key text to write.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">No mapping is open or the preceding key has no value.</exception>
    public void WritePropertyName(string name)
    {
        YamlGuard.ThrowIfNull(name);
        WritePropertyName(name.AsSpan());
    }

    /// <summary>Writes a mapping key from a character span.</summary>
    /// <param name="name">Key text to write.</param>
    /// <exception cref="InvalidOperationException">No mapping is open or the preceding key has no value.</exception>
    public void WritePropertyName(ReadOnlySpan<char> name)
    {
        // A key can be written only when the current parent expects a mapping entry.
        if (depth == 0 || !frames[depth - 1].IsMapping)
        {
            throw new InvalidOperationException("Property names can only be written inside a mapping.");
        }

        ref var frame = ref frames[depth - 1];
        // A mapping cannot accept a second key until its previous value is complete.
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the previous property.");
        }

        StartEntry(ref frame);
        frame.Count++;
        WriteScalarText(
            name,
            isKey: true,
            contentIndent: 0);
        Write(':');
        frame.KeyPending = true;
    }

    /// <summary>
    /// Writes a complete mapping entry whose key and value are both scalar text. When <paramref name="rawValue"/> is
    /// true the value is written verbatim (null/bool/number text); otherwise it is quoted as needed like a string.
    /// </summary>
    /// <param name="key">Mapping key text.</param>
    /// <param name="value">Scalar value text.</param>
    /// <param name="rawValue">Whether to write the value without quoting.</param>
    internal void WriteScalarEntry(
        string key,
        string value,
        bool rawValue)
    {
        // This optimized path is valid only for a mapping parent.
        if (depth == 0 || !frames[depth - 1].IsMapping)
        {
            throw new InvalidOperationException("Property names can only be written inside a mapping.");
        }

        ref var frame = ref frames[depth - 1];
        // Keep mapping key/value ordering valid before writing either scalar.
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the previous property.");
        }

        StartEntry(ref frame);
        frame.Count++;
        WriteScalarText(
            key,
            isKey: true,
            contentIndent: 0);
        // Raw scalar text avoids classification; plain-safe strings share the same direct layout.
        if (rawValue || Classify(
            value,
            isKey: false) == ScalarKind.Plain)
        {
            var needed = value.Length + 3;
            Ensure(needed);
            var span = buffer.AsSpan(
                length,
                needed);
            span[0] = ':';
            span[1] = ' ';
            value.AsSpan().CopyTo(span[2..]);
            span[^1] = '\n';
            length += needed;
            // External writers flush at the threshold to cap retained buffered output.
            if (output is not null && length >= FlushThreshold)
            {
                FlushIfNeeded();
            }

            return;
        }

        Write(": ");
        // Literal values already wrote their ending newline as part of the block representation.
        if (!WriteScalarText(
            value,
            isKey: false,
            contentIndent: frame.Indent + IndentSize))
        {
            WriteNewLine();
        }
    }
    /// <summary>Writes a sequence item holding scalar text; see <see cref="WriteScalarEntry"/>.</summary>
    /// <param name="value">Scalar value text.</param>
    /// <param name="rawValue">Whether to write the value without quoting.</param>
    internal void WriteScalarItem(
        string value,
        bool rawValue)
    {
        // Use the ordinary scalar path when a compact sequence item is not structurally safe.
        if (depth == 0 || frames[depth - 1].IsMapping || (!rawValue && Classify(
            value,
            isKey: false) != ScalarKind.Plain))
        {
            // Raw values preserve their caller-supplied YAML spelling.
            if (rawValue)
            {
                WriteRawValue(value);
            }
            // String values require the writer's quoting and escaping rules.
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
        var span = buffer.AsSpan(
            length,
            needed);
        span[0] = '-';
        span[1] = ' ';
        value.AsSpan().CopyTo(span[2..]);
        span[^1] = '\n';
        length += needed;
        // External writers flush at the threshold to cap retained buffered output.
        if (output is not null && length >= FlushThreshold)
        {
            FlushIfNeeded();
        }
    }
    /// <summary>Writes a string value. A null string is written as YAML null.</summary>
    /// <param name="value">Text to write, or <see langword="null"/>.</param>
    public void WriteStringValue(string? value)
    {
        // A null string is a YAML null, not an empty quoted scalar.
        if (value is null)
        {
            WriteNullValue();
        }
        // Delegate non-null strings to the span overload without copying them.
        else
        {
            WriteStringValue(value.AsSpan());
        }
    }

    /// <summary>Writes a string value from a character span.</summary>
    /// <param name="value">Text to write.</param>
    public void WriteStringValue(ReadOnlySpan<char> value)
    {
        var indent = BeginScalar();
        // Block scalar writing already ends its own line.
        if (WriteScalarText(
            value,
            isKey: false,
            contentIndent: indent))
        {
            return;
        }

        EndScalar();
    }

    /// <summary>Writes a YAML null value.</summary>
    public void WriteNullValue()
    {
        WriteRawValue("null");
    }

    /// <summary>Writes a YAML Boolean value.</summary>
    /// <param name="value">Boolean value to write.</param>
    public void WriteBooleanValue(bool value)
    {
        WriteRawValue(value ? "true" : "false");
    }

    /// <summary>Writes a 32-bit signed integer as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(int value)
    {
        WriteFormattable(value);
    }

    /// <summary>Writes a 64-bit signed integer as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(long value)
    {
        WriteFormattable(value);
    }

    /// <summary>Writes a 64-bit unsigned integer as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(ulong value)
    {
        WriteFormattable(value);
    }

    /// <summary>Writes a decimal value as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(decimal value)
    {
        WriteFormattable(value);
    }

    /// <summary>Writes a double-precision floating-point value as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(double value)
    {
        // Finite values use invariant numeric formatting; special values use YAML spellings.
        if (!double.IsNaN(value) && !double.IsInfinity(value))
        {
            WriteFormattable(value);
        }
        // Keep NaN and infinities in YAML's canonical special-number syntax.
        else
        {
            WriteRawValue(double.IsNaN(value) ? ".nan" : value > 0 ? ".inf" : "-.inf");
        }
    }

    /// <summary>Writes a single-precision floating-point value as a YAML number.</summary>
    /// <param name="value">Number to write.</param>
    public void WriteNumberValue(float value)
    {
        // Format finite values at their native precision to avoid changing their spelling.
        if (!float.IsNaN(value) && !float.IsInfinity(value))
        {
            WriteFormattable(value);
        }
        // Reuse double's special-value mapping for non-finite floats.
        else
        {
            WriteNumberValue((double)value);
        }
    }

    /// <summary>Writes a scalar exactly as given, without quoting or validation.</summary>
    /// <param name="value">YAML scalar text. The caller is responsible for its validity and correct quoting.</param>
    public void WriteRawValue(ReadOnlySpan<char> value)
    {
        BeginScalar();
        Write(value);
        EndScalar();
    }

    /// <summary>Writes buffered output to the underlying <see cref="TextWriter"/> and flushes it.</summary>
    public void Flush()
    {
        // Avoid empty writes while still flushing the underlying writer below.
        if (output is not null && length > 0)
        {
            output.Write(
                buffer,
                0,
                length);
            length = 0;
        }

        output?.Flush();
    }

    /// <summary>Returns the generated YAML when this writer buffers in memory.</summary>
    /// <returns>The buffered YAML, or the default object string for a writer backed by a <see cref="TextWriter"/>.</returns>
    public override string ToString()
    {
        // TextWriter-backed writers do not own a document string buffer.
        if (output is not null)
        {
            var value = base.ToString()!;
            return value;
        }

        // No prior chunks means the active buffer is already the complete document.
        if (chunkCount == 0)
        {
            var value = new string(
                buffer,
                0,
                length);
            return value;
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        var destinationArray = new char[chunkedLength + length];
        var destination = destinationArray.AsSpan();
        var offset = 0;
        for (var i = 0; i < chunkCount; i++)
        {
            var used = chunkLengths[i];
            chunks[i].AsSpan(
                0,
                used).CopyTo(destination[offset..]);
            offset += used;
        }

        buffer.AsSpan(
            0,
            length).CopyTo(destination[offset..]);
        var result = new string(destinationArray);
        return result;
#else
        var result = string.Create(
            chunkedLength + length,
            this,
            static (
                destination,
                writer) =>
        {
            var offset = 0;
            for (var i = 0; i < writer.chunkCount; i++)
            {
                var used = writer.chunkLengths[i];
                writer.chunks[i].AsSpan(
                        0,
                        used).CopyTo(destination[offset..]);
                offset += used;
            }

            writer.buffer.AsSpan(
                    0,
                    writer.length).CopyTo(destination[offset..]);
        });
        return result;
#endif
    }

    /// <summary>Writes pending text and releases buffers owned by this writer.</summary>
    /// <remarks>The underlying <see cref="TextWriter"/> is left open.</remarks>
    /// <exception cref="IOException">Writing pending text to the underlying writer fails.</exception>
    public void Dispose()
    {
        ReturnChunks();
        // Dispose can be called repeatedly after the buffer has already been released.
        if (buffer.Length == 0)
        {
            return;
        }

        try
        {
            // Emit pending characters only for an externally backed writer.
            if (output is not null && length > 0)
            {
                output.Write(
                    buffer,
                    0,
                    length);
            }
        }
        finally
        {
            ReleaseArray(
                buffer,
                length);
            buffer = [];
            length = 0;
        }
    }

    /// <summary>Clears document data and returns a buffer unless it is owned for reuse.</summary>
    /// <param name="array">Buffer to release.</param>
    /// <param name="used">Number of used characters in an in-memory buffer.</param>
    private void ReleaseArray(
        char[] array,
        int used)
    {
        // Flushed TextWriter buffers can contain data beyond the current position.
        // Clear document data before either thread-local reuse or shared-pool return.
        array.AsSpan(
            0,
            output is null ? used : array.Length).Clear();
        // Retained thread-local buffers stay owned by the writer; rented buffers return to the pool.
        if (!ReferenceEquals(
            array,
            ownedBuffer))
        {
            ArrayPool<char>.Shared.Return(array);
        }
    }

    /// <summary>Clears and releases all completed in-memory output chunks.</summary>
    private void ReturnChunks()
    {
        for (var i = 0; i < chunkCount; i++)
        {
            ReleaseArray(
                chunks[i],
                chunkLengths[i]);
            chunks[i] = null!;
        }

        chunkCount = 0;
        chunkedLength = 0;
    }

    /// <summary>Gets an in-memory writer, reusing this thread's idle writer state when available.</summary>
    /// <returns>A writer ready to produce an in-memory document.</returns>
    internal static YamlWriter RentStringWriter()
    {
        var writer = cachedStringWriter;
        // Start with an owned buffer when no reusable thread-local state is available.
        if (writer is null)
        {
            var freshWriter = new YamlWriter(new char[OwnedBufferSize]);
            return freshWriter;
        }

        cachedStringWriter = null;
        writer.buffer = writer.ownedBuffer!;
        return writer;
    }

    /// <summary>Releases the buffer of a writer from <see cref="RentStringWriter"/> and keeps its state for reuse.</summary>
    /// <param name="writer">In-memory writer to reset and cache.</param>
    internal static void ReturnStringWriter(YamlWriter writer)
    {
        writer.Dispose();
        writer.length = 0;
        writer.depth = 0;
        writer.rootWritten = false;
        // Drop unusually large frame arrays before caching a writer for reuse.
        if (writer.frames.Length > 64)
        {
            writer.frames = new Frame[16];
        }
        // Drop oversized chunk-index arrays so one large document does not pin capacity.
        if (writer.chunks.Length > 64)
        {
            writer.chunks = [];
            writer.chunkLengths = [];
        }

        cachedStringWriter = writer;
    }

#if NETSTANDARD2_0 || NETSTANDARD2_1
    /// <summary>Formats a value using invariant culture and writes it as a raw scalar.</summary>
    /// <typeparam name="T">Formattable value type.</typeparam>
    /// <param name="value">Value to format.</param>
    private void WriteFormattable<T>(T value)
        where T : IFormattable
    {
        WriteRawValue(value.ToString(
                null,
                CultureInfo.InvariantCulture));
    }
#else
    /// <summary>Formats a value using invariant culture and writes it as a raw scalar.</summary>
    /// <typeparam name="T">Span-formattable value type.</typeparam>
    /// <param name="value">Value to format.</param>
    private void WriteFormattable<T>(T value)
        where T : ISpanFormattable
    {
        Span<char> chars = stackalloc char[64];
        // Fall back to string formatting only when the stack buffer cannot hold the value.
        if (!value.TryFormat(
            chars,
            out var written,
            default,
            CultureInfo.InvariantCulture))
        {
            WriteRawValue(value.ToString(
                    null,
                    CultureInfo.InvariantCulture));
            return;
        }

        WriteRawValue(chars[..written]);
    }
#endif

    /// <summary>Begins a collection at the root or in the current parent.</summary>
    /// <param name="isMapping">Whether to begin a mapping rather than a sequence.</param>
    private void StartCollection(bool isMapping)
    {
        Opener opener;
        int indent;
        // Root collections claim the document slot and begin at column zero.
        if (depth == 0)
        {
            EnsureRootAvailable();
            opener = Opener.Root;
            indent = 0;
        }
        // Nested collections inherit indentation and an opener from their parent.
        else
        {
            ref var parent = ref frames[depth - 1];
            // Mapping children replace the pending value; sequence children begin a dash entry.
            if (parent.IsMapping)
            {
                RequireKey(ref parent);
                parent.KeyPending = false;
                opener = Opener.AfterKey;
            }
            // Sequence children share the normal item-prefix path.
            else
            {
                StartEntry(ref parent);
                parent.Count++;
                Write("- ");
                opener = Opener.AfterDash;
            }

            indent = parent.Indent + IndentSize;
        }

        // Expand nesting storage only when another open collection requires it.
        if (depth == frames.Length)
        {
            Array.Resize(
                ref frames,
                depth * 2);
        }

        var frameIndex = depth;
        depth++;
        frames[frameIndex] = new Frame { IsMapping = isMapping, Opener = opener, Indent = indent };
    }

    /// <summary>Closes a collection, writing an inline representation if it was empty.</summary>
    /// <param name="isMapping">Whether the collection being closed is a mapping.</param>
    private void EndCollection(bool isMapping)
    {
        // Mismatched closing calls must fail without changing parent state.
        if (depth == 0 || frames[depth - 1].IsMapping != isMapping)
        {
            throw new InvalidOperationException($"No open {(isMapping ? "mapping" : "sequence")} to end.");
        }

        ref var frame = ref frames[depth - 1];
        // An open key has no value and cannot be closed into valid YAML.
        if (frame.KeyPending)
        {
            throw new InvalidOperationException("A value must be written for the last property.");
        }

        // Empty collections need explicit delimiters instead of an absent body.
        if (frame.Count == 0)
        {
            // A collection following a key begins after a space on that same line.
            if (frame.Opener == Opener.AfterKey)
            {
                Write(' ');
            }

            Write(isMapping ? "{}" : "[]");
            WriteNewLine();
        }

        depth--;
        // Flush only after a root collection is complete.
        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

    /// <summary>Writes the line break and indentation needed before a collection entry.</summary>
    /// <param name="frame">Parent collection state.</param>
    private void StartEntry(ref Frame frame)
    {
        // The first child follows its opener; later children begin on fresh indented lines.
        if (frame.Count == 0)
        {
            // A mapping value's first nested child starts on the next line.
            if (frame.Opener == Opener.AfterKey)
            {
                WriteNewLine();
                WriteIndent(frame.Indent);
            }
        }
        // Subsequent entries always begin on a new line at the parent indentation.
        else
        {
            WriteIndent(frame.Indent);
        }
    }

    /// <summary>Positions the writer for a scalar value and returns the indentation for block scalar content.</summary>
    /// <returns>Indentation for block scalar content.</returns>
    private int BeginScalar()
    {
        // A root scalar claims the single document root and uses the root content indent.
        if (depth == 0)
        {
            EnsureRootAvailable();
            return IndentSize;
        }

        ref var frame = ref frames[depth - 1];
        // Mapping values follow their key; sequence values receive a dash prefix.
        if (frame.IsMapping)
        {
            RequireKey(ref frame);
            frame.KeyPending = false;
            Write(' ');
        }
        // Sequence scalars begin a new item in the current sequence.
        else
        {
            StartEntry(ref frame);
            frame.Count++;
            Write("- ");
        }

        var contentIndent = frame.Indent + IndentSize;
        return contentIndent;
    }

    /// <summary>Terminates a scalar line and flushes a completed root when applicable.</summary>
    private void EndScalar()
    {
        WriteNewLine();
        // Flush a completed root scalar without forcing nested scalar writes to flush.
        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

    /// <summary>Claims the document root or throws if it was already written.</summary>
    private void EnsureRootAvailable()
    {
        // A writer instance represents one YAML document and accepts exactly one root.
        if (rootWritten)
        {
            throw new InvalidOperationException("A YAML document can only contain one root value.");
        }

        rootWritten = true;
    }

    /// <summary>Ensures a mapping has a pending key before writing its value.</summary>
    /// <param name="frame">Mapping state to check.</param>
    private static void RequireKey(ref Frame frame)
    {
        // Refuse to emit a mapping value without a key rather than producing malformed YAML.
        if (!frame.KeyPending)
        {
            throw new InvalidOperationException("A property name must be written before a mapping value.");
        }
    }

}
