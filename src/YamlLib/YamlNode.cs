using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace YamlLib;

/// <summary>Base type of the mutable YAML document object model.</summary>
public abstract class YamlNode
{
    private const int MaximumGraphDepth = YamlParser.MaximumMaxDepth;

    [ThreadStatic]
    private static NodeTraversal? activeWrite;

    [ThreadStatic]
    private static NodeTraversal? activeClone;

    private protected YamlNode()
    {
    }

    /// <summary>Tag as written in the source (for example <c>!!str</c>), or null.</summary>
    public string? Tag
    {
        get => Props?.Tag;
        set
        {
            var properties = Props;
            if (properties is { Shared: false } own)
            {
                own.Tag = value;
            }
            else if (value is not null)
            {
                Props = NodeProperties.CopyOf(properties, value, null);
            }
        }
    }

    /// <summary>Anchor name from the source, or null. Informational only; it is not written.</summary>
    public string? Anchor
    {
        get => Props?.Anchor;
        set
        {
            var properties = Props;
            if (properties is { Shared: false } own)
            {
                own.Anchor = value;
            }
            else if (value is not null)
            {
                Props = NodeProperties.CopyOf(properties, null, value);
            }
        }
    }

    // Tag, anchor, scalar style and the flow flag are stored out of line. The common case (plain/block, no tag
    // or anchor) needs no object; other style/flow combinations use shared read-only instances, and a private
    // instance is only created when a tag or anchor is set.
    private protected abstract NodeProperties? Props { get; set; }

    private protected YamlScalarStyle StyleCore
    {
        get => Props is { } properties ? properties.Style : YamlScalarStyle.Plain;
        set
        {
            var properties = Props;
            if (properties is { Shared: false } own)
            {
                own.Style = value;
            }
            else
            {
                Props = NodeProperties.Shareable(value, properties is not null && properties.IsFlow);
            }
        }
    }

    private protected bool IsFlowCore
    {
        get => Props is { IsFlow: true };
        set
        {
            var properties = Props;
            if (properties is { Shared: false } own)
            {
                own.IsFlow = value;
            }
            else
            {
                Props = NodeProperties.Shareable(properties is null ? YamlScalarStyle.Plain : properties.Style, value);
            }
        }
    }

    public YamlNode? this[string key] => this is YamlMapping mapping && mapping.TryGetValue(key, out var value) ? value : null;

    public YamlNode? this[int index] => this is YamlSequence sequence && (uint)index < (uint)sequence.Count ? sequence[index] : null;

    /// <summary>Parses a single-document YAML text. Returns null for an empty stream.</summary>
    public static YamlNode? Parse(
        string yaml,
        int maxDepth = YamlParser.DefaultMaxDepth,
        int maxInputLength = YamlParser.DefaultMaxInputLength) =>
        Parse(yaml, maxDepth, maxInputLength, YamlParser.DefaultMaxAliasCount);

    /// <summary>Parses a single-document YAML text with explicit alias limits.</summary>
    public static YamlNode? Parse(
        string yaml,
        int maxDepth,
        int maxInputLength,
        int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(maxAliasCount, 1);
        var builder = new YamlDomBuilder(collectAll: false, maxAliasCount);
        try
        {
            YamlParser.Parse(yaml, ref builder, maxDepth, maxInputLength);
        }
        finally
        {
            builder.Release();
        }

        return builder.DocumentCount switch
        {
            0 => null,
            1 => builder.FirstDocument,
            _ => throw new YamlException("Expected a single YAML document but found several."),
        };
    }

    /// <summary>Parses every document of a YAML stream.</summary>
    public static IReadOnlyList<YamlNode> ParseAll(
        string yaml,
        int maxDepth = YamlParser.DefaultMaxDepth,
        int maxInputLength = YamlParser.DefaultMaxInputLength) =>
        ParseAll(yaml, maxDepth, maxInputLength, YamlParser.DefaultMaxAliasCount);

    /// <summary>Parses every YAML document with explicit alias limits.</summary>
    public static IReadOnlyList<YamlNode> ParseAll(
        string yaml,
        int maxDepth,
        int maxInputLength,
        int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(maxAliasCount, 1);
        var builder = new YamlDomBuilder(collectAll: true, maxAliasCount);
        try
        {
            YamlParser.Parse(yaml, ref builder, maxDepth, maxInputLength);
        }
        finally
        {
            builder.Release();
        }

        return builder.Documents;
    }

