using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Base type of the mutable YAML document object model.</summary>
public abstract class YamlNode
{
    private const int MaximumGraphDepth = YamlParser.MaximumMaxDepth;

    [ThreadStatic]
    private static NodeTraversal? activeWrite;

    [ThreadStatic]
    private static NodeTraversal? activeClone;

    /// <summary>Initializes a node for a supported derived type.</summary>
    private protected YamlNode()
    {
    }

    /// <summary>Tag metadata (for example <c>!!str</c>), or null. It affects scalar resolution but is not emitted.</summary>
    public string? Tag
    {
        get
        {
            string? result = Props?.Tag;
            return result;
        }
        set
        {
            var properties = Props;
            // Mutate private metadata in place so already-boxed nodes retain their storage.
            if (properties is { Shared: false } own)
            {
                own.Tag = value;
            }
            else if (value is not null)
            {
                // Copy shared/default metadata only when a non-null tag must be stored.
                Props = NodeProperties.CopyOf(
                properties,
                value,
                null);
            }
        }
    }

    /// <summary>Anchor name from the source, or null. Informational only; it is not written.</summary>
    public string? Anchor
    {
        get
        {
            string? result1 = Props?.Anchor;
            return result1;
        }
        set
        {
            var properties = Props;
            // Mutate private metadata in place so already-boxed nodes retain their storage.
            if (properties is { Shared: false } own)
            {
                own.Anchor = value;
            }
            else if (value is not null)
            {
                // Copy shared/default metadata only when a non-null anchor must be stored.
                Props = NodeProperties.CopyOf(
                properties,
                null,
                value);
            }
        }
    }

    // Tag, anchor, scalar style and the flow flag are stored out of line. The common case (plain/block, no tag
    // or anchor) needs no object; other style/flow combinations use shared read-only instances, and a private
    // instance is only created when a tag or anchor is set.
    private protected abstract NodeProperties? Props
    {
        get; set;
    }

    private protected YamlScalarStyle StyleCore
    {
        get
        {
            YamlScalarStyle result2 = Props is { } properties ? properties.Style : YamlScalarStyle.Plain;
            return result2;
        }
        set
        {
            var properties = Props;
            // Keep tag-bearing nodes on their mutable metadata instance.
            if (properties is { Shared: false } own)
            {
                own.Style = value;
            }
            // Style-only metadata can use canonical shared instances.
            else
            {
                Props = NodeProperties.Shareable(
                value,
                properties is not null && properties.IsFlow);
            }
        }
    }

    private protected bool IsFlowCore
    {
        get
        {
            bool result3 = Props is { IsFlow: true };
            return result3;
        }
        set
        {
            var properties = Props;
            // Preserve any tag or anchor while updating mutable style metadata.
            if (properties is { Shared: false } own)
            {
                own.IsFlow = value;
            }
            // Keep the default no-metadata case allocation-free.
            else
            {
                Props = NodeProperties.Shareable(
                properties is null ? YamlScalarStyle.Plain : properties.Style,
                value);
            }
        }
    }

    /// <summary>Gets a mapping value by scalar string key, or <see langword="null"/> when unavailable.</summary>
    /// <param name="key">Mapping key to look up.</param>
    /// <returns>The matching value, or null if unavailable.</returns>
    public YamlNode? this[string key]
    {
        get
        {
            YamlNode? result4 = this is YamlMapping mapping && mapping.TryGetValue(
            key,
            out var value) ? value : null;
            return result4;
        }
    }

    /// <summary>Gets a sequence item by index, or <see langword="null"/> when the node is not a sequence or the index is out of range.</summary>
    /// <param name="index">Zero-based sequence index.</param>
    /// <returns>The matching item, or null if unavailable.</returns>
    public YamlNode? this[int index]
    {
        get
        {
            YamlNode? result5 = this is YamlSequence sequence && (uint)index < (uint)sequence.Count ? sequence[index] : null;
            return result5;
        }
    }

