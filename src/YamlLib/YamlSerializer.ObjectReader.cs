namespace YamlLib;

/// <summary>Contains the streaming object reader used by <see cref="YamlSerializer"/>.</summary>
public sealed partial class YamlSerializer
{
    /// <summary>Materializes CLR values directly from recorded parser events with per-document alias state.</summary>
    /// <remarks>Initializes a reader over a bounded recorded stream.</remarks>
    /// <param name="serializer">The owner supplying options and contracts.</param>
    /// <param name="recorder">The parser events and source text.</param>
    private partial struct ObjectReader(
        YamlSerializer serializer,
        YamlTokenRecorder recorder)
    {
        private readonly YamlSerializer serializer = serializer;
        private readonly YamlTypeCache cache = serializer.cache;
        private readonly YamlTokenRecorder recorder = recorder;
        private readonly YamlToken[] tokens = recorder.Tokens;
        private readonly int end = recorder.Count;
        private Dictionary<string, (int Token, object? Value, bool Complete)>? anchors;
        private int position;
        private int depth;

        public readonly int DocumentCount
        {
            get
            {
                int result1 = recorder.DocumentCount;
                return result1;
            }
        }

        private readonly int MaxDepth
        {
            get
            {
                int result2 = serializer.Options.MaxDepth;
                return result2;
            }
        }

        /// <summary>Reads the next document and clears aliases from the preceding document.</summary>
        /// <param name="info">The document's destination shape.</param>
        /// <returns>The materialized root, or null for an empty document.</returns>
        public object? ReadDocument(YamlTypeInfo info)
        {
            // Reading a root leaves position at the next document marker (or the end).
            position++;
            anchors?.Clear();
            var value = position < end && tokens[position].Kind != YamlTokenKind.DocumentStart ? Read(info) : null;
            return value;
        }

        /// <summary>Reads a value while registering anchors or resolving aliases.</summary>
        /// <param name="info">The destination conversion shape.</param>
        /// <returns>The converted value, or null.</returns>
        private object? Read(YamlTypeInfo info)
        {
            ref readonly var token = ref tokens[position];
            // Alias tokens reuse prior values rather than creating new anchor state.
            if (token.Kind == YamlTokenKind.Alias)
            {
                position++;
                var aliasValue = ResolveAlias(
                    recorder.Value(token),
                    info);
                return aliasValue;
            }

            // Ordinary nodes avoid anchor bookkeeping entirely.
            if (token.AnchorLength == 0)
            {
                var unanchoredValue = ReadCore(info);
                return unanchoredValue;
            }

            var anchor = recorder.Anchor(token).ToString();
            anchors ??= [with(StringComparer.Ordinal)];
            anchors[anchor] = (position, null, false);
            var anchoredValue = ReadCore(info);
            anchors[anchor] = (anchors[anchor].Token, anchoredValue, true);
            return anchoredValue;
        }

        /// <summary>Reuses an anchored value or rereads it when the destination type differs.</summary>
        /// <param name="name">The alias name without its prefix.</param>
        /// <param name="info">The requested destination shape.</param>
        /// <returns>The anchored converted value.</returns>
        private object? ResolveAlias(
            ReadOnlySpan<char> name,
            YamlTypeInfo info)
        {
#if NETSTANDARD2_0 || NETSTANDARD2_1
            // Older target frameworks require an allocated string as a dictionary key.
            if (anchors is null || !anchors.TryGetValue(
                name.ToString(),
                out var entry))
#else
            // Span lookup avoids allocating alias strings on newer target frameworks.
            if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(
                name,
                out var entry))
#endif
            {
                var aliasText = name.ToString();
                throw new YamlException($"Undefined alias '*{aliasText}'.");
            }

            // A self-reference cannot be materialized before its anchored value exists.
            if (!entry.Complete)
            {
                var aliasText = name.ToString();
                throw new YamlException($"Recursive alias '*{aliasText}' is not supported.");
            }

            // Reuse null or already-compatible values without rereading their source tokens.
            if (entry.Value is null || info.Type.IsInstanceOfType(entry.Value))
            {
                var compatibleValue = entry.Value;
                return compatibleValue;
            }

            // The anchored node was materialized as a different type; read it again for this target.
            var saved = position;
            position = entry.Token;
            var rereadValue = ReadCore(info);
            position = saved;
            return rereadValue;
        }