    /// <summary>Serializes this node as block-style YAML.</summary>
    public string ToYaml()
    {
        var writer = YamlWriter.RentStringWriter();
        try
        {
            WriteTo(writer);
            return writer.ToString();
        }
        finally
        {
            YamlWriter.ReturnStringWriter(writer);
        }
    }

    public override string ToString() => ToYaml();

    public abstract void WriteTo(YamlWriter writer);

    /// <summary>Returns a deep copy of this node.</summary>
    public abstract YamlNode DeepClone();

    private protected static NodeVisit EnterWrite(YamlNode node) => Enter(node, clone: false);

    private protected static NodeVisit EnterClone(YamlNode node) => Enter(node, clone: true);

    private static NodeVisit Enter(YamlNode node, bool clone)
    {
        var traversal = clone
            ? activeClone ??= new NodeTraversal()
            : activeWrite ??= new NodeTraversal();
        NodeTraversal? Reset()
        {
            if (clone) return activeClone = null;
            return activeWrite = null;
        }

        if (traversal.Depth >= MaximumGraphDepth)
        {
            if (traversal.Depth == 0) Reset();
            throw new YamlException($"The node graph exceeds the maximum depth of {MaximumGraphDepth}; it may contain a cycle.");
        }

        if (!traversal.Active.Add(node))
        {
            if (traversal.Depth == 0) Reset();
            throw new YamlException("The node graph contains a cycle.");
        }

        traversal.Depth++;
        return new NodeVisit(traversal, node, clone);
    }

    private protected readonly struct NodeVisit : IDisposable
    {
        private readonly NodeTraversal traversal;
        private readonly YamlNode node;
        private readonly bool clone;

        internal NodeVisit(NodeTraversal traversal, YamlNode node, bool clone)
        {
            this.traversal = traversal;
            this.node = node;
            this.clone = clone;
        }

        public void Dispose()
        {
            traversal.Active.Remove(node);
            if (--traversal.Depth == 0)
            {
                if (clone) activeClone = null;
                else activeWrite = null;
            }
        }
    }

    private protected sealed class NodeTraversal
    {
        public readonly HashSet<YamlNode> Active = new(NodeReferenceComparer.Instance);
        public int Depth;
    }

    private sealed class NodeReferenceComparer : IEqualityComparer<YamlNode>
    {
        public static NodeReferenceComparer Instance { get; } = new();

        public bool Equals(YamlNode? x, YamlNode? y) => ReferenceEquals(x, y);

        public int GetHashCode(YamlNode obj) => RuntimeHelpers.GetHashCode(obj);
    }

    private protected sealed class NodeProperties
    {
        private static readonly NodeProperties?[] SharedInstances = CreateShared();

        public string? Tag;
        public string? Anchor;
        public YamlScalarStyle Style;
        public bool IsFlow;
        public bool Shared;

        /// <summary>Returns a read-only instance (or null for the default) carrying only style and flow.</summary>
        public static NodeProperties? Shareable(YamlScalarStyle style, bool isFlow)
        {
            var index = ((int)style * 2) + (isFlow ? 1 : 0);
            return (uint)index < (uint)SharedInstances.Length
                ? SharedInstances[index]
                : new NodeProperties { Style = style, IsFlow = isFlow };
        }

        public static NodeProperties CopyOf(NodeProperties? source, string? tag, string? anchor) => new()
        {
            Tag = tag,
            Anchor = anchor,
            Style = source is null ? YamlScalarStyle.Plain : source.Style,
            IsFlow = source is not null && source.IsFlow,
        };

        private static NodeProperties?[] CreateShared()
        {
            var shared = new NodeProperties?[(((int)YamlScalarStyle.Folded) + 1) * 2];
            for (var i = 1; i < shared.Length; i++)
            {
                shared[i] = new NodeProperties { Style = (YamlScalarStyle)(i / 2), IsFlow = (i & 1) != 0, Shared = true };
            }

            return shared;
        }
    }
}

/// <summary>A scalar value. The text is kept verbatim; typed accessors resolve it on demand.</summary>
public sealed class YamlScalar : YamlNode
{
    public YamlScalar(string? value, YamlScalarStyle style = YamlScalarStyle.Plain)
    {
        Value = value ?? "";
        Style = value is null ? YamlScalarStyle.Plain : style;
        if (value is null)
        {
            Tag = "!!null";
        }
    }

    internal YamlScalar(string value, YamlScalarStyle style, bool parsed)
    {
        _ = parsed;
        data = value;
        if (style != YamlScalarStyle.Plain)
        {
            StyleCore = style;
        }
    }

