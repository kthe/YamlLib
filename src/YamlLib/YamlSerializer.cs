using System.Collections;
using System.Globalization;
using System.Text;

namespace YamlLib;

/// <summary>
/// Thread-safe YAML object serializer. Reuse instances because type metadata is cached per instance.
/// </summary>
public sealed partial class YamlSerializer
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly YamlTypeCache cache;

    /// <summary>Creates a serializer using <see cref="YamlSerializerOptions.Default"/>.</summary>
    public YamlSerializer()
        : this(YamlSerializerOptions.Default)
    {
    }

    /// <summary>Creates a serializer using the specified options.</summary>
    /// <param name="options">Options that control serialization and input limits.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is outside its supported range.</exception>
    public YamlSerializer(YamlSerializerOptions options)
    {
        YamlGuard.ThrowIfNull(options);
        YamlGuard.ThrowIfLessThan(
            options.MaxDepth,
            1);
        YamlGuard.ThrowIfGreaterThan(
            options.MaxDepth,
            YamlParser.MaximumMaxDepth);
        YamlGuard.ThrowIfLessThan(
            options.MaxInputLength,
            1);
        YamlGuard.ThrowIfLessThan(
            options.MaxAliasCount,
            1);
        Options = options;
        cache = new YamlTypeCache(options);
    }

    /// <summary>Gets the options used by this serializer.</summary>
    public YamlSerializerOptions Options
    {
        get;
    }

    /// <summary>Serializes a value using its compile-time type.</summary>
    /// <typeparam name="T">The value's compile-time type.</typeparam>
    /// <param name="value">Value to serialize.</param>
    /// <returns>A block-style YAML representation of <paramref name="value"/>.</returns>
    public string Serialize<T>(T value)
    {
        string result = Serialize(
            value,
            typeof(T));
        return result;
    }

    /// <summary>Serializes a value using the specified type contract.</summary>
    /// <param name="value">Value to serialize, or <see langword="null"/>.</param>
    /// <param name="type">Type used to select serialization metadata.</param>
    /// <returns>A block-style YAML representation.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">The type or one of its members is not supported.</exception>
    public string Serialize(
        object? value,
        Type type)
    {
        YamlGuard.ThrowIfNull(type);
        var writer = YamlWriter.RentStringWriter();
        try
        {
            Write(
                writer,
                value,
                type);
            var yaml = writer.ToString();
            return yaml;
        }
        finally
        {
            YamlWriter.ReturnStringWriter(writer);
        }
    }

    /// <summary>Serializes a value to a text writer.</summary>
    /// <typeparam name="T">The value's compile-time type.</typeparam>
    /// <param name="writer">Destination writer, which is flushed but left open.</param>
    /// <param name="value">Value to serialize.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    public void Serialize<T>(
        TextWriter writer,
        T value)
    {
        YamlGuard.ThrowIfNull(writer);
        using (var yaml = new YamlWriter(writer))
        {
            Write(
                yaml,
                value,
                typeof(T));
        }

        writer.Flush();
    }

    /// <summary>Serializes a value to an existing YAML writer.</summary>
    /// <typeparam name="T">The value's compile-time type.</typeparam>
    /// <param name="writer">Destination writer, which remains open.</param>
    /// <param name="value">Value to serialize.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    public void SerializeTo<T>(
        YamlWriter writer,
        T value)
    {
        YamlGuard.ThrowIfNull(writer);
        Write(
            writer,
            value,
            typeof(T));
    }

    /// <summary>Deserializes a single YAML document into a value of type <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The destination type.</typeparam>
    /// <param name="yaml">YAML text to deserialize.</param>
    /// <returns>The deserialized value. Empty streams or null documents return null only when <typeparamref name="T"/> can represent null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or contains multiple documents.</exception>
    /// <exception cref="NullReferenceException">An empty stream or empty document is converted to a non-nullable value type.</exception>
    public T? Deserialize<T>(string yaml)
    {
        T? result1 = (T?)Deserialize(
            yaml,
            typeof(T));
        return result1;
    }

    /// <summary>Deserializes a single YAML document from a text reader.</summary>
    /// <typeparam name="T">The destination type.</typeparam>
    /// <param name="reader">Input reader, which remains open after this method returns.</param>
    /// <returns>The deserialized value. Empty streams or null documents return null only when <typeparamref name="T"/> can represent null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or contains multiple documents.</exception>
    /// <exception cref="NullReferenceException">An empty stream or empty document is converted to a non-nullable value type.</exception>
    public T? Deserialize<T>(TextReader reader)
    {
        YamlGuard.ThrowIfNull(reader);
        var yaml = YamlTextReader.ReadAll(
            reader,
            Options.MaxInputLength);
        var value = Deserialize<T>(yaml);
        return value;
    }

    /// <summary>Deserializes a single YAML document into the specified type.</summary>
    /// <param name="yaml">YAML text to deserialize.</param>
    /// <param name="type">The destination type.</param>
    /// <returns>The deserialized value, or <see langword="null"/> for an empty stream or null document.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or contains multiple documents.</exception>
    /// <exception cref="NotSupportedException">The destination type or one of its members is not supported.</exception>
    public object? Deserialize(
        string yaml,
        Type type)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfNull(type);
        var recorder = Record(yaml);
        try
        {
            var reader = new ObjectReader(
                this,
                recorder);
            // A single-document API must reject extra roots rather than silently ignore them.
            if (reader.DocumentCount > 1)
            {
                throw new YamlException("Expected a single YAML document but found several; use DeserializeAll.");
            }

            var value = reader.DocumentCount == 0 ? null : reader.ReadDocument(cache.Get(type));
            return value;
        }
        finally
        {
            recorder.Release();
        }
    }

    /// <summary>Deserializes every document in a YAML stream.</summary>
    /// <typeparam name="T">The destination type for each document.</typeparam>
    /// <param name="yaml">YAML stream to deserialize.</param>
    /// <returns>The deserialized documents in their input order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The input is invalid or exceeds the configured limits.</exception>
    /// <exception cref="NullReferenceException">An empty document is converted to a non-nullable value type.</exception>
    public List<T?> DeserializeAll<T>(string yaml)
    {
        YamlGuard.ThrowIfNull(yaml);
        var recorder = Record(yaml);
        try
        {
            var reader = new ObjectReader(
                this,
                recorder);
            var info = cache.Get(typeof(T));
            var results = new List<T?>(reader.DocumentCount);
            for (var i = 0; i < reader.DocumentCount; i++)
            {
                results.Add((T?)reader.ReadDocument(info));
            }

            return results;
        }
        finally
        {
            recorder.Release();
        }
    }

    /// <summary>Reads and deserializes a YAML document from a UTF-8 encoded file.</summary>
    /// <typeparam name="T">The destination type.</typeparam>
    /// <param name="path">Path to the input file.</param>
    /// <returns>The deserialized value. Empty streams or null documents return null only when <typeparamref name="T"/> can represent null.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or consists only of white-space.</exception>
    /// <exception cref="IOException">An I/O error occurs while opening or reading the file.</exception>
    /// <exception cref="YamlException">The YAML is invalid or exceeds the configured limits.</exception>
    /// <exception cref="NullReferenceException">An empty stream or empty document is converted to a non-nullable value type.</exception>
    public T? ReadFile<T>(string path)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        using var reader = new StreamReader(
            path,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: true);
        var value = Deserialize<T>(reader);
        return value;
    }

    /// <summary>Asynchronously reads and deserializes a YAML document from a UTF-8 encoded file.</summary>
    /// <typeparam name="T">The destination type.</typeparam>
    /// <param name="path">Path to the input file.</param>
    /// <param name="cancellationToken">Token used to cancel the read.</param>
    /// <returns>A task containing the deserialized value. Empty streams or null documents return null only when <typeparamref name="T"/> can represent null.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or consists only of white-space.</exception>
    /// <exception cref="IOException">An I/O error occurs while opening or reading the file.</exception>
    /// <exception cref="YamlException">The YAML is invalid or exceeds the configured limits.</exception>
    /// <exception cref="NullReferenceException">An empty stream or empty document is converted to a non-nullable value type.</exception>
    public async Task<T?> ReadFileAsync<T>(
        string path,
        CancellationToken cancellationToken = default)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        using var reader = new StreamReader(
            path,
            Encoding.UTF8);
        var text = await YamlTextReader.ReadAllAsync(
            reader,
            Options.MaxInputLength,
            cancellationToken).ConfigureAwait(false);
        var value = Deserialize<T>(text);
        return value;
    }

    /// <summary>Serializes a value and writes it to a UTF-8 encoded file.</summary>
    /// <typeparam name="T">The value's compile-time type.</typeparam>
    /// <param name="path">Path to the output file, which is created or overwritten.</param>
    /// <param name="value">Value to serialize.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or consists only of white-space.</exception>
    /// <exception cref="IOException">An I/O error occurs while writing the file.</exception>
    public void WriteFile<T>(
        string path,
        T value)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(
            path,
            Serialize(value),
            Utf8NoBom);
    }

    /// <summary>Asynchronously serializes a value and writes it to a UTF-8 encoded file.</summary>
    /// <typeparam name="T">The value's compile-time type.</typeparam>
    /// <param name="path">Path to the output file, which is created or overwritten.</param>
    /// <param name="value">Value to serialize.</param>
    /// <param name="cancellationToken">Token used to cancel the write.</param>
    /// <returns>A task representing the write operation.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or consists only of white-space.</exception>
    /// <exception cref="IOException">An I/O error occurs while writing the file.</exception>
    public async Task WriteFileAsync<T>(
        string path,
        T value,
        CancellationToken cancellationToken = default)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        var text = Serialize(value);
