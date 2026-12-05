using System.Buffers;
using System.Globalization;

namespace YamlLib;

/// <summary>
/// Flattens a YAML document into <c>Microsoft.Extensions.Configuration</c> style keys
/// (<c>Section:Child:0</c>). Scalar text is preserved verbatim; null scalars and empty collections map to null.
/// </summary>
public static class YamlFlattener
{
    /// <summary>Maximum nesting depth accepted while flattening a document.</summary>
    public const int MaxDepth = 64;

    /// <summary>Default maximum number of UTF-16 characters accepted from the input.</summary>
    public const int DefaultMaxInputLength = 4 * 1024 * 1024;

    /// <summary>Reads and flattens a single YAML document from a text reader.</summary>
    /// <param name="reader">Input reader, which remains open after this method returns.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to read.</param>
    /// <returns>Configuration-style keys and their scalar text values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The input exceeds <paramref name="maxInputLength"/>.</exception>
    /// <exception cref="FormatException">The YAML is invalid or cannot be represented as configuration.</exception>
    public static Dictionary<string, string?> Flatten(
        TextReader reader,
        int maxInputLength = DefaultMaxInputLength)
    {
        YamlGuard.ThrowIfNull(reader);
        Dictionary<string, string?> result = Flatten(
            YamlTextReader.ReadAll(
                reader,
                maxInputLength),
            maxInputLength);
        return result;
    }

