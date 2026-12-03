using System.Buffers;
using System.Globalization;

namespace YamlLib;

/// <summary>
/// Flattens a YAML document into <c>Microsoft.Extensions.Configuration</c> style keys
/// (<c>Section:Child:0</c>). Scalar text is preserved verbatim; null scalars and empty collections map to null.
/// </summary>
public static class YamlFlattener
{
    public const int MaxDepth = 64;
    public const int DefaultMaxInputLength = 4 * 1024 * 1024;

    /// <summary>Reads up to the configured limit from the reader (which is left open) and flattens it.</summary>
    public static Dictionary<string, string?> Flatten(
        TextReader reader,
        int maxInputLength = DefaultMaxInputLength)
    {
        YamlGuard.ThrowIfNull(reader);
        return Flatten(YamlTextReader.ReadAll(reader, maxInputLength), maxInputLength);
    }

    /// <exception cref="FormatException">The YAML is invalid or cannot be represented as configuration.</exception>
    public static Dictionary<string, string?> Flatten(
        string yaml,
        int maxInputLength = DefaultMaxInputLength)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(maxInputLength, 1);
        var handler = new FlattenHandler();
        try
        {
            YamlParser.Parse(
                yaml,
                ref handler,
                maxDepth: (MaxDepth * 2) + 8,
                maxInputLength: maxInputLength);
            return handler.Data;
        }
        catch (YamlException ex)
        {
            throw new FormatException(ex.Message, ex);
        }
        finally
        {
            handler.Release();
        }
    }

    private struct Frame
    {
        public bool IsMapping;
        public bool ExpectingKey;
        public int PrefixLength;
        public int Count;
    }

    private struct FlattenHandler : IYamlEventHandler
    {
        private readonly Dictionary<string, string?> data;
        private readonly HashSet<string> containers;
        private Frame[] frames;
        private int depth;
        private char[] path;
        private int pathLength;
        private int documents;

        public FlattenHandler()
        {
            data = new(StringComparer.OrdinalIgnoreCase);
            containers = new(StringComparer.OrdinalIgnoreCase);
            frames = new Frame[8];
            path = ArrayPool<char>.Shared.Rent(256);
        }

        public readonly Dictionary<string, string?> Data => data;

        public void Release()
        {
            if (path.Length != 0)
            {
                ArrayPool<char>.Shared.Return(path);
                path = [];
            }
        }

        public void OnDocumentStart()
        {
            if (++documents > 1)
            {
                throw new YamlException("Configuration files must contain a single YAML document.");
            }
        }

        public readonly void OnDocumentEnd()
        {
        }

        public void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) => Push(isMapping: true);

        public void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow) => Push(isMapping: false);

        public void OnMappingEnd() => Pop();

        public void OnSequenceEnd() => Pop();

        public void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
        {
            if (depth == 0)
            {
                if (!YamlScalarResolver.IsNull(value, style, tag))
                {
                    throw new YamlException("The root of a configuration file must be a mapping.");
                }

                return;
            }

            ref var frame = ref frames[depth - 1];
            if (frame.IsMapping && frame.ExpectingKey)
            {
                SetKey(ref frame, value);
                return;
            }

            BeginValue(ref frame);
            var key = path.AsSpan(0, pathLength);
#if NETSTANDARD2_0 || NETSTANDARD2_1
            var keyText = key.ToString();
            if (containers.Contains(keyText) ||
                !data.TryAdd(keyText, YamlScalarResolver.IsNull(value, style, tag) ? null : value.ToString()))
#else
            if (containers.GetAlternateLookup<ReadOnlySpan<char>>().Contains(key) ||
                !data.GetAlternateLookup<ReadOnlySpan<char>>().TryAdd(
                    key,
                    YamlScalarResolver.IsNull(value, style, tag) ? null : value.ToString()))
#endif
            {
                throw Duplicate();
            }
        }

        public readonly void OnAlias(ReadOnlySpan<char> name) =>
            throw new YamlException("Aliases are not supported in configuration files.");

        private void Push(bool isMapping)
        {
            if (depth > 0)
            {
                ref var parent = ref frames[depth - 1];
                if (parent.IsMapping && parent.ExpectingKey)
                {
                    throw new YamlException("Configuration keys must be scalars.");
                }

                BeginValue(ref parent);
                var key = path.AsSpan(0, pathLength);
#if NETSTANDARD2_0 || NETSTANDARD2_1
                var keyText = key.ToString();
                if (containers.Contains(keyText) || data.ContainsKey(keyText))
                {
                    throw Duplicate();
                }

                containers.Add(keyText);
#else
                var lookup = containers.GetAlternateLookup<ReadOnlySpan<char>>();
                if (lookup.Contains(key) || data.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey(key))
                {
                    throw Duplicate();
                }

                lookup.Add(key);
#endif
            }
            else if (!isMapping)
            {
                throw new YamlException("The root of a configuration file must be a mapping.");
            }

            if (depth == MaxDepth)
            {
                throw new YamlException($"The document exceeds the maximum depth of {MaxDepth}.");
            }

            if (depth == frames.Length)
            {
                Array.Resize(ref frames, depth * 2);
            }

            frames[depth++] = new Frame { IsMapping = isMapping, ExpectingKey = true, PrefixLength = pathLength };
        }

        private void Pop()
        {
            ref var frame = ref frames[--depth];
            pathLength = frame.PrefixLength;
            if (frame.Count == 0 && depth > 0)
            {
                // Empty collections are surfaced as null so binding can see the key exists.
                data[new string(path, 0, pathLength)] = null;
            }
        }

        private void SetKey(ref Frame frame, ReadOnlySpan<char> key)
        {
            if (key.IsEmpty)
            {
                throw new YamlException("Configuration keys cannot be empty.");
            }

            if (key.Contains(':'))
            {
                throw new YamlException($"Configuration key '{key.ToString()}' cannot contain ':'.");
            }

            if (key is "<<")
            {
                throw new YamlException("Merge keys are not supported in configuration files.");
            }

            pathLength = frame.PrefixLength;
            AppendSegment(key);
            frame.ExpectingKey = false;
        }

        private void BeginValue(ref Frame frame)
        {
            frame.Count++;
            if (frame.IsMapping)
            {
                frame.ExpectingKey = true;
                return;
            }

            Span<char> digits = stackalloc char[11];
            (frame.Count - 1).TryFormat(digits, out var written, default, CultureInfo.InvariantCulture);
            pathLength = frame.PrefixLength;
            AppendSegment(digits[..written]);
        }

        private void AppendSegment(ReadOnlySpan<char> segment)
        {
            var needed = pathLength + segment.Length + 1;
            if (needed > path.Length)
            {
                var next = ArrayPool<char>.Shared.Rent(needed * 2);
                path.AsSpan(0, pathLength).CopyTo(next);
                ArrayPool<char>.Shared.Return(path);
                path = next;
            }

            if (pathLength > 0)
            {
                path[pathLength++] = ':';
            }

            segment.CopyTo(path.AsSpan(pathLength));
            pathLength += segment.Length;
        }

        private readonly YamlException Duplicate() =>
            new($"Duplicate configuration key '{new string(path, 0, pathLength)}'.");
    }
}
