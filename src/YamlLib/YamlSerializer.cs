using System.Collections;
using System.Globalization;
using System.Text;

namespace YamlLib;

/// <summary>
/// Thread-safe, dependency-free YAML object serializer. Reuse instances: type metadata is cached per instance.
/// </summary>
public sealed class YamlSerializer
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly YamlTypeCache cache;

    public YamlSerializer()
        : this(YamlSerializerOptions.Default)
    {
    }

    public YamlSerializer(YamlSerializerOptions options)
    {
        YamlGuard.ThrowIfNull(options);
        YamlGuard.ThrowIfLessThan(options.MaxDepth, 1);
        YamlGuard.ThrowIfLessThan(options.MaxInputLength, 1);
        Options = options;
        cache = new YamlTypeCache(options);
    }

    public YamlSerializerOptions Options { get; }

    public string Serialize<T>(T value) => Serialize(value, typeof(T));

    public string Serialize(object? value, Type type)
    {
        YamlGuard.ThrowIfNull(type);
        var writer = YamlWriter.RentStringWriter();
        try
        {
            Write(writer, value, type);
            return writer.ToString();
        }
        finally
        {
            YamlWriter.ReturnStringWriter(writer);
        }
    }

    /// <summary>Writes YAML into <paramref name="writer"/>, which is flushed but left open.</summary>
    public void Serialize<T>(TextWriter writer, T value)
    {
        YamlGuard.ThrowIfNull(writer);
        using (var yaml = new YamlWriter(writer))
        {
            Write(yaml, value, typeof(T));
        }

        writer.Flush();
    }

    /// <summary>Writes a value to an existing <see cref="YamlWriter"/>.</summary>
    public void SerializeTo<T>(YamlWriter writer, T value)
    {
        YamlGuard.ThrowIfNull(writer);
        Write(writer, value, typeof(T));
    }

    public T? Deserialize<T>(string yaml) => (T?)Deserialize(yaml, typeof(T));

    public T? Deserialize<T>(TextReader reader)
    {
        YamlGuard.ThrowIfNull(reader);
        return Deserialize<T>(reader.ReadToEnd());
    }

    /// <summary>Deserializes a single-document stream. Returns null for an empty stream.</summary>
    public object? Deserialize(string yaml, Type type)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfNull(type);
        var recorder = Record(yaml);
        try
        {
            var reader = new ObjectReader(this, recorder);
            if (reader.DocumentCount > 1)
            {
                throw new YamlException("Expected a single YAML document but found several; use DeserializeAll.");
            }

            return reader.DocumentCount == 0 ? null : reader.ReadDocument(cache.Get(type));
        }
        finally
        {
            recorder.Release();
        }
    }

    /// <summary>Deserializes every document of a multi-document stream.</summary>
    public List<T?> DeserializeAll<T>(string yaml)
    {
        YamlGuard.ThrowIfNull(yaml);
        var recorder = Record(yaml);
        try
        {
            var reader = new ObjectReader(this, recorder);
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

    public T? ReadFile<T>(string path)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        return Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));
    }

    public async Task<T?> ReadFileAsync<T>(string path, CancellationToken cancellationToken = default)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
#if NETSTANDARD2_0 || NETSTANDARD2_1
        using var reader = new StreamReader(path, Encoding.UTF8);
        var buffer = new char[4096];
        var builder = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) != 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            builder.Append(buffer, 0, read);
        }
        var text = builder.ToString();
#else
        var text = await File.ReadAllTextAsync(path, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
#endif
        return Deserialize<T>(text);
    }

    public void WriteFile<T>(string path, T value)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(path, Serialize(value), Utf8NoBom);
    }

    public async Task WriteFileAsync<T>(string path, T value, CancellationToken cancellationToken = default)
    {
        YamlGuard.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        var text = Serialize(value);
#if NETSTANDARD2_0 || NETSTANDARD2_1
        var bytes = Utf8NoBom.GetBytes(text);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken).ConfigureAwait(false);