    // Holds the value string itself in the common case (plain style, no tag or anchor), which keeps a scalar at
    // the minimum object size; otherwise a Box with the value and its properties.
    private object? data;

    public string Value
    {
        get => data is Box box ? box.Value : Unsafe.As<string>(data)!;
        set
        {
            if (data is Box box)
            {
                box.Value = value;
            }
            else
            {
                data = value;
            }
        }
    }

    private protected override NodeProperties? Props
    {
        get => data is Box box ? box.Properties : null;
        set
        {
            if (data is Box box)
            {
                box.Properties = value;
            }
            else if (value is not null)
            {
                data = new Box { Value = Unsafe.As<string>(data)!, Properties = value };
            }
        }
    }

    private sealed class Box
    {
        public string Value = "";
        public NodeProperties? Properties;
    }

    public YamlScalarStyle Style
    {
        get => StyleCore;
        set => StyleCore = value;
    }

    /// <summary>True when the scalar resolves to null under the core schema.</summary>
    public bool IsNull => YamlScalarResolver.IsNull(Value, Style, Tag);

    public static implicit operator YamlScalar(string? value) => new(value, YamlScalarStyle.DoubleQuoted);

    public static YamlScalar FromBoolean(bool value) => new(value ? "true" : "false");

    public static YamlScalar FromInt64(long value) => new(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static YamlScalar FromDouble(double value) => new(!double.IsNaN(value) && !double.IsInfinity(value)
        ? value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
        : double.IsNaN(value) ? ".nan" : value > 0 ? ".inf" : "-.inf");

    public bool TryGetBoolean(out bool value) => YamlScalarResolver.TryParseBoolean(Value, out value);

    public bool TryGetInt64(out long value) => YamlScalarResolver.TryParseInt64(Value, out value);

    public bool TryGetDouble(out double value) => YamlScalarResolver.TryParseDouble(Value, out value);

    /// <summary>Resolves the scalar to null, bool, long, double or string using the core schema.</summary>
    public object? GetValue() => YamlScalarResolver.ResolveUntyped(Value, Style, Tag);

    public override void WriteTo(YamlWriter writer)
    {
        YamlGuard.ThrowIfNull(writer);
        if (data is string plain)
        {
            // No Box: plain style without tag or anchor, so only the core-schema checks apply.
            if (YamlScalarResolver.IsNullLiteral(plain))
            {
                writer.WriteNullValue();
            }
            else if (YamlScalarResolver.IsPlainNonString(plain))
            {
                writer.WriteRawValue(plain);
            }
            else
            {
                writer.WriteStringValue(plain.AsSpan());
            }

            return;
        }

        if (IsNull)
        {
            writer.WriteNullValue();
        }
        else if (Style == YamlScalarStyle.Plain && Tag is null && YamlScalarResolver.IsPlainNonString(Value))
        {
            writer.WriteRawValue(Value);
        }
        else
        {
            writer.WriteStringValue(Value);
        }
    }

    public override YamlNode DeepClone() => new YamlScalar(Value, Style) { Tag = Tag, Anchor = Anchor };

    /// <summary>The text written for this scalar as a mapping key.</summary>
    /// <summary>Gets the value when the scalar is plain, untagged and unanchored; otherwise null.</summary>
    internal string? PlainText => data as string;

    internal string KeyText => data is string plain
        ? (YamlScalarResolver.IsNullLiteral(plain) ? "null" : plain)
        : (IsNull ? "null" : Value);
}

/// <summary>An insertion-ordered mapping. String keys are matched against scalar keys ordinally.</summary>
public sealed class YamlMapping : YamlNode, IEnumerable<KeyValuePair<YamlNode, YamlNode>>
{
    private const int IndexThreshold = 8;
    private KeyValuePair<YamlNode, YamlNode>[] entries = [];
    private int count;
    private int version;

    // NodeProperties in the common case; an Indexed holder only once a key lookup index has been built. Sharing
    // one field keeps parsed mappings at 40 bytes.
    private object? extra;

    private protected override NodeProperties? Props
    {
        get => extra is Indexed indexed ? indexed.Properties : Unsafe.As<NodeProperties>(extra);
        set
        {
            if (extra is Indexed indexed)
            {
                indexed.Properties = value;
            }
            else
            {
                extra = value;
            }
        }
    }

