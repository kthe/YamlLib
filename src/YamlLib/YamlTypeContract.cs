namespace YamlLib;

/// <summary>Parses and directly assigns a common scalar member without boxing its value.</summary>
/// <param name="instance">The destination object.</param>
/// <param name="text">The decoded scalar text.</param>
/// <param name="isNull">Whether the token represents a plain YAML null.</param>
/// <returns>True when assignment succeeded, or false to use the normal scalar conversion pipeline.</returns>
public delegate bool YamlScalarMemberSetter(
    object instance,
    ReadOnlySpan<char> text,
    bool isNull);

/// <summary>A direct-access member contract emitted by the YAML source generator.</summary>
public sealed class YamlMemberContract
{
    /// <summary>Creates metadata for a mutable member.</summary>
    /// <param name="name">The CLR member name.</param>
    /// <param name="type">The member's value type.</param>
    /// <param name="setter">A direct assignment delegate.</param>
    /// <param name="yamlName">An explicit YAML name, or null to apply the naming policy.</param>
    public YamlMemberContract(
        string name,
        Type type,
        Action<object, object?> setter,
        string? yamlName = null)
        : this(
        name,
        type,
        setter,
        yamlName,
        null)
    {
    }

    /// <summary>Creates metadata with an optional unboxed scalar assignment fast path.</summary>
    /// <param name="name">The CLR member name.</param>
    /// <param name="type">The member's value type.</param>
    /// <param name="setter">A direct assignment delegate for general values.</param>
    /// <param name="yamlName">An explicit YAML name, or null to apply the naming policy.</param>
    /// <param name="scalarSetter">An unboxed scalar assignment delegate, or null for general conversion.</param>
    public YamlMemberContract(
        string name,
        Type type,
        Action<object, object?> setter,
        string? yamlName,
        YamlScalarMemberSetter? scalarSetter)
    {
        YamlGuard.ThrowIfNull(name);
        YamlGuard.ThrowIfNull(type);
        YamlGuard.ThrowIfNull(setter);
        Name = name;
        Type = type;
        Setter = setter;
        YamlName = yamlName;
        ScalarSetter = scalarSetter;
    }

    internal string Name
    {
        get;
    }
    internal Type Type
    {
        get;
    }
    internal Action<object, object?> Setter
    {
        get;
    }
    internal string? YamlName
    {
        get;
    }
    internal YamlScalarMemberSetter? ScalarSetter
    {
        get;
    }
}

/// <summary>Bridges generated factories and accessors to the existing token-based reader and writer.</summary>
public sealed class YamlTypeContract
{
    /// <summary>Wraps immutable generated construction delegates.</summary>
    /// <param name="info">The internal shape metadata.</param>
    private YamlTypeContract(YamlTypeInfo info) => Info = info;

    internal YamlTypeInfo Info
    {
        get;
    }
    internal YamlMemberContract[]? Members
    {
        get; private init;
    }
    internal Action<YamlSerializer, YamlWriter, object, int, IReadOnlyList<string>>? Writer
    {
        get; private init;
    }

    /// <summary>Creates an object contract with direct construction, assignment and writing delegates.</summary>
    /// <param name="type">The object type.</param>
    /// <param name="create">A public parameterless-constructor factory.</param>
    /// <param name="members">Members in serialization order; the array is copied.</param>
    /// <param name="write">Writer receiving options-adjusted member names and the current graph depth.</param>
    /// <returns>An immutable object contract.</returns>
    public static YamlTypeContract Object(
        Type type,
        Func<object> create,
        YamlMemberContract[] members,
        Action<YamlSerializer, YamlWriter, object, int, IReadOnlyList<string>> write)
    {
        YamlGuard.ThrowIfNull(type);
        YamlGuard.ThrowIfNull(create);
        YamlGuard.ThrowIfNull(members);
        YamlGuard.ThrowIfNull(write);
        YamlTypeContract result = new(new()
        {
            Type = type,
            Kind = YamlTypeKind.Object,
            Create = create
        })
        {
            Members = (YamlMemberContract[])members.Clone(),
            Writer = write,
        };
        return result;
    }