#if NETSTANDARD2_0 || NETSTANDARD2_1
        var bytes = Utf8NoBom.GetBytes(text);
        using var stream = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            4096,
            useAsync: true);
#if NETSTANDARD2_0
        await stream.WriteAsync(
            bytes,
            0,
            bytes.Length,
            cancellationToken).ConfigureAwait(false);
#else
        await stream.WriteAsync(
            bytes,
            cancellationToken).ConfigureAwait(false);
#endif
#else
        await File.WriteAllTextAsync(
            path,
            text,
            Utf8NoBom,
            cancellationToken).ConfigureAwait(false);
#endif
    }

    /// <summary>Records bounded parser events and releases buffers if parsing fails.</summary>
    /// <param name="yaml">The input document stream.</param>
    /// <returns>A pooled token recorder whose buffers must be released by the caller.</returns>
    private YamlTokenRecorder Record(string yaml)
    {
        var recorder = new YamlTokenRecorder(
            yaml,
            Options.MaxAliasCount);
        try
        {
            YamlParser.Parse(
                yaml,
                ref recorder,
                maxDepth: (Options.MaxDepth * 2) + 8,
                maxInputLength: Options.MaxInputLength);
        }
        catch
        {
            recorder.Release();
            throw;
        }

        return recorder;
    }

    /// <summary>Starts writing at graph depth zero using the declared contract.</summary>
    /// <param name="writer">The destination YAML writer.</param>
    /// <param name="value">The root value, or null.</param>
    /// <param name="type">The declared root type.</param>
    private void Write(
        YamlWriter writer,
        object? value,
        Type type)
    {
        WriteValue(
            writer,
            value,
            cache.Get(type),
            0);
    }

    /// <summary>Reenters the common write pipeline from a generated member writer.</summary>
    /// <param name="writer">The active YAML writer.</param>
    /// <param name="value">The nested value, or null.</param>
    /// <param name="type">The declared member type.</param>
    /// <param name="depth">The nested value's graph depth.</param>
    internal void WriteGeneratedValue(
        YamlWriter writer,
        object? value,
        Type type,
        int depth)
    {
        WriteValue(
            writer,
            value,
            cache.Get(type),
            depth);
    }

    /// <summary>Writes a value with runtime-type dispatch and shared depth enforcement.</summary>
    /// <param name="writer">The destination YAML writer.</param>
    /// <param name="value">The value, or null.</param>
    /// <param name="info">The declared conversion shape.</param>
    /// <param name="depth">The current graph depth.</param>
    private void WriteValue(
        YamlWriter writer,
        object? value,
        YamlTypeInfo info,
        int depth)
    {
        // Null handling precedes runtime-type lookup because null has no runtime type.
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        // Runtime dispatch is needed only when the declared contract differs from the instance type.
        if (value.GetType() != info.Type)
        {
            info = cache.Get(value.GetType());
        }

        switch (info.Kind)
        {
            case YamlTypeKind.Scalar:
                WriteScalar(
                writer,
                value,
                info.Scalar);
                return;
            case YamlTypeKind.Node:
                ((YamlNode)value).WriteTo(writer);
                return;
            case YamlTypeKind.Untyped:
                writer.WriteStartMapping();
                writer.WriteEndMapping();
                return;
        }

        // Enforce limits only for recursive object/container shapes, not scalar leaves.
        if (depth >= Options.MaxDepth)
        {
            throw new YamlException($"The object graph exceeds the maximum depth of {Options.MaxDepth}; it may contain a cycle.");
        }

        switch (info.Kind)
        {
            case YamlTypeKind.Collection:
                {
                    var element = cache.GetElement(info);
                    writer.WriteStartSequence();
                    foreach (var item in (IEnumerable)value)
                    {
                        WriteValue(
                        writer,
                        item,
                        element,
                        depth + 1);
                    }

                    writer.WriteEndSequence();
                    return;
                }

            case YamlTypeKind.Dictionary:
                {
                    var element = cache.GetElement(info);
                    writer.WriteStartMapping();
                    foreach (var pair in (IEnumerable)value)
                    {
                        writer.WritePropertyName(FormatKey(info.KeyGetter!(pair)!));
                        WriteValue(
                        writer,
                        info.ValueGetter!(pair),
                        element,
                        depth + 1);
                    }

                    writer.WriteEndMapping();
                    return;
                }

            default:
                {
                    info.WriteObject!(
                    this,
                    writer,
                    value,
                    depth);
                    return;
                }
        }
    }

    /// <summary>Writes a compiled object member requiring general conversion.</summary>
    /// <param name="writer">The active YAML writer.</param>
    /// <param name="value">The member value, or null.</param>
    /// <param name="property">The options-adjusted member metadata.</param>
    /// <param name="depth">The containing object's graph depth.</param>
    internal void WriteProperty(
        YamlWriter writer,
        object? value,
        YamlPropertyInfo property,
        int depth)
    {
        // Omission applies only to null members and leaves non-null output unchanged.
        if (value is null && Options.OmitNullValues)
        {
            return;
        }

        writer.WritePropertyName(property.Name);
        WriteValue(
            writer,
            value,
            cache.GetProperty(property),
            depth + 1);
    }

    /// <summary>Formats a dictionary key using invariant culture where available.</summary>
    /// <param name="key">The non-null key value.</param>
    /// <returns>The mapping key text.</returns>
    private static string FormatKey(object key)
    {
        string result2 = key switch
        {
            string text => text,
            Enum => key.ToString()!,
            IFormattable formattable => formattable.ToString(
                null,
                CultureInfo.InvariantCulture),
            _ => key.ToString() ?? "",
        };
        return result2;
    }

    /// <summary>Writes a boxed scalar through the appropriate typed writer operation.</summary>
    /// <param name="writer">The active YAML writer.</param>
    /// <param name="value">The non-null scalar.</param>
    /// <param name="code">The scalar conversion discriminator.</param>
    private static void WriteScalar(
        YamlWriter writer,
        object value,
        ScalarCode code)
    {
        var invariant = CultureInfo.InvariantCulture;
        switch (code)
        {
            case ScalarCode.String:
                writer.WriteStringValue((string)value);
                break;
            case ScalarCode.Boolean:
                writer.WriteBooleanValue((bool)value);
                break;
            case ScalarCode.Char:
                writer.WriteStringValue([(char)value]);
                break;
            case ScalarCode.SByte:
                writer.WriteNumberValue((sbyte)value);
                break;
            case ScalarCode.Byte:
                writer.WriteNumberValue((byte)value);
                break;
            case ScalarCode.Int16:
                writer.WriteNumberValue((short)value);
                break;
            case ScalarCode.UInt16:
                writer.WriteNumberValue((ushort)value);
                break;
            case ScalarCode.Int32:
                writer.WriteNumberValue((int)value);
                break;
            case ScalarCode.UInt32:
                writer.WriteNumberValue((uint)value);
                break;
            case ScalarCode.Int64:
                writer.WriteNumberValue((long)value);
                break;
            case ScalarCode.UInt64:
                writer.WriteNumberValue((ulong)value);
                break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
            case ScalarCode.Int128:
                writer.WriteRawValue(((Int128)value).ToString(invariant));
                break;
            case ScalarCode.UInt128:
                writer.WriteRawValue(((UInt128)value).ToString(invariant));
                break;
            case ScalarCode.Half:
                writer.WriteNumberValue((float)(Half)value);
                break;
#endif
            case ScalarCode.Single:
                writer.WriteNumberValue((float)value);
                break;
            case ScalarCode.Double:
                writer.WriteNumberValue((double)value);
                break;
            case ScalarCode.Decimal:
                writer.WriteNumberValue((decimal)value);
                break;
            case ScalarCode.Enum:
                writer.WriteStringValue(value.ToString());
                break;
            case ScalarCode.Guid:
                writer.WriteStringValue(((Guid)value).ToString(
                    "D",
                    invariant));
                break;
            case ScalarCode.DateTime:
                writer.WriteStringValue(((DateTime)value).ToString(
                    "O",
                    invariant));
                break;
            case ScalarCode.DateTimeOffset:
                writer.WriteStringValue(((DateTimeOffset)value).ToString(
                    "O",
                    invariant));
                break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
            case ScalarCode.DateOnly:
                writer.WriteStringValue(((DateOnly)value).ToString(
                    "O",
                    invariant));
                break;
            case ScalarCode.TimeOnly:
                writer.WriteStringValue(((TimeOnly)value).ToString(
                    "O",
                    invariant));
                break;
#endif
            case ScalarCode.TimeSpan:
                writer.WriteStringValue(((TimeSpan)value).ToString(
                    "c",
                    invariant));
                break;
            case ScalarCode.Uri:
                writer.WriteStringValue(((Uri)value).OriginalString);
                break;
            default:
                writer.WriteStringValue(value.ToString());
                break;
        }
    }

}
