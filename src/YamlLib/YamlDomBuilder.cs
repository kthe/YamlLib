using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace YamlLib;

/// <summary>Event handler that materializes parser events into <see cref="YamlNode"/> trees.</summary>
/// <remarks>Initializes a document builder with reusable scratch storage.</remarks>
/// <param name="collectAll">Whether to retain all document roots.</param>
/// <param name="maxAliasCount">Maximum number of aliases accepted in the stream.</param>
internal struct YamlDomBuilder(
    bool collectAll,
    int maxAliasCount = YamlParser.DefaultMaxAliasCount) : IYamlEventHandler
{
    private readonly YamlDomScratch scratch = YamlDomScratch.Rent();
    private readonly List<YamlNode>? documents = collectAll ? [] : null;
    private Dictionary<string, YamlNode>? anchors;
    private YamlNode? root;
    private YamlNode? firstDocument;
    private readonly int maxAliasCount = maxAliasCount;
    private int documentCount;
    private int aliasCount;

    /// <summary>Gets the collected document roots, or an empty list when collection was disabled.</summary>
    public readonly List<YamlNode> Documents
    {
        get
        {
            List<YamlNode> result = documents ?? [];
            return result;
        }
    }

    /// <summary>Gets the number of completed documents.</summary>
    public readonly int DocumentCount
    {
        get
        {
            return documentCount;
        }
    }

    /// <summary>Gets the first completed document root, if any.</summary>
    public readonly YamlNode? FirstDocument
    {
        get
        {
            return firstDocument;
        }
    }

    /// <summary>Resets and returns the scratch storage for reuse.</summary>
    public readonly void Release()
    {
        YamlDomScratch.Return(scratch);
    }

    /// <inheritdoc/>
    public void OnDocumentStart()
    {
        root = null;
        anchors?.Clear();
    }

    /// <inheritdoc/>
    public void OnDocumentEnd()
    {
        var document = root ?? new YamlScalar(null);
        documentCount++;
        // Keep the first root directly available when callers requested only one document.
        if (documentCount == 1)
        {
            firstDocument = document;
        }

        documents?.Add(document);
        root = null;
    }

    /// <inheritdoc/>
    public readonly void OnMappingStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow)
    {
        var node = new YamlMapping();
        // Flow style is metadata only; retain it for round-tripping in the DOM.
        if (isFlow)
        {
            node.IsFlow = true;
        }

        SetProperties(
            node,
            anchor,
            tag);
        scratch.Push(
            node,
            isMapping: true);
    }

    /// <inheritdoc/>
    public void OnMappingEnd()
    {
        Pop();
    }

    /// <inheritdoc/>
    public readonly void OnSequenceStart(
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag,
        bool isFlow)
    {
        var node = new YamlSequence();
        // Flow style is metadata only; retain it for round-tripping in the DOM.
        if (isFlow)
        {
            node.IsFlow = true;
        }

        SetProperties(
            node,
            anchor,
            tag);
        scratch.Push(
            node,
            isMapping: false);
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
        var node = new YamlScalar(
            scratch.Intern(
                value,
                scratch.NeedsKeyHash,
                out var hash),
            style,
            parsed: true);
        // Avoid allocating tag/anchor metadata for the common property-free scalar.
        if (!anchor.IsEmpty || !tag.IsEmpty)
        {
            SetProperties(
                node,
                anchor,
                tag);
            var nodeAnchor = node.Anchor;
            // Only anchored scalars participate in subsequent alias resolution.
            if (nodeAnchor is not null)
            {
                anchors ??= [with(StringComparer.Ordinal)];
                anchors[nodeAnchor] = node;
            }
        }

        Attach(
            node,
            hash);
    }

    /// <inheritdoc/>
    public void OnAlias(ReadOnlySpan<char> name)
    {
        aliasCount++;
        // Count aliases before resolving them so unresolved aliases also consume the limit.
        if (aliasCount > maxAliasCount)
        {
            throw new YamlException($"The input exceeds the maximum alias count of {maxAliasCount}.");
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        // Older targets lack span-based dictionary lookup, so materialize the alias name there.
        if (anchors is null || !anchors.TryGetValue(
            name.ToString(),
            out var node))
#else
        // Newer targets compare the source span without allocating a temporary string.
        if (anchors is null || !anchors.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(
            name,
            out var node))
#endif
        {
            var aliasName = name.ToString();
            throw new YamlException($"Undefined alias '*{aliasName}'.");
        }

        Attach(
            node,
            scratch.NeedsKeyHash ? YamlDomScratch.HashOf(node) : 0);
    }

    /// <summary>Copies nonempty anchor and tag text to a node.</summary>
    /// <param name="node">Node to update.</param>
    /// <param name="anchor">Anchor text, if present.</param>
    /// <param name="tag">Tag text, if present.</param>
    private static void SetProperties(
        YamlNode node,
        ReadOnlySpan<char> anchor,
        ReadOnlySpan<char> tag)
    {
        // Keep absent metadata unallocated on ordinary nodes.
        if (!anchor.IsEmpty)
        {
            node.Anchor = anchor.ToString();
        }

        // Keep absent metadata unallocated on ordinary nodes.
        if (!tag.IsEmpty)
        {
            node.Tag = tag.ToString();
        }
    }

    /// <summary>Completes a container, registers its anchor, and attaches it to its parent.</summary>
    private void Pop()
    {
        var node = scratch.Pop();
        var anchor = node.Anchor;
        // Register container anchors only after the complete node is available.
        if (anchor is not null)
        {
            anchors ??= [with(StringComparer.Ordinal)];
            anchors[anchor] = node;
        }

        Attach(
            node,
            0);
    }

    /// <summary>Attaches a completed node to its parent or uses it as the document root.</summary>
    /// <param name="node">Node to attach.</param>
    /// <param name="hash">Scalar key hash when required for duplicate detection.</param>
    private void Attach(
        YamlNode node,
        ulong hash)
    {
        // A node with no open parent is the document root rather than a buffered child.
        if (scratch.Depth == 0)
        {
            root = node;
        }
        // Child nodes are buffered until their parent container closes.
        else
        {
            scratch.Add(
                node,
                hash);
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

    /// <summary>Tracks a container and the start of its buffered children.</summary>
    private struct Frame
    {
        public YamlNode Node;
        public int Start;
        public bool IsMapping;
        public bool KeySetActive;
    }

    /// <summary>Gets the number of open container frames.</summary>
    public int Depth
    {
        get
        {
            return depth;
        }
    }

    /// <summary>Gets whether the next child is a mapping key requiring a hash.</summary>
    public bool NeedsKeyHash
    {
        get
        {
            // A document root has no parent key position to hash.
            if (depth == 0)
            {
                return false;
            }

            ref var frame = ref frames[depth - 1];
            bool result1 = frame.IsMapping && !frame.KeySetActive &&
                ((itemCount - frame.Start) & 1) == 0;
            return result1;
        }
    }

    /// <summary>Gets scratch storage from the thread-local cache or creates it.</summary>
    /// <returns>Scratch storage ready for a parse.</returns>
    public static YamlDomScratch Rent()
    {
        var scratch = cached;
        // Allocate only on the first parse on a thread; later parses reuse reset storage.
        if (scratch is null)
        {
            YamlDomScratch result2 = new();
            return result2;
        }

        cached = null;
        return scratch;
    }

    /// <summary>Clears scratch storage and caches it on the current thread.</summary>
    /// <param name="scratch">Storage to reset and cache.</param>
    public static void Return(YamlDomScratch scratch)
    {
        scratch.Reset();
        cached = scratch;
    }

    /// <summary>Begins buffering the children of a container node.</summary>
    /// <param name="node">Container node.</param>
    /// <param name="isMapping">Whether the container is a mapping.</param>
    public void Push(
        YamlNode node,
        bool isMapping)
    {
        // Grow frame storage geometrically only when nesting exhausts current capacity.
        if (depth == frames.Length)
        {
            Array.Resize(
                ref frames,
                depth * 2);
        }

        var frameIndex = depth;
        depth++;
        frames[frameIndex] = new Frame { Node = node, Start = itemCount, IsMapping = isMapping };
        // Track the highest used slot so reset clears every retained node reference.
        if (depth > frameHighWater)
        {
            frameHighWater = depth;
        }
    }

    /// <summary>Completes the current container and adopts its buffered children.</summary>
    /// <returns>The completed container node.</returns>
    public YamlNode Pop()
    {
        depth--;
        ref var frame = ref frames[depth];
        var node = frame.Node;
        var start = frame.Start;
        var n = itemCount - start;
        // Mappings buffer alternating keys and values; sequences adopt one item array.
        if (frame.IsMapping)
        {
            var pairs = n >> 1;
            // Empty mappings need no entry array.
            if (pairs > 0)
            {
                var entries = new KeyValuePair<YamlNode, YamlNode>[pairs];
                for (var i = 0; i < pairs; i++)
                {
                    entries[i] = new(
                        items[start + (2 * i)],
                        items[start + (2 * i) + 1]);
                }

                ((YamlMapping)node).AdoptEntries(entries);
            }
        }
        else if (n > 0)
        {
            // Adopt buffered items only when present, preserving the initial storage for empty sequences.
            var nodes = new YamlNode[n];
            Array.Copy(
                items,
                start,
                nodes,
                0,
                n);
            ((YamlSequence)node).AdoptItems(nodes);
        }

        itemCount = start;
        frame = default;
        return node;
    }

    /// <summary>Adds a child; <paramref name="hash"/> is the <see cref="Hash"/> of a scalar's value (used for key checks).</summary>
    /// <param name="node">Child node to attach.</param>
    /// <param name="hash">Precomputed scalar key hash, when needed.</param>
    public void Add(
        YamlNode node,
        ulong hash)
    {
        // Grow both parallel buffers together to keep node and hash indexes aligned.
        if (itemCount == items.Length)
        {
            Array.Resize(
                ref items,
                itemCount * 2);
            Array.Resize(
                ref hashes,
                itemCount * 2);
        }

        hashes[itemCount] = hash;
        var itemIndex = itemCount;
        itemCount++;
        items[itemIndex] = node;
        // Remember all slots that must be cleared before scratch storage is reused.
        if (itemCount > itemHighWater)
        {
            itemHighWater = itemCount;
        }

        ref var frame = ref frames[depth - 1];
        // Duplicate checks run only after a mapping value completes its key/value pair.
        if (frame.IsMapping && ((itemCount - frame.Start) & 1) == 0)
        {
            CheckDuplicateKey(ref frame);
        }
    }

    /// <summary>Computes a scalar node's key hash.</summary>
    /// <param name="node">Node to inspect.</param>
    /// <returns>The scalar text hash, or zero for a non-scalar node.</returns>
    public static ulong HashOf(YamlNode node)
    {
        ulong result3 = node is YamlScalar { Value: { } value } ? Hash(value) : 0;
        return result3;
    }

    /// <summary>Returns a string for <paramref name="value"/>, sharing instances for repeats within this parse.</summary>
    /// <param name="value">Scalar text to intern.</param>
    /// <param name="needsKeyHash">Whether long strings also need a key hash.</param>
    /// <param name="hash">Receives the computed hash, or zero when unnecessary for a long string.</param>
    /// <returns>The shared or newly allocated scalar text.</returns>
    public string Intern(
        ReadOnlySpan<char> value,
        bool needsKeyHash,
        out ulong hash)
    {
        // Large values are not interned, bounding retained strings and table comparisons.
        if (value.Length > MaxInternLength)
        {
            hash = needsKeyHash ? Hash(value) : 0;
            string result4 = value.ToString();
            return result4;
        }

        hash = Hash(value);
        // Reuse the canonical empty string rather than occupying an intern-table slot.
        if (value.IsEmpty)
        {
            return "";
        }

        var slot = (int)(hash >> (64 - InternTableBits));
        var existing = internTable[slot];
        // Reuse a cached value only after exact comparison because slots can collide.
        if (existing is not null)
        {
            // A slot collision is replaced with this value after the comparison fails.
            if (value.SequenceEqual(existing))
            {
                return existing;
            }
        }
        // Record a slot once so reset can clear only touched entries.
        else
        {
            // Keep the list of occupied slots expandable for large parses.
            if (internUsedCount == internUsed.Length)
            {
                Array.Resize(
                    ref internUsed,
                    internUsedCount * 2);
            }

            var usedIndex = internUsedCount;
            internUsedCount++;
            internUsed[usedIndex] = slot;
        }

        var created = value.ToString();
        internTable[slot] = created;
        return created;
    }

    /// <summary>Multiplicative hash over 4-char chunks; the slot is taken from the well-mixed high bits.</summary>
    /// <param name="value">Text to hash.</param>
    /// <returns>The 64-bit hash.</returns>
    private static ulong Hash(ReadOnlySpan<char> value)
    {
        const ulong K = 0x9E3779B97F4A7C15UL;
        var hash = (ulong)value.Length * K;
        // Process multi-character strings in machine-sized chunks when a full chunk exists.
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
        // Hash short strings directly because no eight-byte chunk can be read safely.
        else
        {
            foreach (var c in value)
            {
                hash = (hash ^ c) * K;
            }
        }

        ulong result5 = hash ^ (hash >> 29);
        return result5;
    }

    /// <summary>Checks the newly completed mapping pair for a duplicate scalar key.</summary>
    /// <param name="frame">Current mapping frame and duplicate-check state.</param>
    private void CheckDuplicateKey(ref Frame frame)
    {
        // The value was just attached; its key sits right before it (same timing as checking on insertion).
        if (items[itemCount - 2] is not YamlScalar key)
        {
            return;
        }

        var existingPairs = ((itemCount - frame.Start) >> 1) - 1;
        // Small mappings use a short scan; larger ones build a reusable set once.
        if (!frame.KeySetActive)
        {
            // The hash-first scan avoids a set allocation for the common small mapping.
            if (existingPairs < LinearKeyCheckLimit)
            {
                var keyHash = hashes[itemCount - 2];
                for (var i = frame.Start; i < itemCount - 2; i += 2)
                {
                    // Hashes cheaply reject nonmatches before comparing scalar text.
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
                // Complex keys are excluded because duplicate detection targets scalar keys.
                if (items[i] is YamlScalar other)
                {
                    set.Add(other.Value);
                }
            }

            frame.KeySetActive = true;
        }

        // The set reports duplicates after the mapping crosses the linear-scan threshold.
        if (!keySets[depth - 1].Add(key.Value))
        {
            ThrowDuplicate(key.Value);
        }
    }

    /// <summary>Gets a cleared ordinal key set for a nesting level.</summary>
    /// <param name="level">Zero-based container nesting level.</param>
    /// <returns>The reusable key set.</returns>
    private HashSet<string> GetKeySet(int level)
    {
        // Expand per-depth storage only when a newly nested mapping needs it.
        if (level >= keySets.Length)
        {
            Array.Resize(
                ref keySets,
                Math.Max(
                    level + 1,
                    keySets.Length * 2));
        }

        var set = keySets[level];
        if (set is null)
        {
            // Reuse a set for this nesting level after creating it only on first use.
            set = [with(StringComparer.Ordinal)];
            keySets[level] = set;
        }

        set.Clear();
        return set;
    }

    /// <summary>Throws an error for a duplicate scalar mapping key.</summary>
    /// <param name="key">Duplicate key text.</param>
    [DoesNotReturn]
    private static void ThrowDuplicate(string key)
    {
        throw new YamlException($"Duplicate mapping key '{key}'.");
    }

    /// <summary>Clears references and resets reusable parse storage, trimming oversized buffers.</summary>
    private void Reset()
    {
        Array.Clear(
            items,
            0,
            itemHighWater);
        Array.Clear(
            frames,
            0,
            frameHighWater);
        frameHighWater = 0;
        depth = 0;
        itemHighWater = 0;
        itemCount = 0;
        // Trim unusually large buffers so one large document does not pin memory per thread.
        if (items.Length > 4096)
        {
            items = new YamlNode[64];
            hashes = new ulong[64];
        }

        // Keep ordinary frame capacity after unusually deep parses.
        if (frames.Length > 256)
        {
            frames = new Frame[16];
        }

        // Clearing the whole table is cheaper once a large fraction of slots was touched.
        if (internUsedCount > InternTableSize / 4)
        {
            Array.Clear(
                internTable,
                0,
                internTable.Length);
        }
        // Sparse parses clear only the occupied slots to reduce reset work.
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
            // An unused nesting level has no set state to reset.
            if (set is not null)
            {
                var large = set.Count > 256;
                set.Clear();
                // Release oversized hash tables while retaining ordinary reusable sets.
                if (large)
                {
                    set.TrimExcess();
                }
            }
        }
    }
}