    private Dictionary<string, int>? KeyIndex
    {
        get => extra is Indexed indexed ? indexed.Map : null;
        set
        {
            if (extra is Indexed indexed)
            {
                if (value is null)
                {
                    extra = indexed.Properties;
                }
                else
                {
                    indexed.Map = value;
                }
            }
            else if (value is not null)
            {
                extra = new Indexed { Properties = Unsafe.As<NodeProperties>(extra), Map = value };
            }
        }
    }

    private sealed class Indexed
    {
        public NodeProperties? Properties;
        public Dictionary<string, int> Map = null!;
    }

    public bool IsFlow
    {
        get => IsFlowCore;
        set => IsFlowCore = value;
    }

    public int Count => count;

    public IEnumerable<YamlNode> Keys => EnumerateKeys();

    public new YamlNode this[string key]
    {
        get => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"Key '{key}' was not found.");
        set
        {
            YamlGuard.ThrowIfNull(value);
            var position = IndexOf(key);
            if (position >= 0)
            {
                entries[position] = new(entries[position].Key, value);
                version++;
            }
            else
            {
                Add(new YamlScalar(key), value);
            }
        }
    }

    public void Add(string key, YamlNode value) => Add(new YamlScalar(key), value);

    public void Add(YamlNode key, YamlNode value)
    {
        YamlGuard.ThrowIfNull(key);
        YamlGuard.ThrowIfNull(value);
        if (key is YamlScalar scalar && IndexOf(scalar.Value) >= 0)
        {
            throw new ArgumentException($"Duplicate key '{scalar.Value}'.", nameof(key));
        }

        Append(key, value);
        if (KeyIndex is { } map && key is YamlScalar added)
        {
            map[added.Value] = count - 1;
        }
    }

    public bool ContainsKey(string key) => IndexOf(key) >= 0;

    public bool TryGetValue(string key, [NotNullWhen(true)] out YamlNode? value)
    {
        var position = IndexOf(key);
        value = position >= 0 ? entries[position].Value : null;
        return value is not null;
    }

    public bool Remove(string key)
    {
        var position = IndexOf(key);
        if (position < 0)
        {
            return false;
        }

        count--;
        if (position < count)
        {
            Array.Copy(entries, position + 1, entries, position, count - position);
        }

        entries[count] = default;
        KeyIndex = null;
        version++;
        return true;
    }

    public void Clear()
    {
        Array.Clear(entries, 0, count);
        count = 0;
        KeyIndex = null;
        version++;
    }

    public IEnumerator<KeyValuePair<YamlNode, YamlNode>> GetEnumerator() => Enumerate(version);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override void WriteTo(YamlWriter writer)
    {
        YamlGuard.ThrowIfNull(writer);
        using var visit = EnterWrite(this);
        writer.WriteStartMapping();
        var items = entries;
        for (var i = 0; i < count; i++)
        {
            var key = items[i].Key;
            var value = items[i].Value;
            if (key is not YamlScalar scalar)
            {
                throw new NotSupportedException("Only scalar mapping keys can be written.");
            }

            if (value is YamlScalar { PlainText: { } plain })
            {
                // Untagged plain value: emit "key: value" in one call instead of property name + scalar.
                if (YamlScalarResolver.IsNullLiteral(plain))
                {
                    writer.WriteScalarEntry(scalar.KeyText, "null", rawValue: true);
                }
                else
                {
                    writer.WriteScalarEntry(scalar.KeyText, plain, YamlScalarResolver.IsPlainNonString(plain));
                }

                continue;
            }

            writer.WritePropertyName(scalar.KeyText);
            value.WriteTo(writer);
        }

        writer.WriteEndMapping();
    }

    public override YamlNode DeepClone()
    {
        using var visit = EnterClone(this);
        var clone = new YamlMapping { Tag = Tag, Anchor = Anchor, IsFlow = IsFlow };
        if (count > 0)
        {
            var copies = new KeyValuePair<YamlNode, YamlNode>[count];
            for (var i = 0; i < count; i++)
            {
                copies[i] = new(entries[i].Key.DeepClone(), entries[i].Value.DeepClone());
            }

            clone.entries = copies;
            clone.count = count;
        }

        return clone;
    }

    internal void AddUnchecked(YamlNode key, YamlNode value)
    {
        Append(key, value);
        if (KeyIndex is { } map && key is YamlScalar scalar)
        {
            map.TryAdd(scalar.Value, count - 1);
        }
    }