#else
        await File.WriteAllTextAsync(path, text, Utf8NoBom, cancellationToken).ConfigureAwait(false);
#endif
    }

    private YamlTokenRecorder Record(string yaml)
    {
        var recorder = new YamlTokenRecorder(yaml);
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

    private void Write(YamlWriter writer, object? value, Type type) => WriteValue(writer, value, cache.Get(type), 0);

    private void WriteValue(YamlWriter writer, object? value, YamlTypeInfo info, int depth)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        if (value.GetType() != info.Type)
        {
            info = cache.Get(value.GetType());
        }

        switch (info.Kind)
        {
            case YamlTypeKind.Scalar:
                WriteScalar(writer, value, info.Scalar);
                return;
            case YamlTypeKind.Node:
                ((YamlNode)value).WriteTo(writer);
                return;
            case YamlTypeKind.Untyped:
                writer.WriteStartMapping();
                writer.WriteEndMapping();
                return;
        }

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
                        WriteValue(writer, item, element, depth + 1);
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
                        WriteValue(writer, info.ValueGetter!(pair), element, depth + 1);
                    }

                    writer.WriteEndMapping();
                    return;
                }

            default:
                {
                    info.WriteObject!(this, writer, value, depth);
                    return;
                }
        }
    }

    // Called by the compiled object writer for members requiring general conversion.
    internal void WriteProperty(YamlWriter writer, object? value, YamlPropertyInfo property, int depth)
    {
        if (value is null && Options.OmitNullValues) return;
        writer.WritePropertyName(property.Name);
        WriteValue(writer, value, cache.GetProperty(property), depth + 1);
    }

    private static string FormatKey(object key) => key switch
    {
        string text => text,
        Enum => key.ToString()!,
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => key.ToString() ?? "",
    };

    private static void WriteScalar(YamlWriter writer, object value, ScalarCode code)
    {
        var invariant = CultureInfo.InvariantCulture;
        switch (code)
        {
            case ScalarCode.String: writer.WriteStringValue((string)value); break;
            case ScalarCode.Boolean: writer.WriteBooleanValue((bool)value); break;
            case ScalarCode.Char: writer.WriteStringValue([(char)value]); break;
            case ScalarCode.SByte: writer.WriteNumberValue((sbyte)value); break;
            case ScalarCode.Byte: writer.WriteNumberValue((byte)value); break;
            case ScalarCode.Int16: writer.WriteNumberValue((short)value); break;
            case ScalarCode.UInt16: writer.WriteNumberValue((ushort)value); break;
            case ScalarCode.Int32: writer.WriteNumberValue((int)value); break;
            case ScalarCode.UInt32: writer.WriteNumberValue((uint)value); break;
            case ScalarCode.Int64: writer.WriteNumberValue((long)value); break;
            case ScalarCode.UInt64: writer.WriteNumberValue((ulong)value); break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
            case ScalarCode.Int128: writer.WriteRawValue(((Int128)value).ToString(invariant)); break;
            case ScalarCode.UInt128: writer.WriteRawValue(((UInt128)value).ToString(invariant)); break;
            case ScalarCode.Half: writer.WriteNumberValue((float)(Half)value); break;
#endif
            case ScalarCode.Single: writer.WriteNumberValue((float)value); break;
            case ScalarCode.Double: writer.WriteNumberValue((double)value); break;
            case ScalarCode.Decimal: writer.WriteNumberValue((decimal)value); break;
            case ScalarCode.Enum: writer.WriteStringValue(value.ToString()); break;
            case ScalarCode.Guid: writer.WriteStringValue(((Guid)value).ToString("D", invariant)); break;
            case ScalarCode.DateTime: writer.WriteStringValue(((DateTime)value).ToString("O", invariant)); break;
            case ScalarCode.DateTimeOffset: writer.WriteStringValue(((DateTimeOffset)value).ToString("O", invariant)); break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
            case ScalarCode.DateOnly: writer.WriteStringValue(((DateOnly)value).ToString("O", invariant)); break;
            case ScalarCode.TimeOnly: writer.WriteStringValue(((TimeOnly)value).ToString("O", invariant)); break;
#endif
            case ScalarCode.TimeSpan: writer.WriteStringValue(((TimeSpan)value).ToString("c", invariant)); break;
            case ScalarCode.Uri: writer.WriteStringValue(((Uri)value).OriginalString); break;
            default: writer.WriteStringValue(value.ToString()); break;
        }
    }

    private struct ObjectReader
    {
        private readonly YamlSerializer serializer;
        private readonly YamlTypeCache cache;
        private readonly YamlTokenRecorder recorder;
        private readonly YamlToken[] tokens;
        private readonly int end;
        private Dictionary<string, (int Token, object? Value, bool Complete)>? anchors;
        private int position;
        private int depth;

        public ObjectReader(YamlSerializer serializer, YamlTokenRecorder recorder)
        {
            this.serializer = serializer;
            cache = serializer.cache;
            this.recorder = recorder;
            tokens = recorder.Tokens;
            end = recorder.Count;
        }

        public readonly int DocumentCount => recorder.DocumentCount;

        private int MaxDepth => serializer.Options.MaxDepth;

        public object? ReadDocument(YamlTypeInfo info)
        {
            // Reading a root leaves position at the next document marker (or the end).
            position++;
            anchors?.Clear();
            return position < end && tokens[position].Kind != YamlTokenKind.DocumentStart ? Read(info) : null;
        }

        private object? Read(YamlTypeInfo info)
        {
            ref readonly var token = ref tokens[position];
            if (token.Kind == YamlTokenKind.Alias)
            {
                position++;
                return ResolveAlias(recorder.Value(token), info);
            }

            if (token.AnchorLength == 0)
            {
                return ReadCore(info);
            }

            var anchor = recorder.Anchor(token).ToString();
            anchors ??= new(StringComparer.Ordinal);
            anchors[anchor] = (position, null, false);
            var value = ReadCore(info);
            anchors[anchor] = (anchors[anchor].Token, value, true);
            return value;
        }

        private object? ResolveAlias(ReadOnlySpan<char> name, YamlTypeInfo info)
        {
#if NETSTANDARD2_0 || NETSTANDARD2_1
            if (anchors is null || !anchors.TryGetValue(name.ToString(), out var entry))
#else
            if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var entry))
