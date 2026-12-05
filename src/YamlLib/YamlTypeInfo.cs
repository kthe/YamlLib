using System.Collections.Concurrent;
using System.Reflection;

namespace YamlLib;

/// <summary>Identifies the token conversion strategy for a CLR type.</summary>
internal enum YamlTypeKind : byte
{
    Scalar,
    Nullable,
    Object,
    Collection,
    Dictionary,
    Untyped,
    Node,
}

/// <summary>Identifies supported scalar conversions without repeated type inspection.</summary>
internal enum ScalarCode : byte
{
    String,
    Boolean,
    Char,
    SByte,
    Byte,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Int128,
    UInt128,
    Half,
    Single,
    Double,
    Decimal,
    Enum,
    Guid,
    DateTime,
    DateTimeOffset,
    DateOnly,
    TimeOnly,
    TimeSpan,
    Uri,
    Version,
}

/// <summary>Stores options-adjusted member names and lazily resolved conversion delegates.</summary>
internal sealed class YamlPropertyInfo
{
    public required string Name
    {
        get; init;
    }

    public required Type PropertyType
    {
        get; init;
    }

    public required int Index
    {
        get; init;
    }

    public Lazy<Action<object, object?>>? SetterFactory
    {
        get; init;
    }
    public Action<object, object?>? Setter
    {
        get
        {
            Action<object, object?>? result1 = SetterFactory?.Value;
            return result1;
        }
    }

    public Lazy<YamlScalarSetter?>? ScalarSetterFactory
    {
        get; init;
    }

    public YamlScalarSetter? SetScalar
    {
        get
        {
            YamlScalarSetter? result2 = ScalarSetterFactory?.Value;
            return result2;
        }
    }

    public int ConstructorParameter { get; set; } = -1;

    public YamlTypeInfo? TypeInfo
    {
        get; set;
    }
}

/// <summary>Holds a serializer-local shape used by the token reader and value writer.</summary>
internal sealed class YamlTypeInfo
{
    public required Type Type
    {
        get; init;
    }

    public required YamlTypeKind Kind
    {
        get; init;
    }

    public ScalarCode Scalar
    {
        get; init;
    }

    public Type? ElementType
    {
        get; init;
    }

    public Type? KeyType
    {
        get; init;
    }

    public YamlTypeInfo? Element
    {
        get; set;
    }

    public YamlTypeInfo? Key
    {
        get; set;
    }

    public Func<object>? Create
    {
        get; init;
    }

    /// <summary>Collection add (instance, item).</summary>
    public Action<object, object?>? Add
    {
        get; init;
    }

    /// <summary>Dictionary try-add (instance, key, value) returning false on duplicates.</summary>
    public Func<object, object, object?, bool>? TryAdd
    {
        get; init;
    }

    /// <summary>Converts the intermediate list to the final collection (arrays).</summary>
    public Func<object, object>? Finish
    {
        get; init;
    }

    public Func<object, object?>? KeyGetter
    {
        get; init;
    }

    public Func<object, object?>? ValueGetter
    {
        get; init;
    }

    public YamlPropertyInfo[] Properties { get; init; } = [];

    public Lazy<Action<YamlSerializer, YamlWriter, object, int>>? ObjectWriterFactory
    {
        get; init;
    }

    public Action<YamlSerializer, YamlWriter, object, int>? WriteObject
    {
        get
        {
            Action<YamlSerializer, YamlWriter, object, int>? result3 = ObjectWriterFactory?.Value;
            return result3;
        }
    }

#if NETSTANDARD2_0 || NETSTANDARD2_1
    public Dictionary<string, YamlPropertyInfo> PropertyLookup { get; init; } = null!;
#else
    public Dictionary<string, YamlPropertyInfo>.AlternateLookup<ReadOnlySpan<char>> PropertyLookup
    {
        get; init;
    }
#endif

    public ConstructorInfo? Constructor
    {
        get; init;
    }

    public int ConstructorParameterCount
    {
        get; init;
    }