    /// <summary>Takes ownership of an exactly sized entry array built by the parser.</summary>
    internal void AdoptEntries(KeyValuePair<YamlNode, YamlNode>[] items)
    {
        entries = items;
        count = items.Length;
        KeyIndex = null;
        version++;
    }

    private void Append(YamlNode key, YamlNode value)
    {
        if (count == entries.Length)
        {
            Array.Resize(ref entries, count == 0 ? 4 : count * 2);
        }

        entries[count++] = new(key, value);
        version++;
    }

    private IEnumerator<KeyValuePair<YamlNode, YamlNode>> Enumerate(int expectedVersion)
    {
        for (var i = 0; ; i++)
        {
            if (expectedVersion != version)
            {
                throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
            }

            if (i >= count)
            {
                yield break;
            }

            yield return entries[i];
        }
    }

    private IEnumerable<YamlNode> EnumerateKeys()
    {
        foreach (var entry in this)
        {
            yield return entry.Key;
        }
    }

    private int IndexOf(string key)
    {
        YamlGuard.ThrowIfNull(key);
        if (count > IndexThreshold)
        {
            var map = KeyIndex;
            if (map is null)
            {
                KeyIndex = map = BuildIndex();
            }

            return map.TryGetValue(key, out var found) ? found : -1;
        }

        for (var i = 0; i < count; i++)
        {
            if (entries[i].Key is YamlScalar scalar && scalar.Value == key)
            {
                return i;
            }
        }

        return -1;
    }

    private Dictionary<string, int> BuildIndex()
    {
        var result = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            if (entries[i].Key is YamlScalar scalar)
            {
                result.TryAdd(scalar.Value, i);
            }
        }

        return result;
    }
}

/// <summary>An ordered sequence of nodes.</summary>
public sealed class YamlSequence : YamlNode, IList<YamlNode>
{
    private YamlNode[] items = [];
    private int count;
    private int version;

    public YamlSequence()
    {
    }

    public YamlSequence(IEnumerable<YamlNode> items)
    {
        YamlGuard.ThrowIfNull(items);
        foreach (var item in items)
        {
            Add(item);
        }
    }

    private NodeProperties? properties;

    private protected override NodeProperties? Props
    {
        get => properties;
        set => properties = value;
    }

    public bool IsFlow
    {
        get => IsFlowCore;
        set => IsFlowCore = value;
    }

    public int Count => count;

    public bool IsReadOnly => false;

    public new YamlNode this[int index]
    {
        get
        {
            if ((uint)index >= (uint)count)
            {
                ThrowIndexOutOfRange(index);
            }

            return items[index];
        }

        set
        {
            if ((uint)index >= (uint)count)
            {
                ThrowIndexOutOfRange(index);
            }

            items[index] = value ?? throw new ArgumentNullException(nameof(value));
            version++;
        }
    }

    public void Add(YamlNode item)
    {
        YamlGuard.ThrowIfNull(item);
        if (count == items.Length)
        {
            Grow();
        }

        items[count++] = item;
        version++;
    }

    public void Insert(int index, YamlNode item)
    {
        YamlGuard.ThrowIfNull(item);
        if ((uint)index > (uint)count)
        {
            ThrowIndexOutOfRange(index);
        }

        if (count == items.Length)
        {
            Grow();
        }

        if (index < count)
        {
            Array.Copy(items, index, items, index + 1, count - index);
        }

        items[index] = item;
        count++;
        version++;
    }

    public void Clear()
    {
        Array.Clear(items, 0, count);
        count = 0;
        version++;
    }

    public bool Contains(YamlNode item) => IndexOf(item) >= 0;

    public void CopyTo(YamlNode[] array, int arrayIndex) => Array.Copy(items, 0, array, arrayIndex, count);

    public int IndexOf(YamlNode item) => Array.IndexOf(items, item, 0, count);