        /// <summary>Dispatches a non-alias value to its token-based conversion strategy.</summary>
        /// <param name="info">The destination conversion shape.</param>
        /// <returns>The converted value, or null.</returns>
        private object? ReadCore(YamlTypeInfo info)
        {
            ref readonly var token = ref tokens[position];
            switch (info.Kind)
            {
                case YamlTypeKind.Node:
                    {
                        var node = ReadNode(0);
                        var converted = info.Type.IsInstanceOfType(node)
                            ? node
                            : throw new YamlException($"Cannot convert {node.GetType().Name} to {info.Type.Name}.");
                        return converted;
                    }

                case YamlTypeKind.Untyped:
                    var untypedValue = ReadUntyped(0);
                    return untypedValue;
                case YamlTypeKind.Nullable:
                    // Nullable destinations accept explicit YAML null without conversion.
                    if (token.Kind == YamlTokenKind.Scalar && IsNull(token))
                    {
                        position++;
                        return null;
                    }

                    var nullableValue = Read(cache.GetElement(info));
                    return nullableValue;
            }

            // Scalar tokens are handled before collection depth and shape dispatch.
            if (token.Kind == YamlTokenKind.Scalar)
            {
                position++;
                var value = recorder.Value(token);
                // Convert according to a scalar contract when one was requested.
                if (info.Kind == YamlTypeKind.Scalar)
                {
                    var scalarValue = ConvertScalar(
                        info,
                        value,
                        token);
                    return scalarValue;
                }

                // Null values can target reference types even when no scalar converter is needed.
                if (IsNull(token))
                {
                    return null;
                }

                var scalarText = value.ToString();
                throw new YamlException($"Cannot convert scalar '{scalarText}' to {info.Type.Name}.");
            }

            // Collection-shaped input cannot satisfy a scalar destination contract.
            if (info.Kind == YamlTypeKind.Scalar)
            {
                throw new YamlException($"Expected a scalar for {info.Type.Name}.");
            }

            depth++;
            // Enforce nesting only when recursively reading collection or object shapes.
            if (depth > MaxDepth)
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

        /// <summary>Constructs a sequence with its registered insertion and completion delegates.</summary>
        /// <param name="info">The sequence conversion shape.</param>
        /// <returns>The completed collection.</returns>
        private object ReadCollection(YamlTypeInfo info)
        {
            Expect(
                YamlTokenKind.SequenceStart,
                info);
            // Abstract or otherwise nonconstructible collection types need a supported factory.
            if (info.Create is null)
            {
                throw new NotSupportedException($"Cannot create collection '{info.Type}'.");
            }

            var collection = info.Create();
            var element = cache.GetElement(info);
            while (tokens[position].Kind != YamlTokenKind.SequenceEnd)
            {
                info.Add!(
                    collection,
                    Read(element));
            }

            position++;
            var completed = info.Finish is null ? collection : info.Finish(collection);
            return completed;
        }

        /// <summary>Constructs a mapping and rejects duplicate converted keys.</summary>
        /// <param name="info">The dictionary conversion shape.</param>
        /// <returns>The populated dictionary.</returns>
        private object ReadDictionary(YamlTypeInfo info)
        {
            Expect(
                YamlTokenKind.MappingStart,
                info);
            // Dictionary population requires an instance factory from the resolved contract.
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
                // Preserve duplicate converted keys instead of overwriting an earlier value.
                if (!info.TryAdd!(
                    dictionary,
                    key,
                    Read(valueInfo)))
                {
                    var keyText = recorder.Value(tokens[keyToken]).ToString();
                    throw new YamlException($"Duplicate mapping key '{keyText}'.");
                }
            }

            position++;
            return dictionary;
        }

        /// <summary>Assigns mapping members or binds a reflection-selected constructor.</summary>
        /// <param name="info">The destination object contract.</param>
        /// <returns>The constructed and populated object.</returns>
        private object ReadObject(YamlTypeInfo info)
        {
            Expect(
                YamlTokenKind.MappingStart,
                info);
            var properties = info.Properties;
            ulong seenMask = 0;
            Span<bool> seen = properties.Length <= 64 ? default :
                properties.Length <= 256 ? stackalloc bool[properties.Length] : new bool[properties.Length];
            seen.Clear();
            object? instance = info.Create?.Invoke();
            object?[]? arguments = null;
            List<(YamlPropertyInfo, object?)>? deferred = null;
            // Constructor-bound types collect values until all mapping members have been read.
            if (instance is null)
            {
                arguments = info.ConstructorDefaults?.Clone() as object?[]
                    ?? throw new NotSupportedException($"Type '{info.Type}' has no usable constructor.");
            }