    /// <summary>Creates a sequence contract backed by direct collection delegates.</summary>
    /// <param name="type">The final sequence type.</param>
    /// <param name="elementType">The element type.</param>
    /// <param name="create">Creates the mutable sequence buffer.</param>
    /// <param name="add">Appends an element to the buffer.</param>
    /// <param name="finish">Converts the buffer to the final type, or null for an identity conversion.</param>
    /// <returns>An immutable sequence contract.</returns>
    public static YamlTypeContract Collection(
        Type type,
        Type elementType,
        Func<object> create,
        Action<object, object?> add,
        Func<object, object>? finish = null)
    {
        YamlGuard.ThrowIfNull(type);
        YamlGuard.ThrowIfNull(elementType);
        YamlGuard.ThrowIfNull(create);
        YamlGuard.ThrowIfNull(add);
        YamlTypeContract result1 = new(new()
        {
            Type = type,
            Kind = YamlTypeKind.Collection,
            ElementType = elementType,
            Create = create,
            Add = add,
            Finish = finish
        });
        return result1;
    }

    /// <summary>Creates a dictionary contract with duplicate-key detection.</summary>
    /// <param name="type">The dictionary type.</param>
    /// <param name="keyType">The scalar key type.</param>
    /// <param name="valueType">The value type.</param>
    /// <param name="create">Creates an empty dictionary.</param>
    /// <param name="tryAdd">Adds a key and value, returning false for duplicate keys.</param>
    /// <param name="keyGetter">Reads the key of an enumerated pair.</param>
    /// <param name="valueGetter">Reads the value of an enumerated pair.</param>
    /// <returns>An immutable dictionary contract.</returns>
    public static YamlTypeContract Dictionary(
        Type type,
        Type keyType,
        Type valueType,
        Func<object> create,
        Func<object, object, object?, bool> tryAdd,
        Func<object, object?> keyGetter,
        Func<object, object?> valueGetter)
    {
        YamlGuard.ThrowIfNull(type);
        YamlGuard.ThrowIfNull(keyType);
        YamlGuard.ThrowIfNull(valueType);
        YamlGuard.ThrowIfNull(create);
        YamlGuard.ThrowIfNull(tryAdd);
        YamlGuard.ThrowIfNull(keyGetter);
        YamlGuard.ThrowIfNull(valueGetter);
        YamlTypeContract result2 = new(new()
        {
            Type = type,
            Kind = YamlTypeKind.Dictionary,
            KeyType = keyType,
            ElementType = valueType,
            Create = create,
            TryAdd = tryAdd,
            KeyGetter = keyGetter,
            ValueGetter = valueGetter
        });
        return result2;
    }

    /// <summary>Writes a nested generated value through the serializer's normal depth-checked pipeline.</summary>
    /// <param name="serializer">The active serializer.</param>
    /// <param name="writer">The active YAML writer.</param>
    /// <param name="value">The value, or null.</param>
    /// <param name="type">The declared value type.</param>
    /// <param name="depth">The nested value's graph depth.</param>
    public static void WriteValue(
        YamlSerializer serializer,
        YamlWriter writer,
        object? value,
        Type type,
        int depth)
    {
        YamlGuard.ThrowIfNull(serializer);
        YamlGuard.ThrowIfNull(writer);
        YamlGuard.ThrowIfNull(type);
        serializer.WriteGeneratedValue(
            writer,
            value,
            type,
            depth);
    }

    /// <summary>Parses a generated decimal member with the runtime's invariant floating-point syntax.</summary>
    /// <param name="text">The scalar text to parse.</param>
    /// <param name="value">Receives the parsed decimal when successful.</param>
    /// <returns>True when parsing succeeds.</returns>
    public static bool TryParseDecimal(
        ReadOnlySpan<char> text,
        out decimal value)
    {
        // Retain the portable string overload for the .NET Standard targets.
#if NETSTANDARD2_0 || NETSTANDARD2_1
        bool parsed = decimal.TryParse(
            text.ToString(),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);
#else
        bool parsed = decimal.TryParse(
            text,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);
#endif
        return parsed;
    }
}