    public bool Remove(YamlNode item)
    {
        var index = IndexOf(item);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    public void RemoveAt(int index)
    {
        if ((uint)index >= (uint)count)
        {
            ThrowIndexOutOfRange(index);
        }

        count--;
        if (index < count)
        {
            Array.Copy(items, index + 1, items, index, count - index);
        }

        items[count] = null!;
        version++;
    }

    public IEnumerator<YamlNode> GetEnumerator() => Enumerate(version);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override void WriteTo(YamlWriter writer)
    {
        YamlGuard.ThrowIfNull(writer);
        using var visit = EnterWrite(this);
        writer.WriteStartSequence();
        var nodes = items;
        for (var i = 0; i < count; i++)
        {
            var node = nodes[i];
            if (node is YamlScalar { PlainText: { } plain })
            {
                if (YamlScalarResolver.IsNullLiteral(plain))
                {
                    writer.WriteScalarItem("null", rawValue: true);
                }
                else
                {
                    writer.WriteScalarItem(plain, YamlScalarResolver.IsPlainNonString(plain));
                }

                continue;
            }

            node.WriteTo(writer);
        }

        writer.WriteEndSequence();
    }

    public override YamlNode DeepClone()
    {
        using var visit = EnterClone(this);
        var clone = new YamlSequence { Tag = Tag, Anchor = Anchor, IsFlow = IsFlow };
        if (count > 0)
        {
            var copies = new YamlNode[count];
            for (var i = 0; i < count; i++)
            {
                copies[i] = items[i].DeepClone();
            }

            clone.items = copies;
            clone.count = count;
        }

        return clone;
    }

    /// <summary>Takes ownership of an exactly sized item array built by the parser.</summary>
    internal void AdoptItems(YamlNode[] nodes)
    {
        items = nodes;
        count = nodes.Length;
        version++;
    }

    [DoesNotReturn]
    private static void ThrowIndexOutOfRange(int index) =>
        throw new ArgumentOutOfRangeException(nameof(index), index, "Index was out of range. Must be non-negative and less than the size of the collection.");

    private void Grow() => Array.Resize(ref items, count == 0 ? 4 : count * 2);

    private IEnumerator<YamlNode> Enumerate(int expectedVersion)
    {
        for (var i = 0; ; i++)
        {
            if (expectedVersion != version)
            {
                throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
            }

            if (i >= count)
            {
                yield break;
            }

            yield return items[i];
        }
    }
}

/// <summary>Event handler that materializes parser events into <see cref="YamlNode"/> trees.</summary>
internal struct YamlDomBuilder : IYamlEventHandler
{
    private readonly YamlDomScratch scratch;
    private readonly List<YamlNode>? documents;
    private Dictionary<string, YamlNode>? anchors;
    private YamlNode? root;
    private YamlNode? firstDocument;
    private readonly int maxAliasCount;
    private int documentCount;
    private int aliasCount;

    public YamlDomBuilder(bool collectAll, int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        scratch = YamlDomScratch.Rent();
        documents = collectAll ? [] : null;
        this.maxAliasCount = maxAliasCount;
    }

    public readonly List<YamlNode> Documents => documents ?? [];

    public readonly int DocumentCount => documentCount;

    public readonly YamlNode? FirstDocument => firstDocument;

    public readonly void Release() => YamlDomScratch.Return(scratch);

    public void OnDocumentStart()
    {
        root = null;
        anchors?.Clear();
    }

    public void OnDocumentEnd()
    {
        var document = root ?? new YamlScalar(null);
        if (++documentCount == 1)
        {
            firstDocument = document;
        }

        documents?.Add(document);
        root = null;
    }

    public void OnMappingStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow)
    {
        var node = new YamlMapping();
        if (isFlow)
        {
            node.IsFlow = true;
        }

        SetProperties(node, anchor, tag);
        scratch.Push(node, isMapping: true);
    }

    public void OnMappingEnd() => Pop();

    public void OnSequenceStart(ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag, bool isFlow)
    {
        var node = new YamlSequence();
        if (isFlow)
        {
            node.IsFlow = true;
        }

        SetProperties(node, anchor, tag);
        scratch.Push(node, isMapping: false);
    }

    public void OnSequenceEnd() => Pop();

    public void OnScalar(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
    {
        var node = new YamlScalar(scratch.Intern(value, scratch.NeedsKeyHash, out var hash), style, parsed: true);
        if (!anchor.IsEmpty || !tag.IsEmpty)
        {
            SetProperties(node, anchor, tag);
            if (node.Anchor is not null)
            {
                (anchors ??= new(StringComparer.Ordinal))[node.Anchor] = node;
            }
        }

        Attach(node, hash);
    }

    public void OnAlias(ReadOnlySpan<char> name)
    {
        if (++aliasCount > maxAliasCount)
        {
            throw new YamlException($"The input exceeds the maximum alias count of {maxAliasCount}.");
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        if (anchors is null || !anchors.TryGetValue(name.ToString(), out var node))
#else
        if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out var node))
#endif
        {
            throw new YamlException($"Undefined alias '*{name.ToString()}'.");
        }

        Attach(node, scratch.NeedsKeyHash ? YamlDomScratch.HashOf(node) : 0);
    }

