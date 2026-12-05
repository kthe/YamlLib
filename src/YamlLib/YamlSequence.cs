using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace YamlLib;

/// <summary>An ordered sequence of nodes.</summary>
public sealed class YamlSequence : YamlNode, IList<YamlNode>
{
    private YamlNode[] items = [];
    private int count;
    private int version;

    /// <summary>Creates an empty sequence.</summary>
    public YamlSequence()
    {
    }

    /// <summary>Creates a sequence containing the specified nodes.</summary>
    /// <param name="items">Nodes to add in order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> or an item is <see langword="null"/>.</exception>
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
        get
        {
            return properties;
        }
        set
        {
            properties = value;
        }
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

    /// <summary>Gets the number of nodes in this sequence.</summary>
    public int Count
    {
        get
        {
            return count;
        }
    }

    /// <summary>Gets whether this sequence is read-only. Always returns <see langword="false"/>.</summary>
    public bool IsReadOnly
    {
        get
        {
            return false;
        }
    }

    /// <summary>Gets or sets the node at the specified zero-based index.</summary>
    /// <param name="index">Zero-based index of the node.</param>
    /// <returns>The node at the specified index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the sequence.</exception>
    public new YamlNode this[int index]
    {
        get
        {
            // Unsigned comparison rejects negative and too-large indexes in one check.
            if ((uint)index >= (uint)count)
            {
                ThrowIndexOutOfRange(index);
            }

            var item = items[index];
            return item;
        }

        set
        {
            // Match the getter's bounds rule before validating or storing the new node.
            if ((uint)index >= (uint)count)
            {
                ThrowIndexOutOfRange(index);
            }

            items[index] = value ?? throw new ArgumentNullException(nameof(value));
            version++;
        }
    }

    /// <summary>Adds a node to the end of the sequence.</summary>
    /// <param name="item">Node to add.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    public void Add(YamlNode item)
    {
        YamlGuard.ThrowIfNull(item);
        // Expand only when no free slot remains.
        if (count == items.Length)
        {
            Grow();
        }

        var itemIndex = count;
        count++;
        items[itemIndex] = item;
        version++;
    }

    /// <summary>Inserts a node at the specified zero-based index.</summary>
    /// <param name="index">Insertion index.</param>
    /// <param name="item">Node to insert.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the range from zero through <see cref="Count"/>.</exception>
    public void Insert(
        int index,
        YamlNode item)
    {
        YamlGuard.ThrowIfNull(item);
        // Permit insertion at Count, but reject all negative and larger indexes.
        if ((uint)index > (uint)count)
        {
            ThrowIndexOutOfRange(index);
        }

        // Reserve capacity before shifting existing entries.
        if (count == items.Length)
        {
            Grow();
        }

        // A tail insertion has nothing to shift.
        if (index < count)
        {
            Array.Copy(
                items,
                index,
                items,
                index + 1,
                count - index);
        }

        items[index] = item;
        count++;
        version++;
    }

    /// <summary>Removes all nodes from the sequence.</summary>
    public void Clear()
    {
        Array.Clear(
            items,
            0,
            count);
        count = 0;
        version++;
    }

    /// <summary>Determines whether the sequence contains the specified node.</summary>
    /// <param name="item">Node to find.</param>
    /// <returns>Whether the node is present.</returns>
    public bool Contains(YamlNode item)
    {
        bool result = IndexOf(item) >= 0;
        return result;
    }

    /// <summary>Copies the sequence elements to an array, starting at the specified array index.</summary>
    /// <param name="array">Destination array.</param>
    /// <param name="arrayIndex">Starting index in the destination.</param>
    /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is negative.</exception>
    /// <exception cref="ArgumentException">The destination array does not have enough space.</exception>
    public void CopyTo(
        YamlNode[] array,
        int arrayIndex)
    {
        Array.Copy(
            items,
            0,
            array,
            arrayIndex,
            count);
    }

    /// <summary>Returns the index of the first matching node, or -1 if it is not present.</summary>
    /// <param name="item">Node to find.</param>
    /// <returns>The index, or minus one if absent.</returns>
    public int IndexOf(YamlNode item)
    {
        int result1 = Array.IndexOf(
            items,
            item,
            0,
            count);
        return result1;
    }