    public object?[]? ConstructorDefaults
    {
        get; init;
    }
}

/// <summary>Caches generated or reflection-built shapes for one immutable options instance.</summary>
/// <param name="options">Options controlling contract selection and member naming.</param>
internal sealed partial class YamlTypeCache(YamlSerializerOptions options)
{
    private static readonly Dictionary<Type, ScalarCode> ScalarCodes = new()
    {
        [typeof(string)] = ScalarCode.String,
        [typeof(bool)] = ScalarCode.Boolean,
        [typeof(char)] = ScalarCode.Char,
        [typeof(sbyte)] = ScalarCode.SByte,
        [typeof(byte)] = ScalarCode.Byte,
        [typeof(short)] = ScalarCode.Int16,
        [typeof(ushort)] = ScalarCode.UInt16,
        [typeof(int)] = ScalarCode.Int32,
        [typeof(uint)] = ScalarCode.UInt32,
        [typeof(long)] = ScalarCode.Int64,
        [typeof(ulong)] = ScalarCode.UInt64,
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
        [typeof(Int128)] = ScalarCode.Int128,
        [typeof(UInt128)] = ScalarCode.UInt128,
        [typeof(Half)] = ScalarCode.Half,
#endif
        [typeof(float)] = ScalarCode.Single,
        [typeof(double)] = ScalarCode.Double,
        [typeof(decimal)] = ScalarCode.Decimal,
        [typeof(Guid)] = ScalarCode.Guid,
        [typeof(DateTime)] = ScalarCode.DateTime,
        [typeof(DateTimeOffset)] = ScalarCode.DateTimeOffset,
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
        [typeof(DateOnly)] = ScalarCode.DateOnly,
        [typeof(TimeOnly)] = ScalarCode.TimeOnly,
#endif
        [typeof(TimeSpan)] = ScalarCode.TimeSpan,
        [typeof(Uri)] = ScalarCode.Uri,
        [typeof(Version)] = ScalarCode.Version,
    };

    private readonly ConcurrentDictionary<Type, YamlTypeInfo> cache = new();

    public YamlSerializerOptions Options
    {
        get
        {
            return options;
        }
    }

    /// <summary>Resolves a shape, publishing one immutable contract per type.</summary>
    /// <param name="type">The requested CLR type.</param>
    /// <returns>The cached or newly built conversion shape.</returns>
    public YamlTypeInfo Get(Type type)
    {
        // Reuse an existing shape without rebuilding its reflection or generated delegates.
        if (cache.TryGetValue(
            type,
            out var info))
        {
            return info;
        }

        var built = Build(type);
        var cached = cache.GetOrAdd(
            type,
            built);
        return cached;
    }

    /// <summary>Resolves a sequence element, dictionary value or nullable underlying shape.</summary>
    /// <param name="owner">The containing shape.</param>
    /// <returns>The resolved element shape.</returns>
    public YamlTypeInfo GetElement(YamlTypeInfo owner)
    {
        var element = owner.Element;

        // Resolve recursive element shapes lazily, after publishing the containing contract.
        if (element is null)
        {
            element = Get(owner.ElementType!);
            owner.Element = element;
        }

        return element;
    }

    /// <summary>Resolves the scalar key shape of a dictionary.</summary>
    /// <param name="owner">The dictionary shape.</param>
    /// <returns>The resolved key shape.</returns>
    public YamlTypeInfo GetKey(YamlTypeInfo owner)
    {
        var key = owner.Key;

        // Delay key-shape resolution until a dictionary key is actually read.
        if (key is null)
        {
            key = Get(owner.KeyType!);
            owner.Key = key;
        }

        return key;
    }

    /// <summary>Resolves a member's value shape on first use.</summary>
    /// <param name="property">The member metadata.</param>
    /// <returns>The resolved member shape.</returns>
    public YamlTypeInfo GetProperty(YamlPropertyInfo property)
    {
        var info = property.TypeInfo;

        // A model may refer back to itself, so resolve member shapes only after creating its contract.
        if (info is null)
        {
            info = Get(property.PropertyType);
            property.TypeInfo = info;
        }

        return info;
    }