    /// <summary>Flattens a single YAML document into configuration-style keys.</summary>
    /// <param name="yaml">YAML text to flatten.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <returns>Configuration-style keys and their scalar text values.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxInputLength"/> is less than one.</exception>
    /// <exception cref="FormatException">The YAML is invalid or cannot be represented as configuration.</exception>
    public static Dictionary<string, string?> Flatten(
        string yaml,
        int maxInputLength = DefaultMaxInputLength)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(
            maxInputLength,
            1);
        var handler = new FlattenHandler();
        try
        {
            YamlParser.Parse(
                yaml,
                ref handler,
                maxDepth: (MaxDepth * 2) + 8,
                maxInputLength: maxInputLength);
            Dictionary<string, string?> result1 = handler.Data;
            return result1;
        }
        catch (YamlException ex)
        {
            throw new FormatException(
                ex.Message,
                ex);
        }
        finally
        {
            handler.Release();
        }
    }

    /// <summary>Tracks the current container and its position in the flattened path.</summary>
    private struct Frame
    {
        public bool IsMapping;
        public bool ExpectingKey;
        public int PrefixLength;
        public int Count;
    }

    /// <summary>Builds configuration entries from a stream of YAML events.</summary>
    private struct FlattenHandler : IYamlEventHandler
    {
        private readonly Dictionary<string, string?> data;
        private readonly HashSet<string> containers;
        private Frame[] frames;
        private int depth;
        private char[] path;
        private int pathLength;
        private int documents;

        /// <summary>Initializes the case-insensitive key stores and path buffer.</summary>
        public FlattenHandler()
        {
            data = [with(StringComparer.OrdinalIgnoreCase)];
            containers = [with(StringComparer.OrdinalIgnoreCase)];
            frames = new Frame[8];
            path = ArrayPool<char>.Shared.Rent(256);
        }

        /// <summary>Gets the accumulated configuration entries.</summary>
        public readonly Dictionary<string, string?> Data
        {
            get
            {
                return data;
            }
        }

        /// <summary>Returns the rented path buffer.</summary>
        public void Release()
        {
            // The empty marker prevents returning an already-released pooled buffer.
            if (path.Length != 0)
            {
                ArrayPool<char>.Shared.Return(
                    path,
                    clearArray: true);
                path = [];
            }
        }

        /// <inheritdoc/>
        public void OnDocumentStart()
        {
            documents++;

            // Configuration has one key space and must not merge separate YAML documents implicitly.
            if (documents > 1)
            {
                throw new YamlException("Configuration files must contain a single YAML document.");
            }
        }

        /// <inheritdoc/>
        public readonly void OnDocumentEnd()
        {
        }

        /// <inheritdoc/>
        public void OnMappingStart(
            ReadOnlySpan<char> anchor,
            ReadOnlySpan<char> tag,
            bool isFlow)
        {
            Push(isMapping: true);
        }

        /// <inheritdoc/>
        public void OnSequenceStart(
            ReadOnlySpan<char> anchor,
            ReadOnlySpan<char> tag,
            bool isFlow)
        {
            Push(isMapping: false);
        }

        /// <inheritdoc/>
        public void OnMappingEnd()
        {
            Pop();
        }

        /// <inheritdoc/>
        public void OnSequenceEnd()
        {
            Pop();
        }

        /// <inheritdoc/>
        public void OnScalar(
            ReadOnlySpan<char> value,
            YamlScalarStyle style,
            ReadOnlySpan<char> anchor,
            ReadOnlySpan<char> tag)
        {
            // A scalar root can represent only an empty/null configuration document.
            if (depth == 0)
            {
                // Non-null root scalars cannot supply configuration section names.
                if (!YamlScalarResolver.IsNull(
                    value,
                    style,
                    tag))
                {
                    throw new YamlException("The root of a configuration file must be a mapping.");
                }

                return;
            }

            ref var frame = ref frames[depth - 1];
            // Mapping keys extend the path; they are not values to enter into the configuration store.
            if (frame.IsMapping && frame.ExpectingKey)
            {
                SetKey(
                    ref frame,
                    value);
                return;
            }

            BeginValue(ref frame);
            var key = path.AsSpan(
                0,
                pathLength);
#if NETSTANDARD2_0 || NETSTANDARD2_1
            var keyText = key.ToString();
            // Scalar and container paths must share the same duplicate-key namespace.
            if (containers.Contains(keyText) ||
                !data.TryAdd(
                keyText,
                YamlScalarResolver.IsNull(
                    value,
                    style,
                    tag) ? null : value.ToString()))
#else
            // Scalar and container paths must share the same duplicate-key namespace.
            if (containers.GetAlternateLookup<ReadOnlySpan<char>>().Contains(key) ||
                !data.GetAlternateLookup<ReadOnlySpan<char>>().TryAdd(
                key,
                YamlScalarResolver.IsNull(
                    value,
                    style,
                    tag) ? null : value.ToString()))
#endif
            {
                throw Duplicate();
            }
        }

        /// <inheritdoc/>
        public readonly void OnAlias(ReadOnlySpan<char> name)
        {
            throw new YamlException("Aliases are not supported in configuration files.");
        }

        /// <summary>Begins a container, validating its position, path, and nesting depth.</summary>
        /// <param name="isMapping">Whether the container is a mapping rather than a sequence.</param>
        private void Push(bool isMapping)
        {
            // Nested containers first complete their parent value and inherit its path.
            if (depth > 0)
            {
                ref var parent = ref frames[depth - 1];
                // Configuration cannot encode a collection as a section-key segment.
                if (parent.IsMapping && parent.ExpectingKey)
                {
                    throw new YamlException("Configuration keys must be scalars.");
                }

                BeginValue(ref parent);
                var key = path.AsSpan(
                    0,
                    pathLength);
#if NETSTANDARD2_0 || NETSTANDARD2_1
                var keyText = key.ToString();
                // A container must not overwrite an existing scalar or container at the same path.
                if (containers.Contains(keyText) || data.ContainsKey(keyText))
                {
                    throw Duplicate();
                }

                containers.Add(keyText);
#else
                var lookup = containers.GetAlternateLookup<ReadOnlySpan<char>>();
                // A container must not overwrite an existing scalar or container at the same path.
                if (lookup.Contains(key) || data.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey(key))
                {
                    throw Duplicate();
                }

                lookup.Add(key);
#endif
            }
            // Only mappings provide the named sections required at the configuration root.
            else if (!isMapping)
            {
                throw new YamlException("The root of a configuration file must be a mapping.");
            }

            // Bound recursive configuration paths before growing their frame storage.
            if (depth == MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            // Grow only when the next valid frame cannot fit in the current array.
            if (depth == frames.Length)
            {
                Array.Resize(
                    ref frames,
                    depth * 2);
            }

            frames[depth] = new Frame
            {
                IsMapping = isMapping,
                ExpectingKey = true,
                PrefixLength = pathLength
            };
            depth++;
        }

        /// <summary>Ends a container and records a null entry for an empty nested collection.</summary>
        private void Pop()
        {
            depth--;
            ref var frame = ref frames[depth];
            pathLength = frame.PrefixLength;
            if (frame.Count == 0 && depth > 0)
            {
                // Empty collections are surfaced as null so binding can see the key exists.
                data[new string(
                        path,
                        0,
                        pathLength)] = null;
            }
        }

        /// <summary>Validates a mapping key and appends it to the current path.</summary>
        /// <param name="frame">Current mapping frame.</param>
        /// <param name="key">Scalar key text.</param>
        private void SetKey(
            ref Frame frame,
            ReadOnlySpan<char> key)
        {
            // Empty segments would collapse distinct configuration paths.
            if (key.IsEmpty)
            {
                throw new YamlException("Configuration keys cannot be empty.");
            }

            // Colons are reserved as flattened path separators and cannot be literal key content.
            if (key.Contains(':'))
            {
                var keyText = key.ToString();
                throw new YamlException($"Configuration key '{keyText}' cannot contain ':'.");
            }

            // Merge keys require alias semantics that configuration flattening intentionally rejects.
            if (key is "<<")
            {
                throw new YamlException("Merge keys are not supported in configuration files.");
            }

            pathLength = frame.PrefixLength;
            AppendSegment(key);
            frame.ExpectingKey = false;
        }

        /// <summary>Advances the parent container and appends the index for a sequence value.</summary>
        /// <param name="frame">Parent container frame.</param>
        private void BeginValue(ref Frame frame)
        {
            frame.Count++;
            // Mapping values restore key expectation; sequence values instead append their numeric index.
            if (frame.IsMapping)
            {
                frame.ExpectingKey = true;
                return;
            }

            Span<char> digits = stackalloc char[11];
            (frame.Count - 1).TryFormat(
                digits,
                out var written,
                default,
                CultureInfo.InvariantCulture);
            pathLength = frame.PrefixLength;
            AppendSegment(digits[..written]);
        }

        /// <summary>Appends a colon-separated segment, growing the pooled path buffer as needed.</summary>
        /// <param name="segment">Key or index segment to append.</param>
        private void AppendSegment(ReadOnlySpan<char> segment)
        {
            var needed = pathLength + segment.Length + 1;
            // Preserve the live prefix before replacing the pooled path storage.
            if (needed > path.Length)
            {
                var next = ArrayPool<char>.Shared.Rent(needed * 2);
                path.AsSpan(
                    0,
                    pathLength).CopyTo(next);
                ArrayPool<char>.Shared.Return(
                    path,
                    clearArray: true);
                path = next;
            }

            // Only nested segments need a separator; a leading colon would create an empty root segment.
            if (pathLength > 0)
            {
                path[pathLength] = ':';
                pathLength++;
            }

            segment.CopyTo(path.AsSpan(pathLength));
            pathLength += segment.Length;
        }

        /// <summary>Creates an exception identifying the current duplicate configuration path.</summary>
        /// <returns>The duplicate-key exception.</returns>
        private readonly YamlException Duplicate()
        {
            YamlException result2 = new($"Duplicate configuration key '{new string(
                    path,
                    0,
                    pathLength)}'.");
            return result2;
        }
    }
}