    private static void SetProperties(YamlNode node, ReadOnlySpan<char> anchor, ReadOnlySpan<char> tag)
    {
        if (!anchor.IsEmpty)
        {
            node.Anchor = anchor.ToString();
        }

        if (!tag.IsEmpty)
        {
            node.Tag = tag.ToString();
        }
    }

    private void Pop()
    {
        var node = scratch.Pop();
        if (node.Anchor is not null)
        {
            (anchors ??= new(StringComparer.Ordinal))[node.Anchor] = node;
        }

        Attach(node, 0);
    }

    private void Attach(YamlNode node, ulong hash)
    {
        if (scratch.Depth == 0)
        {
            root = node;
        }
        else
        {
            scratch.Add(node, hash);
        }
    }
}

/// <summary>
/// Reusable working storage for <see cref="YamlDomBuilder"/>. One instance is kept per thread; it is fully
/// reset after every parse, so no parsed data or strings survive from one parse to the next.
/// </summary>
internal sealed class YamlDomScratch
{
    private const int InternTableBits = 12;
    private const int InternTableSize = 1 << InternTableBits;
    private const int MaxInternLength = 32;
    private const int LinearKeyCheckLimit = 16;

    [ThreadStatic]
    private static YamlDomScratch? cached;

    private readonly string?[] internTable = new string?[InternTableSize];
    private int[] internUsed = new int[64];
    private int internUsedCount;
    private Frame[] frames = new Frame[16];
    private int depth;
    private int frameHighWater;
    private YamlNode[] items = new YamlNode[64];
    private ulong[] hashes = new ulong[64];
    private int itemCount;
    private int itemHighWater;
    private HashSet<string>[] keySets = [];

    private struct Frame
    {
        public YamlNode Node;
        public int Start;
        public bool IsMapping;
        public bool KeySetActive;
    }

    public int Depth => depth;

    public bool NeedsKeyHash
    {
        get
        {
            if (depth == 0)
            {
                return false;
            }

            ref var frame = ref frames[depth - 1];
            return frame.IsMapping && !frame.KeySetActive &&
                ((itemCount - frame.Start) & 1) == 0;
        }
    }

    public static YamlDomScratch Rent()
    {
        var scratch = cached;
        if (scratch is null)
        {
            return new YamlDomScratch();
        }

        cached = null;
        return scratch;
    }

    public static void Return(YamlDomScratch scratch)
    {
        scratch.Reset();
        cached = scratch;
    }

    public void Push(YamlNode node, bool isMapping)
    {
        if (depth == frames.Length)
        {
            Array.Resize(ref frames, depth * 2);
        }

        frames[depth++] = new Frame { Node = node, Start = itemCount, IsMapping = isMapping };
        if (depth > frameHighWater)
        {
            frameHighWater = depth;
        }
    }

    public YamlNode Pop()
    {
        ref var frame = ref frames[--depth];
        var node = frame.Node;
        var start = frame.Start;
        var n = itemCount - start;
        if (frame.IsMapping)
        {
            var pairs = n >> 1;
            if (pairs > 0)
            {
                var entries = new KeyValuePair<YamlNode, YamlNode>[pairs];
                for (var i = 0; i < pairs; i++)
                {
                    entries[i] = new(items[start + (2 * i)], items[start + (2 * i) + 1]);
                }

                ((YamlMapping)node).AdoptEntries(entries);
            }
        }
        else if (n > 0)
        {
            var nodes = new YamlNode[n];
            Array.Copy(items, start, nodes, 0, n);
            ((YamlSequence)node).AdoptItems(nodes);
        }

        itemCount = start;
        frame = default;
        return node;
    }

    /// <summary>Adds a child; <paramref name="hash"/> is the <see cref="Hash"/> of a scalar's value (used for key checks).</summary>
    public void Add(YamlNode node, ulong hash)
    {
        if (itemCount == items.Length)
        {
            Array.Resize(ref items, itemCount * 2);
            Array.Resize(ref hashes, itemCount * 2);
        }

        hashes[itemCount] = hash;
        items[itemCount++] = node;
        if (itemCount > itemHighWater)
        {
            itemHighWater = itemCount;
        }

        ref var frame = ref frames[depth - 1];
        if (frame.IsMapping && ((itemCount - frame.Start) & 1) == 0)
        {
            CheckDuplicateKey(ref frame);
        }
    }