    /// <summary>Selects builtin, generated or fallback metadata in that order.</summary>
    /// <param name="type">The requested CLR type.</param>
    /// <returns>A serializer-local conversion shape.</returns>
    private YamlTypeInfo Build(Type type)
    {
        // DOM nodes retain their existing event-based representation instead of reflecting CLR members.
        if (typeof(YamlNode).IsAssignableFrom(type))
        {
            YamlTypeInfo result8 = new()
            {
                Type = type,
                Kind = YamlTypeKind.Node
            };
            return result8;
        }

        // An untyped target selects its runtime shape from the incoming YAML events.
        if (type == typeof(object))
        {
            YamlTypeInfo result9 = new()
            {
                Type = type,
                Kind = YamlTypeKind.Untyped
            };
            return result9;
        }

        // Nullable values share the underlying conversion while preserving a separate null path.
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            YamlTypeInfo result10 = new()
            {
                Type = type,
                Kind = YamlTypeKind.Nullable,
                ElementType = underlying
            };
            return result10;
        }

        // Built-in scalar rules take precedence over custom object contracts.
        if (ScalarCodes.TryGetValue(
            type,
            out var code))
        {
            YamlTypeInfo result11 = new()
            {
                Type = type,
                Kind = YamlTypeKind.Scalar,
                Scalar = code
            };
            return result11;
        }

        // Enum names and numeric representations use the established scalar conversion pipeline.
        if (type.IsEnum)
        {
            YamlTypeInfo result12 = new()
            {
                Type = type,
                Kind = YamlTypeKind.Scalar,
                Scalar = ScalarCode.Enum
            };
            return result12;
        }

        // Generated delegates replace reflection only after built-in shapes have been handled.
        if (options.TypeInfoResolver?.GetTypeInfo(type) is { } contract)
        {
            // A mismatched resolver result would bind delegates to the wrong CLR type.
            if (contract.Info.Type != type)
            {
                throw new InvalidOperationException($"Generated contract for '{type}' describes '{contract.Info.Type}'.");
            }

            YamlTypeInfo result13 = BuildGenerated(contract);
            return result13;
        }

        // Strict mode must not silently allocate or invoke reflection-based contracts.
        if (options.RequireGeneratedTypes)
        {
            throw new NotSupportedException($"Type '{type}' has no generated YAML contract. Add [YamlSerializable(typeof({type.Name}))] to the configured YamlSerializerContext.");
        }

        // Arrays require a mutable intermediate collection and a final conversion.
        if (type.IsArray)
        {
            // The streaming collection contract cannot populate multidimensional indexes.
            if (type.GetArrayRank() != 1)
            {
                throw new NotSupportedException($"Multi-dimensional array '{type}' is not supported.");
            }

            var element = type.GetElementType()!;
            var listType = typeof(List<>).MakeGenericType(element);
            YamlTypeInfo result14 = BuildCollection(
                type,
                element,
                listType,
                listType.GetMethod(nameof(List<>.ToArray))!);
            return result14;
        }

        // Resolve dictionary shapes before general enumeration so entries retain key/value semantics.
        if ((FindGeneric(
            type,
            typeof(IDictionary<,>)) ?? FindGeneric(
            type,
            typeof(IReadOnlyDictionary<,>))) is { } dictionary)
        {
            YamlTypeInfo result15 = BuildDictionary(
                type,
                dictionary.GetGenericArguments());
            return result15;
        }