            var ignoreUnknown = serializer.Options.IgnoreUnknownProperties;
            while (tokens[position].Kind != YamlTokenKind.MappingEnd)
            {
                ref readonly var keyToken = ref tokens[position];
                // Object properties are named by scalar YAML keys only.
                if (keyToken.Kind != YamlTokenKind.Scalar)
                {
                    throw new YamlException($"Property names of {info.Type.Name} must be scalars.");
                }

                var key = recorder.Value(keyToken);
                position++;
#if NETSTANDARD2_0 || NETSTANDARD2_1
                // Older frameworks need a string for dictionary lookup.
                if (!info.PropertyLookup.TryGetValue(
                    key.ToString(),
                    out var property))
#else
                // Newer frameworks can resolve property names directly from the token span.
                if (!info.PropertyLookup.TryGetValue(
                    key,
                    out var property))
#endif
                {
                    // Unknown properties are either rejected or skipped as complete values.
                    if (!ignoreUnknown)
                    {
                        var keyText = key.ToString();
                        throw new YamlException($"Unknown property '{keyText}' on type {info.Type.Name}.");
                    }

                    Skip();
                    continue;
                }

                var bit = 1UL << property.Index;
                var duplicate = properties.Length <= 64 ? (seenMask & bit) != 0 : seen[property.Index];
                // Repeated assignment is rejected even when unknown keys are ignored.
                if (duplicate)
                {
                    var keyText = key.ToString();
                    throw new YamlException($"Duplicate property '{keyText}' on type {info.Type.Name}.");
                }

                // A bit mask is compact for common types; larger contracts use the stack/heap span.
                if (properties.Length <= 64)
                {
                    seenMask |= bit;
                }
                // Track larger contracts in their per-property seen buffer.
                else
                {
                    seen[property.Index] = true;
                }

                ref readonly var valueToken = ref tokens[position];
                // Generated scalar setters avoid general conversion for safe scalar values.
                if (instance is not null && property.SetScalar is { } setScalar &&
                    valueToken.Kind == YamlTokenKind.Scalar && valueToken.AnchorLength == 0 && valueToken.TagLength == 0 &&
                    setScalar(
                    instance,
                    recorder.Value(valueToken),
                    IsNull(valueToken)))
                {
                    position++;
                    continue;
                }
                var value = Read(cache.GetProperty(property));
                // Constructor values are assigned by parameter position after the object is created.
                if (arguments is not null && property.ConstructorParameter >= 0)
                {
                    arguments[property.ConstructorParameter] = value;
                }
                else if (property.Setter is null)
                {
                    // Reject read-only values that could not be supplied through the constructor.
                    var keyText = key.ToString();
                    throw new YamlException($"Property '{keyText}' on type {info.Type.Name} is read-only.");
                }
                else if (instance is not null)
                {
                    // Apply values immediately when an existing object can accept its setter.
                    property.Setter(
                        instance,
                        value);
                }
                // Defer post-construction setters until constructor-bound instances exist.
                else
                {
                    deferred ??= [];
                    deferred.Add((property, value));
                }
            }

            position++;
            // Finish constructor-bound objects only after all member values are collected.
            if (instance is null)
            {
                instance = info.Constructor!.Invoke(arguments);
                // Apply writable non-constructor members after construction.
                if (deferred is not null)
                {
                    foreach (var (property, value) in deferred)
                    {
                        property.Setter!(
                            instance,
                            value);
                    }
                }
            }

            return instance;
        }

        /// <summary>Reads a builtin untyped scalar, list or string-keyed dictionary.</summary>
        /// <param name="level">The current untyped nesting depth.</param>
        /// <returns>The materialized untyped value, or null.</returns>
        private object? ReadUntyped(int level)
        {
            ref readonly var token = ref tokens[position];
            switch (token.Kind)
            {
                case YamlTokenKind.Scalar:
                    position++;
                    var scalarValue = YamlScalarResolver.ResolveUntyped(
                    recorder.Value(token),
                    token.Style,
                    recorder.Tag(token));
                    return scalarValue;
                case YamlTokenKind.Alias:
                    position++;
                    var aliasValue = ResolveAlias(
                    recorder.Value(token),
                    cache.Get(typeof(object)));
                    return aliasValue;
            }

            // Untyped graph levels share the same configured cap as typed recursion.
            if (depth + level >= MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            var anchor = token.AnchorLength == 0 ? null : recorder.Anchor(token).ToString();
            var start = position;
            position++;
            object result;
            // Materialize a sequence only for sequence-start tokens; mappings use string keys below.
            if (token.Kind == YamlTokenKind.SequenceStart)
            {
                var list = new List<object?>();
                while (tokens[position].Kind != YamlTokenKind.SequenceEnd)
                {
                    list.Add(ReadUntypedChild(level));
                }

                result = list;
            }
            // All remaining collection tokens at this point are mapping starts.
            else
            {
                var map = new Dictionary<string, object?>(StringComparer.Ordinal);
                while (tokens[position].Kind != YamlTokenKind.MappingEnd)
                {
                    ref readonly var keyToken = ref tokens[position];
                    // Untyped dictionaries expose only scalar keys as strings.
                    if (keyToken.Kind != YamlTokenKind.Scalar)
                    {
                        throw new YamlException("Only scalar mapping keys are supported for untyped values.");
                    }

                    var key = recorder.Value(keyToken).ToString();
                    position++;
                    // Do not overwrite duplicate textual keys in untyped mappings.
                    if (!map.TryAdd(
                        key,
                        ReadUntypedChild(level)))
                    {
                        throw new YamlException($"Duplicate mapping key '{key}'.");
                    }
                }

                result = map;
            }

            position++;
            // Register an anchor after its full collection value is available for aliases.
            if (anchor is not null)
            {
                anchors ??= [with(StringComparer.Ordinal)];
                anchors[anchor] = (start, result, true);
            }

            return result;
        }