    public static ulong HashOf(YamlNode node) => node is YamlScalar { Value: { } value } ? Hash(value) : 0;

    /// <summary>Returns a string for <paramref name="value"/>, sharing instances for repeats within this parse.</summary>
    public string Intern(ReadOnlySpan<char> value, bool needsKeyHash, out ulong hash)
    {
        if (value.Length > MaxInternLength)
        {
            hash = needsKeyHash ? Hash(value) : 0;
            return value.ToString();
        }

        hash = Hash(value);
        if (value.IsEmpty)
        {
            return "";
        }

        var slot = (int)(hash >> (64 - InternTableBits));
        var existing = internTable[slot];
        if (existing is not null)
        {
            if (value.SequenceEqual(existing))
            {
                return existing;
            }
        }
        else
        {
            if (internUsedCount == internUsed.Length)
            {
                Array.Resize(ref internUsed, internUsedCount * 2);
            }

            internUsed[internUsedCount++] = slot;
        }

        var created = value.ToString();
        internTable[slot] = created;
        return created;
    }

    /// <summary>Multiplicative hash over 4-char chunks; the slot is taken from the well-mixed high bits.</summary>
    private static ulong Hash(ReadOnlySpan<char> value)
    {
        const ulong K = 0x9E3779B97F4A7C15UL;
        var hash = (ulong)value.Length * K;
        if (value.Length >= 4)
        {
            var bytes = MemoryMarshal.AsBytes(value);
            for (var i = 0; i + 8 < bytes.Length; i += 8)
            {
                hash = (hash ^ MemoryMarshal.Read<ulong>(bytes[i..])) * K;
            }

            // The final (possibly overlapping) chunk covers the tail.
            hash = (hash ^ MemoryMarshal.Read<ulong>(bytes[^8..])) * K;
        }
        else
        {
            foreach (var c in value)
            {
                hash = (hash ^ c) * K;
            }
        }

        return hash ^ (hash >> 29);
    }

    private void CheckDuplicateKey(ref Frame frame)
    {
        // The value was just attached; its key sits right before it (same timing as checking on insertion).
        if (items[itemCount - 2] is not YamlScalar key)
        {
            return;
        }

        var existingPairs = ((itemCount - frame.Start) >> 1) - 1;
        if (!frame.KeySetActive)
        {
            if (existingPairs < LinearKeyCheckLimit)
            {
                var keyHash = hashes[itemCount - 2];
                for (var i = frame.Start; i < itemCount - 2; i += 2)
                {
                    if (hashes[i] == keyHash && items[i] is YamlScalar other && other.Value == key.Value)
                    {
                        ThrowDuplicate(key.Value);
                    }
                }

                return;
            }

            var set = GetKeySet(depth - 1);
            for (var i = frame.Start; i < itemCount - 2; i += 2)
            {
                if (items[i] is YamlScalar other)
                {
                    set.Add(other.Value);
                }
            }

            frame.KeySetActive = true;
        }

        if (!keySets[depth - 1].Add(key.Value))
        {
            ThrowDuplicate(key.Value);
        }
    }

    private HashSet<string> GetKeySet(int level)
    {
        if (level >= keySets.Length)
        {
            Array.Resize(ref keySets, Math.Max(level + 1, keySets.Length * 2));
        }

        var set = keySets[level] ??= new HashSet<string>(StringComparer.Ordinal);
        set.Clear();
        return set;
    }

    [DoesNotReturn]
    private static void ThrowDuplicate(string key) => throw new YamlException($"Duplicate mapping key '{key}'.");

    private void Reset()
    {
        Array.Clear(items, 0, itemHighWater);
        Array.Clear(frames, 0, frameHighWater);
        itemCount = itemHighWater = depth = frameHighWater = 0;
        if (items.Length > 4096)
        {
            items = new YamlNode[64];
            hashes = new ulong[64];
        }

        if (frames.Length > 256)
        {
            frames = new Frame[16];
        }

        if (internUsedCount > InternTableSize / 4)
        {
            Array.Clear(internTable, 0, internTable.Length);
        }
        else
        {
            for (var i = 0; i < internUsedCount; i++)
            {
                internTable[internUsed[i]] = null;
            }
        }

        internUsedCount = 0;
        foreach (var set in keySets)
        {
            if (set is not null)
            {
                var large = set.Count > 256;
                set.Clear();
                if (large)
                {
                    set.TrimExcess();
                }
            }
        }
    }
}