    /// <summary>Parses one YAML document into a mutable node tree.</summary>
    /// <param name="yaml">YAML text to parse.</param>
    /// <param name="maxDepth">Maximum nesting depth.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <returns>The root node, or <see langword="null"/> when the input contains no document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDepth"/> or <paramref name="maxInputLength"/> is outside its supported range.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or contains multiple documents.</exception>
    public static YamlNode? Parse(
        string yaml,
        int maxDepth = YamlParser.DefaultMaxDepth,
        int maxInputLength = YamlParser.DefaultMaxInputLength)
    {
        YamlNode? result6 = Parse(
            yaml,
            maxDepth,
            maxInputLength,
            YamlParser.DefaultMaxAliasCount);
        return result6;
    }

    /// <summary>Parses one YAML document into a mutable node tree with explicit alias limits.</summary>
    /// <param name="yaml">YAML text to parse.</param>
    /// <param name="maxDepth">Maximum nesting depth.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <param name="maxAliasCount">Maximum number of aliases to accept.</param>
    /// <returns>The root node, or <see langword="null"/> when the input contains no document.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is outside its supported range.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, exceeds the alias limit, or contains multiple documents.</exception>
    public static YamlNode? Parse(
        string yaml,
        int maxDepth,
        int maxInputLength,
        int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(
            maxAliasCount,
            1);
        var builder = new YamlDomBuilder(
            collectAll: false,
            maxAliasCount);
        try
        {
            YamlParser.Parse(
                yaml,
                ref builder,
                maxDepth,
                maxInputLength);
        }
        finally
        {
            builder.Release();
        }

        YamlNode? result7 = builder.DocumentCount switch
        {
            0 => null,
            1 => builder.FirstDocument,
            _ => throw new YamlException("Expected a single YAML document but found several."),
        };
        return result7;
    }

    /// <summary>Parses every document in a YAML stream into mutable node trees.</summary>
    /// <param name="yaml">YAML stream to parse.</param>
    /// <param name="maxDepth">Maximum nesting depth.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <returns>The root node of each document, in input order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDepth"/> or <paramref name="maxInputLength"/> is outside its supported range.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or exceeds the alias limit.</exception>
    public static IReadOnlyList<YamlNode> ParseAll(
        string yaml,
        int maxDepth = YamlParser.DefaultMaxDepth,
        int maxInputLength = YamlParser.DefaultMaxInputLength)
    {
        IReadOnlyList<YamlNode> result8 = ParseAll(
            yaml,
            maxDepth,
            maxInputLength,
            YamlParser.DefaultMaxAliasCount);
        return result8;
    }

    /// <summary>Parses every document in a YAML stream into mutable node trees with explicit alias limits.</summary>
    /// <param name="yaml">YAML stream to parse.</param>
    /// <param name="maxDepth">Maximum nesting depth.</param>
    /// <param name="maxInputLength">Maximum number of UTF-16 characters to accept.</param>
    /// <param name="maxAliasCount">Maximum number of aliases to accept.</param>
    /// <returns>The root node of each document, in input order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="yaml"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A configured limit is outside its supported range.</exception>
    /// <exception cref="YamlException">The input is invalid, too long, or exceeds the alias limit.</exception>
    public static IReadOnlyList<YamlNode> ParseAll(
        string yaml,
        int maxDepth,
        int maxInputLength,
        int maxAliasCount = YamlParser.DefaultMaxAliasCount)
    {
        YamlGuard.ThrowIfNull(yaml);
        YamlGuard.ThrowIfLessThan(
            maxAliasCount,
            1);
        var builder = new YamlDomBuilder(
            collectAll: true,
            maxAliasCount);
        try
        {
            YamlParser.Parse(
                yaml,
                ref builder,
                maxDepth,
                maxInputLength);
        }
        finally
        {
            builder.Release();
        }

        var documents = builder.Documents;
        return documents;
    }

