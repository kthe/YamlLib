using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace YamlLib;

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
        get
        {
            NodeProperties? result1 = extra is Indexed indexed ? indexed.Properties : Unsafe.As<NodeProperties>(extra);
            return result1;
        }
        set
        {
            // Keep metadata attached to the index holder when both share the same field.
            if (extra is Indexed indexed)
            {
                indexed.Properties = value;
            }
            // Before an index exists, the field stores metadata directly.
            else
            {
                extra = value;
            }
        }
    }

    private Dictionary<string, int>? KeyIndex
    {
        get
        {
            Dictionary<string, int>? result2 = extra is Indexed indexed ? indexed.Map : null;
            return result2;
        }
        set
        {
            // Releasing the index restores the metadata-only representation.
            if (extra is Indexed indexed)
            {
                // Retain metadata while dropping only the derived lookup cache.
                if (value is null)
                {
                    extra = indexed.Properties;
                }
                // Reuse the holder when replacing an already-built index.
                else
                {
                    indexed.Map = value;
                }
            }
            else if (value is not null)
            {
                // Create the wrapper only when it can hold a concrete lookup map.
                extra = new Indexed { Properties = Unsafe.As<NodeProperties>(extra), Map = value };
            }
        }
    }

    /// <summary>Holds mapping metadata alongside a lazily created key index.</summary>
    private sealed class Indexed
    {
        public NodeProperties? Properties;
        public Dictionary<string, int> Map = null!;
    }

    /// <summary>Gets or sets flow-style metadata; writing uses block style regardless.</summary>
    public bool IsFlow
    {
        get
        {
            return IsFlowCore;
        }
        set
        {
            IsFlowCore = value;
        }
    }

    /// <summary>Gets the number of entries in this mapping.</summary>
    public int Count
    {
        get
        {
            return count;
        }
    }

    /// <summary>Gets the mapping keys in insertion order.</summary>
    public IEnumerable<YamlNode> Keys
    {
        get
        {
            IEnumerable<YamlNode> result3 = EnumerateKeys();
            return result3;
        }
    }

    /// <summary>Gets or sets a value by scalar string key.</summary>
    /// <param name="key">Mapping key.</param>
    /// <returns>The value associated with <paramref name="key"/>.</returns>
    /// <exception cref="KeyNotFoundException">The key does not exist when getting the value.</exception>
    public new YamlNode this[string key]
    {
        get
        {
            YamlNode result4 = TryGetValue(
            key,
            out var value) ? value : throw new KeyNotFoundException($"Key '{key}' was not found.");
            return result4;
        }
        set
        {
            YamlGuard.ThrowIfNull(value);
            var position = IndexOf(key);
            // Replacing an existing entry preserves insertion order and its original key node.
            if (position >= 0)
            {
                entries[position] = new(
                entries[position].Key,
                value);
                version++;
            }
            // New keys append so mapping enumeration remains insertion ordered.
            else
            {
                Add(
                new YamlScalar(key),
                value);
            }
        }
    }

    /// <summary>Adds an entry with a string key.</summary>
    /// <param name="key">Scalar string key.</param>
    /// <param name="value">Value node.</param>
    /// <exception cref="ArgumentException">A scalar key with the same text already exists.</exception>
    public void Add(
        string key,
        YamlNode value)
    {
        Add(
            new YamlScalar(key),
            value);
    }

    /// <summary>Adds an entry with a node key and value.</summary>
    /// <param name="key">Key node.</param>
    /// <param name="value">Value node.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A scalar key with the same text already exists.</exception>
    public void Add(
        YamlNode key,
        YamlNode value)
    {
        YamlGuard.ThrowIfNull(key);
        YamlGuard.ThrowIfNull(value);
        // Duplicate checks apply only to scalar keys, the keys this string index can represent.
        if (key is YamlScalar scalar && IndexOf(scalar.Value) >= 0)
        {
            throw new ArgumentException(
                $"Duplicate key '{scalar.Value}'.",
                nameof(key));
        }

        Append(
            key,
            value);
        // Keep an already-built index synchronized without forcing one for small mappings.
        if (KeyIndex is { } map && key is YamlScalar added)
        {
            map[added.Value] = count - 1;
        }
    }

    /// <summary>Determines whether this mapping contains the specified scalar string key.</summary>
    /// <param name="key">Key to find.</param>
    /// <returns>Whether the key exists.</returns>
    public bool ContainsKey(string key)
    {
        bool result5 = IndexOf(key) >= 0;
        return result5;
    }

    /// <summary>Gets the value associated with a scalar string key.</summary>
    /// <param name="key">Key to look up.</param>
    /// <param name="value">When successful, the associated value; otherwise, <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if the key exists.</returns>
    public bool TryGetValue(
        string key,
        [NotNullWhen(true)] out YamlNode? value)
    {
        var position = IndexOf(key);
        value = position >= 0 ? entries[position].Value : null;
        // A mapping cannot contain null values, so this also reflects whether lookup succeeded.
        var found = value is not null;
        return found;
    }

    /// <summary>Removes the entry with the specified scalar string key.</summary>
    /// <param name="key">Key to remove.</param>
    /// <returns><see langword="true"/> if an entry was removed.</returns>
    public bool Remove(string key)
    {
        var position = IndexOf(key);
        // Do not change versions or cache state when the requested key is absent.
        if (position < 0)
        {
            return false;
        }

        count--;
        // Shift only when removal leaves entries after the removed slot.
        if (position < count)
        {
            Array.Copy(
                entries,
                position + 1,
                entries,
                position,
                count - position);
        }

        entries[count] = default;
        KeyIndex = null;
        version++;
        return true;
    }

    /// <summary>Removes all entries from this mapping.</summary>
    public void Clear()
    {
        Array.Clear(
            entries,
            0,
            count);
        count = 0;
        KeyIndex = null;
        version++;
    }

    /// <summary>Returns an enumerator over mapping entries in insertion order.</summary>
    /// <returns>An enumerator over the entries.</returns>
    public IEnumerator<KeyValuePair<YamlNode, YamlNode>> GetEnumerator()
    {
        IEnumerator<KeyValuePair<YamlNode, YamlNode>> result6 = Enumerate(version);
        return result6;
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator()
    {
        IEnumerator result7 = GetEnumerator();
        return result7;
    }

    /// <summary>Writes this mapping to a YAML writer.</summary>
    /// <param name="writer">Destination writer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The node graph contains a cycle or exceeds the supported depth.</exception>
    /// <exception cref="NotSupportedException">A mapping key is not a scalar.</exception>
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
            // Non-scalar keys have no supported textual serialization.
            if (key is not YamlScalar scalar)
            {
                throw new NotSupportedException("Only scalar mapping keys can be written.");
            }

            // Combine common unboxed scalar values into one writer operation.
            if (value is YamlScalar { PlainText: { } plain })
            {
                // Untagged plain value: emit "key: value" in one call instead of property name + scalar.
                // Normalize plain null spellings so scalar entries match regular scalar output.
                if (YamlScalarResolver.IsNullLiteral(plain))
                {
                    writer.WriteScalarEntry(
                        scalar.KeyText,
                        "null",
                        rawValue: true);
                }
                // Preserve YAML typing for plain non-string values in the combined write.
                else
                {
                    writer.WriteScalarEntry(
                        scalar.KeyText,
                        plain,
                        YamlScalarResolver.IsPlainNonString(plain));
                }

                continue;
            }

            writer.WritePropertyName(scalar.KeyText);
            value.WriteTo(writer);
        }

        writer.WriteEndMapping();
    }

    /// <summary>Creates a deep copy of this mapping and its entries.</summary>
    /// <returns>The cloned mapping.</returns>
    public override YamlNode DeepClone()
    {
        using var visit = EnterClone(this);
        var clone = new YamlMapping { Tag = Tag, Anchor = Anchor, IsFlow = IsFlow };
        // Empty clones need no replacement array; nonempty clones own exact-sized storage.
        if (count > 0)
        {
            var copies = new KeyValuePair<YamlNode, YamlNode>[count];
            for (var i = 0; i < count; i++)
            {
                copies[i] = new(
                    entries[i].Key.DeepClone(),
                    entries[i].Value.DeepClone());
            }

            clone.entries = copies;
            clone.count = count;
        }

        return clone;
    }

    /// <summary>Adds an entry without checking for a duplicate scalar key.</summary>
    /// <param name="key">Key node.</param>
    /// <param name="value">Value node.</param>
    internal void AddUnchecked(
        YamlNode key,
        YamlNode value)
    {
        Append(
            key,
            value);
        // Update the derived index if it was previously materialized.
        if (KeyIndex is { } map && key is YamlScalar scalar)
        {
            map.TryAdd(
                scalar.Value,
                count - 1);
        }
    }

    /// <summary>Takes ownership of an exactly sized entry array built by the parser.</summary>
    /// <param name="items">Entries to adopt.</param>
    internal void AdoptEntries(KeyValuePair<YamlNode, YamlNode>[] items)
    {
        entries = items;
        count = items.Length;
        KeyIndex = null;
        version++;
    }

    /// <summary>Appends an entry, growing storage and updating the version.</summary>
    /// <param name="key">Key node.</param>
    /// <param name="value">Value node.</param>
    private void Append(
        YamlNode key,
        YamlNode value)
    {
        // Grow geometrically only when the current entry buffer is full.
        if (count == entries.Length)
        {
            Array.Resize(
                ref entries,
                count == 0 ? 4 : count * 2);
        }

        var entryIndex = count;
        count++;
        entries[entryIndex] = new(
            key,
            value);
        version++;
    }

    /// <summary>Enumerates entries while detecting concurrent modifications.</summary>
    /// <param name="expectedVersion">Collection version captured when enumeration began.</param>
    /// <returns>An enumerator over entries.</returns>
    private IEnumerator<KeyValuePair<YamlNode, YamlNode>> Enumerate(int expectedVersion)
    {
        for (var i = 0; ; i++)
        {
            // Fail before yielding another item if mutation invalidated this enumerator.
            if (expectedVersion != version)
            {
                throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
            }

            // Stop only after the version check, matching collection enumerator behavior.
            if (i >= count)
            {
                yield break;
            }

            yield return entries[i];
        }
    }

    /// <summary>Enumerates mapping keys in insertion order.</summary>
    /// <returns>The sequence of keys.</returns>
    private IEnumerable<YamlNode> EnumerateKeys()
    {
        foreach (var entry in this)
        {
            yield return entry.Key;
        }
    }

    /// <summary>Locates a scalar key, using a lazily built index for larger mappings.</summary>
    /// <param name="key">Scalar text to find.</param>
    /// <returns>The entry index, or minus one if absent.</returns>
    private int IndexOf(string key)
    {
        YamlGuard.ThrowIfNull(key);
        // Large mappings amortize the allocation cost of a lookup index.
        if (count > IndexThreshold)
        {
            var map = KeyIndex;
            // Build and cache the index on its first large-map lookup.
            if (map is null)
            {
                var builtIndex = BuildIndex();
                map = builtIndex;
                KeyIndex = builtIndex;
            }

            var index = map.TryGetValue(
                key,
                out var found) ? found : -1;
            return index;
        }

        for (var i = 0; i < count; i++)
        {
            // Small mappings avoid index allocation and compare only scalar key values.
            if (entries[i].Key is YamlScalar scalar && scalar.Value == key)
            {
                return i;
            }
        }

        int result8 = -1;
        return result8;
    }

    /// <summary>Builds an ordinal lookup of scalar key text to entry index.</summary>
    /// <returns>The key index.</returns>
    private Dictionary<string, int> BuildIndex()
    {
        var result = new Dictionary<string, int>(
            count,
            StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            // Ignore complex keys because the string lookup API cannot address them.
            if (entries[i].Key is YamlScalar scalar)
            {
                result.TryAdd(
                    scalar.Value,
                    i);
            }
        }

        return result;
    }
}