        /// <summary>Reads an untyped child with normal anchor and alias handling.</summary>
        /// <param name="level">The child's untyped nesting depth.</param>
        /// <returns>The child value, or null.</returns>
        private object? ReadUntypedChild(int level)
        {
            ref readonly var token = ref tokens[position];
            // Scalar anchors need registration around the scalar read just like collections.
            if (token.Kind == YamlTokenKind.Scalar && token.AnchorLength != 0)
            {
                var anchor = recorder.Anchor(token).ToString();
                var start = position;
                var value = ReadUntyped(level + 1);
                anchors ??= [with(StringComparer.Ordinal)];
                anchors[anchor] = (start, value, true);
                return value;
            }

            var child = ReadUntyped(level + 1);
            return child;
        }

        /// <summary>Materializes a builtin document-model node from parser events.</summary>
        /// <param name="level">The node nesting depth.</param>
        /// <returns>The constructed YAML node.</returns>
        private YamlNode ReadNode(int level)
        {
            ref readonly var token = ref tokens[position];
            // Resolve aliases from the active document rather than cloning their target.
            if (token.Kind == YamlTokenKind.Alias)
            {
                position++;
                var name = recorder.Value(token);
#if NETSTANDARD2_0 || NETSTANDARD2_1
                // Older targets resolve alias names through allocated dictionary keys.
                if (anchors is null || !anchors.TryGetValue(
                    name.ToString(),
                    out var entry) ||
#else
                // Newer targets use span lookup to avoid materializing alias text on success.
                if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(
                    name,
                    out var entry) ||
#endif
                    // Only aliases pointing at a YAML node satisfy the direct node path.
                    entry.Value is not YamlNode aliased)
                {
                    var aliasText = name.ToString();
                    throw new YamlException($"Undefined alias '*{aliasText}'.");
                }

                return aliased;
            }

            // Bound nested DOM construction even when recursive children use a separate level counter.
            if (depth + level >= MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            var start = position;
            position++;
            YamlNode node;
            switch (token.Kind)
            {
                case YamlTokenKind.Scalar:
                    node = new YamlScalar(
                    recorder.Value(token).ToString(),
                    token.Style);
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
                            // Reject duplicate scalar names before adding unchecked DOM entries.
                            if (key is YamlScalar scalar && mapping.ContainsKey(scalar.Value))
                            {
                                throw new YamlException($"Duplicate mapping key '{scalar.Value}'.");
                            }

                            mapping.AddUnchecked(
                            key,
                            value);
                        }

                        position++;
                        node = mapping;
                        break;
                    }
            }

            // Copy source tags only when the token explicitly carries one.
            if (token.TagLength != 0)
            {
                node.Tag = recorder.Tag(token).ToString();
            }

            // Register node anchors after construction so aliases reuse the completed node.
            if (token.AnchorLength != 0)
            {
                node.Anchor = recorder.Anchor(token).ToString();
                anchors ??= [with(StringComparer.Ordinal)];
                anchors[node.Anchor] = (start, node, true);
            }

            return node;
        }

        /// <summary>Skips a complete unknown value while maintaining the token cursor.</summary>
        private void Skip()
        {
            var nesting = 0;
            do
            {
                var tokenIndex = position;
                position++;
                var tokenKind = tokens[tokenIndex].Kind;
                switch (tokenKind)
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

        /// <summary>Checks that the current token has the required collection shape.</summary>
        /// <param name="kind">The expected token kind.</param>
        /// <param name="info">The destination contract used in failure diagnostics.</param>
        private void Expect(
            YamlTokenKind kind,
            YamlTypeInfo info)
        {
            // Fail at the current token rather than consuming a mismatched collection start.
            if (tokens[position].Kind != kind)
            {
                throw new YamlException(
                    $"Expected a {(kind == YamlTokenKind.SequenceStart ? "sequence" : "mapping")} for {info.Type.Name}.");
            }

            position++;
        }

        /// <summary>Recognizes a plain YAML null token.</summary>
        /// <param name="token">The scalar token to inspect.</param>
        /// <returns>True when the token represents null.</returns>
        private readonly bool IsNull(in YamlToken token)
        {
            bool result3 = YamlScalarResolver.IsNull(
                recorder.Value(token),
                token.Style,
                recorder.Tag(token));
            return result3;
        }

    }
}