    /// <summary>Serializes this node as block-style YAML.</summary>
    /// <returns>The YAML representation of this node.</returns>
    /// <exception cref="YamlException">The node graph contains a cycle or exceeds the supported depth.</exception>
    /// <exception cref="NotSupportedException">The node contains a mapping key that is not a scalar.</exception>
    public string ToYaml()
    {
        var writer = YamlWriter.RentStringWriter();
        try
        {
            WriteTo(writer);
            var yaml = writer.ToString();
            return yaml;
        }
        finally
        {
            YamlWriter.ReturnStringWriter(writer);
        }
    }

    /// <summary>Returns the block-style YAML representation of this node.</summary>
    /// <returns>The YAML representation.</returns>
    public override string ToString()
    {
        string result9 = ToYaml();
        return result9;
    }

    /// <summary>Writes this node to a YAML writer.</summary>
    /// <param name="writer">Destination writer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    /// <exception cref="YamlException">The node graph contains a cycle or exceeds the supported depth.</exception>
    /// <exception cref="NotSupportedException">The node contains a mapping key that is not a scalar.</exception>
    public abstract void WriteTo(YamlWriter writer);

    /// <summary>Returns a deep copy of this node.</summary>
    /// <returns>A recursively cloned node.</returns>
    public abstract YamlNode DeepClone();

    /// <summary>Enters a node during writing, checking for cycles and excessive depth.</summary>
    /// <param name="node">Node being written.</param>
    /// <returns>A scope that leaves the traversal when disposed.</returns>
    private protected static NodeVisit EnterWrite(YamlNode node)
    {
        NodeVisit result10 = Enter(
            node,
            clone: false);
        return result10;
    }

    /// <summary>Enters a node during cloning, checking for cycles and excessive depth.</summary>
    /// <param name="node">Node being cloned.</param>
    /// <returns>A scope that leaves the traversal when disposed.</returns>
    private protected static NodeVisit EnterClone(YamlNode node)
    {
        NodeVisit result11 = Enter(
            node,
            clone: true);
        return result11;
    }

    /// <summary>Tracks a node in the current thread's active traversal.</summary>
    /// <param name="node">Node being visited.</param>
    /// <param name="clone">Whether this is a clone traversal rather than a write traversal.</param>
    /// <returns>A scope that removes the node when disposed.</returns>
    private static NodeVisit Enter(
        YamlNode node,
        bool clone)
    {
        NodeTraversal? traversal = clone ? activeClone : activeWrite;
        // Allocate a traversal only when the selected operation has no active stack.
        if (traversal is null)
        {
            traversal = new NodeTraversal();
            if (clone)
            {
                // Keep clone traversals isolated from write traversals.
                activeClone = traversal;
            }
            else
            {
                // Keep write traversals isolated from clone traversals.
                activeWrite = traversal;
            }
        }

        NodeTraversal? Reset()
        {
            // Cloning and writing use separate thread-local traversal stacks.
            if (clone)
            {
                activeClone = null;
                return null;
            }

            activeWrite = null;
            return null;
        }

        // Check the configured hard limit before attempting to grow the recursion stack.
        if (traversal.Depth >= MaximumGraphDepth)
        {
            // Clear only a just-created root traversal; nested callers still own the active scope.
            if (traversal.Depth == 0)
            {
                Reset();
            }

            throw new YamlException($"The node graph exceeds the maximum depth of {MaximumGraphDepth}; it may contain a cycle.");
        }

        // An active node indicates a back-edge, while revisiting a completed node is permitted.
        if (!traversal.Active.Add(node))
        {
            // Clear only a just-created root traversal; nested callers still own the active scope.
            if (traversal.Depth == 0)
            {
                Reset();
            }

            throw new YamlException("The node graph contains a cycle.");
        }

        traversal.Depth++;
        var visit = new NodeVisit(
            traversal,
            node,
            clone);
        return visit;
    }