#endif
            {
                throw new YamlException($"Undefined alias '*{name.ToString()}'.");
            }

            if (!entry.Complete)
            {
                throw new YamlException($"Recursive alias '*{name.ToString()}' is not supported.");
            }

            if (entry.Value is null || info.Type.IsInstanceOfType(entry.Value))
            {
                return entry.Value;
            }

            // The anchored node was materialized as a different type; read it again for this target.
            var saved = position;
            position = entry.Token;
            var value = ReadCore(info);
            position = saved;
            return value;
        }

        private object? ReadCore(YamlTypeInfo info)
        {
            ref readonly var token = ref tokens[position];
            switch (info.Kind)
            {
                case YamlTypeKind.Node:
                    {
                        var node = ReadNode(0);
                        return info.Type.IsInstanceOfType(node)
                            ? node
                            : throw new YamlException($"Cannot convert {node.GetType().Name} to {info.Type.Name}.");
                    }

                case YamlTypeKind.Untyped:
                    return ReadUntyped(0);
                case YamlTypeKind.Nullable:
                    if (token.Kind == YamlTokenKind.Scalar && IsNull(token))
                    {
                        position++;
                        return null;
                    }

                    return Read(cache.GetElement(info));
            }

            if (token.Kind == YamlTokenKind.Scalar)
            {
                position++;
                var value = recorder.Value(token);
                if (info.Kind == YamlTypeKind.Scalar)
                {
                    return ConvertScalar(info, value, token);
                }

                return IsNull(token)
                    ? null
                    : throw new YamlException($"Cannot convert scalar '{value.ToString()}' to {info.Type.Name}.");
            }

            if (info.Kind == YamlTypeKind.Scalar)
            {
                throw new YamlException($"Expected a scalar for {info.Type.Name}.");
            }

            if (++depth > MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            var result = info.Kind switch
            {
                YamlTypeKind.Collection => ReadCollection(info),
                YamlTypeKind.Dictionary => ReadDictionary(info),
                _ => ReadObject(info),
            };
            depth--;
            return result;
        }

        private object ReadCollection(YamlTypeInfo info)
        {
            Expect(YamlTokenKind.SequenceStart, info);
            if (info.Create is null)
            {
                throw new NotSupportedException($"Cannot create collection '{info.Type}'.");
            }

            var collection = info.Create();
            var element = cache.GetElement(info);
            while (tokens[position].Kind != YamlTokenKind.SequenceEnd)
            {
                info.Add!(collection, Read(element));
            }

            position++;
            return info.Finish is null ? collection : info.Finish(collection);
        }

        private object ReadDictionary(YamlTypeInfo info)
        {
            Expect(YamlTokenKind.MappingStart, info);
            if (info.Create is null)
            {
                throw new NotSupportedException($"Cannot create dictionary '{info.Type}'.");
            }

            var dictionary = info.Create();
            var keyInfo = cache.GetKey(info);
            var valueInfo = cache.GetElement(info);
            while (tokens[position].Kind != YamlTokenKind.MappingEnd)
            {
                var keyToken = position;
                var key = Read(keyInfo) ?? throw new YamlException("Dictionary keys cannot be null.");
                if (!info.TryAdd!(dictionary, key, Read(valueInfo)))
                {
                    throw new YamlException($"Duplicate mapping key '{recorder.Value(tokens[keyToken]).ToString()}'.");
                }
            }

            position++;
            return dictionary;
        }

        private object ReadObject(YamlTypeInfo info)
        {
            Expect(YamlTokenKind.MappingStart, info);
            var properties = info.Properties;
            ulong seenMask = 0;
            Span<bool> seen = properties.Length <= 64 ? default :
                properties.Length <= 256 ? stackalloc bool[properties.Length] : new bool[properties.Length];
            seen.Clear();
            object? instance = info.Create?.Invoke();
            object?[]? arguments = null;
            List<(YamlPropertyInfo, object?)>? deferred = null;
            if (instance is null)
            {
                arguments = info.ConstructorDefaults?.Clone() as object?[]
                    ?? throw new NotSupportedException($"Type '{info.Type}' has no usable constructor.");
            }

            var ignoreUnknown = serializer.Options.IgnoreUnknownProperties;
            while (tokens[position].Kind != YamlTokenKind.MappingEnd)
            {
                ref readonly var keyToken = ref tokens[position];
                if (keyToken.Kind != YamlTokenKind.Scalar)
                {
                    throw new YamlException($"Property names of {info.Type.Name} must be scalars.");
                }

                var key = recorder.Value(keyToken);
                position++;
#if NETSTANDARD2_0 || NETSTANDARD2_1
                if (!info.PropertyLookup.TryGetValue(key.ToString(), out var property))
#else
                if (!info.PropertyLookup.TryGetValue(key, out var property))
#endif
                {
                    if (!ignoreUnknown)
                    {
                        throw new YamlException($"Unknown property '{key.ToString()}' on type {info.Type.Name}.");
                    }

                    Skip();
                    continue;
                }

                var bit = 1UL << property.Index;
                var duplicate = properties.Length <= 64 ? (seenMask & bit) != 0 : seen[property.Index];
                if (duplicate)
                {
                    throw new YamlException($"Duplicate property '{key.ToString()}' on type {info.Type.Name}.");
                }

                if (properties.Length <= 64) seenMask |= bit;
                else seen[property.Index] = true;
                ref readonly var valueToken = ref tokens[position];
                if (instance is not null && property.SetScalar is { } setScalar &&
                    valueToken.Kind == YamlTokenKind.Scalar && valueToken.AnchorLength == 0 && valueToken.TagLength == 0 &&
                    setScalar(instance, recorder.Value(valueToken), IsNull(valueToken)))
                {
                    position++;
                    continue;
                }
                var value = Read(cache.GetProperty(property));
                if (arguments is not null && property.ConstructorParameter >= 0)
                {
                    arguments[property.ConstructorParameter] = value;
                }
                else if (property.Setter is null)
                {
                    throw new YamlException($"Property '{key.ToString()}' on type {info.Type.Name} is read-only.");
                }
                else if (instance is not null)
                {
                    property.Setter(instance, value);
                }
                else
                {
                    (deferred ??= []).Add((property, value));
                }
            }

            position++;
            if (instance is null)
            {
                instance = info.Constructor!.Invoke(arguments);
                if (deferred is not null)
                {
                    foreach (var (property, value) in deferred)
                    {
                        property.Setter!(instance, value);
                    }
                }
            }

            return instance;
        }

        private object? ReadUntyped(int level)
        {
            ref readonly var token = ref tokens[position];
            switch (token.Kind)
            {
                case YamlTokenKind.Scalar:
                    position++;
                    return YamlScalarResolver.ResolveUntyped(recorder.Value(token), token.Style, recorder.Tag(token));
                case YamlTokenKind.Alias:
                    position++;
                    return ResolveAlias(recorder.Value(token), cache.Get(typeof(object)));
            }

            if (depth + level >= MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            var anchor = token.AnchorLength == 0 ? null : recorder.Anchor(token).ToString();
            var start = position++;
            object result;
            if (token.Kind == YamlTokenKind.SequenceStart)
            {
                var list = new List<object?>();
                while (tokens[position].Kind != YamlTokenKind.SequenceEnd)
                {
                    list.Add(ReadUntypedChild(level));
                }

                result = list;
            }
            else
            {
                var map = new Dictionary<string, object?>(StringComparer.Ordinal);
                while (tokens[position].Kind != YamlTokenKind.MappingEnd)
                {
                    ref readonly var keyToken = ref tokens[position];
                    if (keyToken.Kind != YamlTokenKind.Scalar)
                    {
                        throw new YamlException("Only scalar mapping keys are supported for untyped values.");
                    }

                    var key = recorder.Value(keyToken).ToString();
                    position++;
                    if (!map.TryAdd(key, ReadUntypedChild(level)))
                    {
                        throw new YamlException($"Duplicate mapping key '{key}'.");
                    }
                }

                result = map;
            }

            position++;
            if (anchor is not null)
            {
                anchors ??= new(StringComparer.Ordinal);
                anchors[anchor] = (start, result, true);
            }

            return result;
        }

        private object? ReadUntypedChild(int level)
        {
            ref readonly var token = ref tokens[position];
            if (token.Kind == YamlTokenKind.Scalar && token.AnchorLength != 0)
            {
                var anchor = recorder.Anchor(token).ToString();
                var start = position;
                var value = ReadUntyped(level + 1);
                anchors ??= new(StringComparer.Ordinal);
                anchors[anchor] = (start, value, true);
                return value;
            }

            return ReadUntyped(level + 1);
        }

        private YamlNode ReadNode(int level)
        {
            ref readonly var token = ref tokens[position];
            if (token.Kind == YamlTokenKind.Alias)
            {
                position++;
                var name = recorder.Value(token);
#if NETSTANDARD2_0 || NETSTANDARD2_1
                if (anchors is null || !anchors.TryGetValue(name.ToString(), out var entry) ||
#else
                if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var entry) ||
#endif
                    entry.Value is not YamlNode aliased)
                {
                    throw new YamlException($"Undefined alias '*{name.ToString()}'.");
                }

                return aliased;
            }

            if (depth + level >= MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            var start = position++;
            YamlNode node;
            switch (token.Kind)
            {
                case YamlTokenKind.Scalar:
                    node = new YamlScalar(recorder.Value(token).ToString(), token.Style);
                    break;
                case YamlTokenKind.SequenceStart:
                    {
                        var sequence = new YamlSequence();
                        while (tokens[position].Kind != YamlTokenKind.SequenceEnd)
                        {
                            sequence.Add(ReadNode(level + 1));
                        }

                        position++;
                        node = sequence;
                        break;
                    }

                default:
                    {
                        var mapping = new YamlMapping();
                        while (tokens[position].Kind != YamlTokenKind.MappingEnd)
                        {
                            var key = ReadNode(level + 1);
                            var value = ReadNode(level + 1);
                            if (key is YamlScalar scalar && mapping.ContainsKey(scalar.Value))
                            {
                                throw new YamlException($"Duplicate mapping key '{scalar.Value}'.");
                            }

                            mapping.AddUnchecked(key, value);
                        }

                        position++;
                        node = mapping;
                        break;
                    }
            }

            if (token.TagLength != 0)
            {
                node.Tag = recorder.Tag(token).ToString();
            }

            if (token.AnchorLength != 0)
            {
                node.Anchor = recorder.Anchor(token).ToString();
                anchors ??= new(StringComparer.Ordinal);
                anchors[node.Anchor] = (start, node, true);
            }

            return node;
        }

        private void Skip()
        {
            var nesting = 0;
            do
            {
                switch (tokens[position++].Kind)
                {
                    case YamlTokenKind.MappingStart or YamlTokenKind.SequenceStart:
                        nesting++;
                        break;
                    case YamlTokenKind.MappingEnd or YamlTokenKind.SequenceEnd:
                        nesting--;
                        break;
                }
            }
            while (nesting > 0);
        }

        private void Expect(YamlTokenKind kind, YamlTypeInfo info)
        {
            if (tokens[position].Kind != kind)
            {
                throw new YamlException(
                    $"Expected a {(kind == YamlTokenKind.SequenceStart ? "sequence" : "mapping")} for {info.Type.Name}.");
            }

            position++;
        }

        private bool IsNull(in YamlToken token) =>
            YamlScalarResolver.IsNull(recorder.Value(token), token.Style, recorder.Tag(token));

        private object? ConvertScalar(YamlTypeInfo info, ReadOnlySpan<char> value, in YamlToken token)
        {
            var code = info.Scalar;
            if (code is ScalarCode.String or ScalarCode.Uri or ScalarCode.Version && IsNull(token))
            {
                return null;
            }

            var invariant = CultureInfo.InvariantCulture;
            switch (code)
            {
                case ScalarCode.String:
                    return value.ToString();
                case ScalarCode.Boolean:
                    if (YamlScalarResolver.TryParseBoolean(value, out var boolean))
                    {
                        return boolean;
                    }

                    break;
                case ScalarCode.Char:
                    if (value.Length == 1)
                    {
                        return value[0];
                    }

                    break;
                case ScalarCode.SByte or ScalarCode.Byte or ScalarCode.Int16 or ScalarCode.UInt16 or ScalarCode.Int32 or
                    ScalarCode.UInt32 or ScalarCode.Int64:
                    if (YamlScalarResolver.TryParseInt64(value, out var integer))
                    {
                        try
                        {
                            return code switch
                            {
                                ScalarCode.SByte => checked((sbyte)integer),
                                ScalarCode.Byte => checked((byte)integer),
                                ScalarCode.Int16 => checked((short)integer),
                                ScalarCode.UInt16 => checked((ushort)integer),
                                ScalarCode.Int32 => checked((int)integer),
                                ScalarCode.UInt32 => checked((uint)integer),
                                _ => (object)integer,
                            };
                        }
                        catch (OverflowException)
                        {
                        }
                    }

                    break;
                case ScalarCode.UInt64:
                    if (YamlScalarResolver.TryParseUInt64(value, out var unsigned))
                    {
                        return unsigned;
                    }

                    break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                case ScalarCode.Int128:
                    if (Int128.TryParse(value, NumberStyles.AllowLeadingSign, invariant, out var int128))
                    {
                        return int128;
                    }

                    break;
                case ScalarCode.UInt128:
                    if (UInt128.TryParse(value, NumberStyles.None, invariant, out var uint128))
                    {
                        return uint128;
                    }

                    break;
#endif
#if NETSTANDARD2_0 || NETSTANDARD2_1
                case ScalarCode.Single or ScalarCode.Double:
#else
                case ScalarCode.Half or ScalarCode.Single or ScalarCode.Double:
#endif
                    if (YamlScalarResolver.TryParseDouble(value, out var number))
                    {
                        return code switch
                        {
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                            ScalarCode.Half => (Half)number,
#endif
                            ScalarCode.Single => (float)number,
                            _ => (object)number,
                        };
                    }

                    break;
                case ScalarCode.Decimal:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (decimal.TryParse(value.ToString(), NumberStyles.Float, invariant, out var dec))
#else
                    if (decimal.TryParse(value, NumberStyles.Float, invariant, out var dec))
#endif
                    {
                        return dec;
                    }

                    break;
                case ScalarCode.Enum:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (NetStandardCompat.TryParseEnum(info.Type, value, out var enumValue))
#else
                    if (Enum.TryParse(info.Type, value, ignoreCase: true, out var enumValue))
#endif
                    {
                        return enumValue;
                    }

                    break;
                case ScalarCode.Guid:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (Guid.TryParse(value.ToString(), out var guid))
#else
                    if (Guid.TryParse(value, out var guid))
#endif
                    {
                        return guid;
                    }

                    break;
                case ScalarCode.DateTime:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (DateTime.TryParse(value.ToString(), invariant, DateTimeStyles.RoundtripKind, out var dateTime))
#else
                    if (DateTime.TryParse(value, invariant, DateTimeStyles.RoundtripKind, out var dateTime))
#endif
                    {
                        return dateTime;
                    }

                    break;
                case ScalarCode.DateTimeOffset:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (DateTimeOffset.TryParse(value.ToString(), invariant, DateTimeStyles.None, out var offset))
#else
                    if (DateTimeOffset.TryParse(value, invariant, DateTimeStyles.None, out var offset))
#endif
                    {
                        return offset;
                    }

                    break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                case ScalarCode.DateOnly:
                    if (DateOnly.TryParse(value, invariant, out var date))
                    {
                        return date;
                    }

                    break;
                case ScalarCode.TimeOnly:
                    if (TimeOnly.TryParse(value, invariant, out var time))
                    {
                        return time;
                    }

                    break;
#endif
                case ScalarCode.TimeSpan:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (TimeSpan.TryParse(value.ToString(), invariant, out var span))
#else
                    if (TimeSpan.TryParse(value, invariant, out var span))
#endif
                    {
                        return span;
                    }

                    break;
                case ScalarCode.Uri:
                    if (Uri.TryCreate(value.ToString(), UriKind.RelativeOrAbsolute, out var uri))
                    {
                        return uri;
                    }

                    break;
                case ScalarCode.Version:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    if (Version.TryParse(value.ToString(), out var version))
#else
                    if (Version.TryParse(value, out var version))
#endif
                    {
                        return version;
                    }

                    break;
            }

            throw new YamlException($"Cannot convert '{value.ToString()}' to {info.Type.Name}.");
        }
    }
}