    /// <summary>Removes the first occurrence of the specified node.</summary>
    /// <param name="item">Node to remove.</param>
    /// <returns><see langword="true"/> if the node was removed.</returns>
    public bool Remove(YamlNode item)
    {
        var index = IndexOf(item);
        // A missing item leaves the collection version unchanged.
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    /// <summary>Removes the node at the specified zero-based index.</summary>
    /// <param name="index">Index of the node to remove.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the sequence.</exception>
    public void RemoveAt(int index)
    {
        // Reject negative and past-end indexes before changing the collection.
        if ((uint)index >= (uint)count)
        {
            ThrowIndexOutOfRange(index);
        }

        count--;
        // Shift only when later items need to fill the removed slot.
        if (index < count)
        {
            Array.Copy(
                items,
                index + 1,
                items,
                index,
                count - index);
        }

        items[count] = null!;
        version++;
    }

    /// <summary>Returns an enumerator over the sequence nodes in order.</summary>
    /// <returns>An enumerator over the nodes.</returns>
    public IEnumerator<YamlNode> GetEnumerator()
    {
        IEnumerator<YamlNode> result2 = Enumerate(version);
        return result2;
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator()
    {
        IEnumerator result3 = GetEnumerator();
        return result3;
    }

    /// <summary>Writes this sequence to a YAML writer.</summary>
    /// <param name="writer">Destination writer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The node graph contains a cycle or exceeds the supported depth.</exception>
    public override void WriteTo(YamlWriter writer)
    {
        YamlGuard.ThrowIfNull(writer);
        using var visit = EnterWrite(this);
        writer.WriteStartSequence();
        var nodes = items;
        for (var i = 0; i < count; i++)
        {
            var node = nodes[i];
            // Unboxed plain scalars can be written directly without recursive dispatch.
            if (node is YamlScalar { PlainText: { } plain })
            {
                // Canonicalize null text so sequence items use the same null representation.
                if (YamlScalarResolver.IsNullLiteral(plain))
                {
                    writer.WriteScalarItem(
                        "null",
                        rawValue: true);
                }
                // Preserve type-looking plain values as raw YAML scalars.
                else
                {
                    writer.WriteScalarItem(
                        plain,
                        YamlScalarResolver.IsPlainNonString(plain));
                }

                continue;
            }

            node.WriteTo(writer);
        }

        writer.WriteEndSequence();
    }

    /// <summary>Creates a deep copy of this sequence and its nodes.</summary>
    /// <returns>The cloned sequence.</returns>
    public override YamlNode DeepClone()
    {
        using var visit = EnterClone(this);
        var clone = new YamlSequence { Tag = Tag, Anchor = Anchor, IsFlow = IsFlow };
        // Empty clones can retain their initial storage without allocation.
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
    /// <param name="nodes">Nodes to adopt.</param>
    internal void AdoptItems(YamlNode[] nodes)
    {
        items = nodes;
        count = nodes.Length;
        version++;
    }

    /// <summary>Throws an exception for an invalid sequence index.</summary>
    /// <param name="index">Invalid index.</param>
    [DoesNotReturn]
    private static void ThrowIndexOutOfRange(int index)
    {
        throw new ArgumentOutOfRangeException(
            nameof(index),
            index,
            "Index was out of range. Must be non-negative and less than the size of the collection.");
    }

    /// <summary>Grows the sequence's item storage.</summary>
    private void Grow()
    {
        Array.Resize(
            ref items,
            count == 0 ? 4 : count * 2);
    }

    /// <summary>Enumerates items while detecting concurrent modifications.</summary>
    /// <param name="expectedVersion">Collection version captured when enumeration began.</param>
    /// <returns>An enumerator over the items.</returns>
    private IEnumerator<YamlNode> Enumerate(int expectedVersion)
    {
        for (var i = 0; ; i++)
        {
            // Mutation invalidates enumeration before any further item is observed.
            if (expectedVersion != version)
            {
                throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
            }

            // Stop after checking mutation so a changed empty collection still throws.
            if (i >= count)
            {
                yield break;
            }

            yield return items[i];
        }
    }
}