    /// <summary>Scope that removes a node from an active traversal.</summary>
    private protected readonly struct NodeVisit : IDisposable
    {
        private readonly NodeTraversal traversal;
        private readonly YamlNode node;
        private readonly bool clone;

        /// <summary>Initializes a traversal scope.</summary>
        /// <param name="traversal">Active traversal state.</param>
        /// <param name="node">Node being visited.</param>
        /// <param name="clone">Whether this is a clone traversal.</param>
        internal NodeVisit(
            NodeTraversal traversal,
            YamlNode node,
            bool clone)
        {
            this.traversal = traversal;
            this.node = node;
            this.clone = clone;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            traversal.Active.Remove(node);
            traversal.Depth--;
            // Only the outermost scope owns and clears the thread-local traversal reference.
            if (traversal.Depth == 0)
            {
                // Clear the stack that was selected for this operation.
                if (clone)
                {
                    activeClone = null;
                }
                // Keep write and clone traversal state isolated.
                else
                {
                    activeWrite = null;
                }
            }
        }
    }

    /// <summary>Tracks active nodes and depth for cycle detection.</summary>
    private protected sealed class NodeTraversal
    {
        public readonly HashSet<YamlNode> Active = [with(NodeReferenceComparer.Instance)];
        public int Depth;
    }

    /// <summary>Compares nodes by object identity for traversal cycle detection.</summary>
    private sealed class NodeReferenceComparer : IEqualityComparer<YamlNode>
    {
        public static NodeReferenceComparer Instance { get; } = new();

        /// <inheritdoc/>
        public bool Equals(
            YamlNode? x,
            YamlNode? y)
        {
            bool result12 = ReferenceEquals(
                x,
                y);
            return result12;
        }

        /// <inheritdoc/>
        public int GetHashCode(YamlNode obj)
        {
            int result13 = RuntimeHelpers.GetHashCode(obj);
            return result13;
        }
    }

    /// <summary>Stores optional tag, anchor, scalar style, and collection style metadata.</summary>
    private protected sealed class NodeProperties
    {
        private static readonly NodeProperties?[] SharedInstances = CreateShared();

        public string? Tag;
        public string? Anchor;
        public YamlScalarStyle Style;
        public bool IsFlow;
        public bool Shared;

        /// <summary>Returns a read-only instance (or null for the default) carrying only style and flow.</summary>
        /// <param name="style">Scalar style to store.</param>
        /// <param name="isFlow">Flow-style metadata to store.</param>
        /// <returns>A shared metadata instance, a new instance for an unknown style, or null for defaults.</returns>
        public static NodeProperties? Shareable(
            YamlScalarStyle style,
            bool isFlow)
        {
            var index = ((int)style * 2) + (isFlow ? 1 : 0);
            NodeProperties? result14 = (uint)index < (uint)SharedInstances.Length
                ? SharedInstances[index]
                : new NodeProperties { Style = style, IsFlow = isFlow };
            return result14;
        }

        /// <summary>Creates mutable metadata preserving the source style and flow flag.</summary>
        /// <param name="source">Existing metadata, if any.</param>
        /// <param name="tag">Tag for the new metadata.</param>
        /// <param name="anchor">Anchor for the new metadata.</param>
        /// <returns>A mutable metadata instance.</returns>
        public static NodeProperties CopyOf(
            NodeProperties? source,
            string? tag,
            string? anchor)
        {
            NodeProperties result15 = new()
            {
                Tag = tag,
                Anchor = anchor,
                Style = source is null ? YamlScalarStyle.Plain : source.Style,
                IsFlow = source is not null && source.IsFlow,
            };
            return result15;
        }

        /// <summary>Creates shared immutable-by-convention instances for nondefault style combinations.</summary>
        /// <returns>The indexed array of shared metadata instances.</returns>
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