        // Non-mapping enumerables use the sequence contract and declared element type.
        if (FindGeneric(
            type,
            typeof(IEnumerable<>)) is { } enumerable)
        {
            var element = enumerable.GetGenericArguments()[0];
            Type concrete;
            // Abstract sequence targets need a supported, assignable mutable implementation.
            if (type.IsInterface || type.IsAbstract)
            {
                var setType = typeof(HashSet<>).MakeGenericType(element);
                concrete = type.IsAssignableFrom(typeof(List<>).MakeGenericType(element))
                    ? typeof(List<>).MakeGenericType(element)
                    : type.IsAssignableFrom(setType)
                        ? setType
                        : throw new NotSupportedException($"Collection interface '{type}' is not supported.");
            }
            else
            {
                // A concrete collection must preserve its declared runtime identity.
                concrete = type;
            }

            YamlTypeInfo result16 = BuildCollection(
                type,
                element,
                concrete,
                finish: null);
            return result16;
        }

        YamlTypeInfo result17 = BuildObject(type);
        return result17;
    }

    /// <summary>Adapts generated delegates while isolating naming and nested caches per serializer.</summary>
    /// <param name="contract">The generated immutable contract.</param>
    /// <returns>A serializer-local shape without reflection or expression compilation.</returns>
    private YamlTypeInfo BuildGenerated(YamlTypeContract contract)
    {
        // Collection contracts have no named members or serializer-specific naming lookup to adapt.
        if (contract.Members is not { } members)
        {
            var source = contract.Info;
            YamlTypeInfo result18 = new()
            {
                Type = source.Type,
                Kind = source.Kind,
                ElementType = source.ElementType,
                KeyType = source.KeyType,
                Create = source.Create,
                Add = source.Add,
                Finish = source.Finish,
                TryAdd = source.TryAdd,
                KeyGetter = source.KeyGetter,
                ValueGetter = source.ValueGetter
            };
            return result18;
        }

        var comparer = options.PropertyNameCaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var lookup = new Dictionary<string, YamlPropertyInfo>(comparer);
        var properties = new YamlPropertyInfo[members.Length];
        var names = new string[members.Length];
        for (var i = 0; i < members.Length; i++)
        {
            var member = members[i];
            var name = member.YamlName ?? options.PropertyNamingPolicy?.ConvertName(member.Name) ?? member.Name;
            var scalarSetter = member.ScalarSetter;
            var property = new YamlPropertyInfo
            {
                Name = name,
                PropertyType = member.Type,
                Index = i,
                SetterFactory = new(() => member.Setter),
                ScalarSetterFactory = scalarSetter is null ? null :
                    new(() => new YamlScalarSetter(scalarSetter.Invoke))
            };
            // Generated members must obey the same options-adjusted duplicate-name check as reflected members.
            if (!lookup.TryAdd(
                name,
                property))
            {
                throw new InvalidOperationException($"Type '{contract.Info.Type}' has more than one property named '{name}'.");
            }


            names[i] = name;
            properties[i] = property;
        }
        YamlTypeInfo result19 = new()
        {
            Type = contract.Info.Type,
            Kind = YamlTypeKind.Object,
            Create = contract.Info.Create,
            Properties = properties,
            ObjectWriterFactory = new(() => (
                    serializer,
                    writer,
                    value,
                    depth) =>
                contract.Writer!(
                    serializer,
                    writer,
                    value,
                    depth,
                    names)),
#if NETSTANDARD2_0 || NETSTANDARD2_1
            PropertyLookup = lookup,
#else
            PropertyLookup = lookup.GetAlternateLookup<ReadOnlySpan<char>>(),
#endif
        };
        return result19;
    }

    /// <summary>Locates an implemented closed generic collection interface.</summary>
    /// <param name="type">The type to inspect.</param>
    /// <param name="definition">The open generic definition to locate.</param>
    /// <returns>The matching closed type, or null.</returns>
    private static Type? FindGeneric(
        Type type,
        Type definition)
    {
        // A directly declared closed generic shape needs no interface search.
        if (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
        {
            return type;
        }

        foreach (var candidate in type.GetInterfaces())
        {
            // Match the closed interface while retaining its concrete key or element arguments.
            if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == definition)
            {
                return candidate;
            }
        }

        return null;
    }
}
