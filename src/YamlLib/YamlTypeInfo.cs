using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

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

internal sealed class YamlPropertyInfo
{
    public required string Name { get; init; }

    public required Type PropertyType { get; init; }

    public required int Index { get; init; }

    public Lazy<Action<object, object?>>? SetterFactory { get; init; }
    public Action<object, object?>? Setter => SetterFactory?.Value;

    public Lazy<YamlScalarSetter?>? ScalarSetterFactory { get; init; }

    public YamlScalarSetter? SetScalar => ScalarSetterFactory?.Value;

    public int ConstructorParameter { get; set; } = -1;

    public YamlTypeInfo? TypeInfo { get; set; }
}

internal sealed class YamlTypeInfo
{
    public required Type Type { get; init; }

    public required YamlTypeKind Kind { get; init; }

    public ScalarCode Scalar { get; init; }

    public Type? ElementType { get; init; }

    public Type? KeyType { get; init; }

    public YamlTypeInfo? Element { get; set; }

    public YamlTypeInfo? Key { get; set; }

    public Func<object>? Create { get; init; }

    /// <summary>Collection add (instance, item).</summary>
    public Action<object, object?>? Add { get; init; }

    /// <summary>Dictionary try-add (instance, key, value) returning false on duplicates.</summary>
    public Func<object, object, object?, bool>? TryAdd { get; init; }

    /// <summary>Converts the intermediate list to the final collection (arrays).</summary>
    public Func<object, object>? Finish { get; init; }

    public Func<object, object?>? KeyGetter { get; init; }

    public Func<object, object?>? ValueGetter { get; init; }

    public YamlPropertyInfo[] Properties { get; init; } = [];

    public Lazy<Action<YamlSerializer, YamlWriter, object, int>>? ObjectWriterFactory { get; init; }

    public Action<YamlSerializer, YamlWriter, object, int>? WriteObject => ObjectWriterFactory?.Value;

#if NETSTANDARD2_0 || NETSTANDARD2_1
    public Dictionary<string, YamlPropertyInfo> PropertyLookup { get; init; } = null!;
#else
    public Dictionary<string, YamlPropertyInfo>.AlternateLookup<ReadOnlySpan<char>> PropertyLookup { get; init; }
#endif

    public ConstructorInfo? Constructor { get; init; }

    public int ConstructorParameterCount { get; init; }

    public object?[]? ConstructorDefaults { get; init; }
}

internal sealed class YamlTypeCache(YamlSerializerOptions options)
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

    public YamlSerializerOptions Options => options;

    public YamlTypeInfo Get(Type type) => cache.TryGetValue(type, out var info) ? info : cache.GetOrAdd(type, Build(type));

    public YamlTypeInfo GetElement(YamlTypeInfo owner) => owner.Element ??= Get(owner.ElementType!);

    public YamlTypeInfo GetKey(YamlTypeInfo owner) => owner.Key ??= Get(owner.KeyType!);

    public YamlTypeInfo GetProperty(YamlPropertyInfo property) => property.TypeInfo ??= Get(property.PropertyType);

    private YamlTypeInfo Build(Type type)
    {
        if (typeof(YamlNode).IsAssignableFrom(type))
        {
            return new() { Type = type, Kind = YamlTypeKind.Node };
        }

        if (type == typeof(object))
        {
            return new() { Type = type, Kind = YamlTypeKind.Untyped };
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return new() { Type = type, Kind = YamlTypeKind.Nullable, ElementType = underlying };
        }

        if (ScalarCodes.TryGetValue(type, out var code))
        {
            return new() { Type = type, Kind = YamlTypeKind.Scalar, Scalar = code };
        }

        if (type.IsEnum)
        {
            return new() { Type = type, Kind = YamlTypeKind.Scalar, Scalar = ScalarCode.Enum };
        }

        if (type.IsArray)
        {
            if (type.GetArrayRank() != 1)
            {
                throw new NotSupportedException($"Multi-dimensional array '{type}' is not supported.");
            }

            var element = type.GetElementType()!;
            var listType = typeof(List<>).MakeGenericType(element);
            return BuildCollection(type, element, listType, listType.GetMethod(nameof(List<>.ToArray))!);
        }

        if ((FindGeneric(type, typeof(IDictionary<,>)) ?? FindGeneric(type, typeof(IReadOnlyDictionary<,>))) is { } dictionary)
        {
            return BuildDictionary(type, dictionary.GetGenericArguments());
        }

        if (FindGeneric(type, typeof(IEnumerable<>)) is { } enumerable)
        {
            var element = enumerable.GetGenericArguments()[0];
            Type concrete;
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
                concrete = type;
            }

            return BuildCollection(type, element, concrete, finish: null);
        }

        return BuildObject(type);
    }

    private static Type? FindGeneric(Type type, Type definition)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
        {
            return type;
        }

        foreach (var candidate in type.GetInterfaces())
        {
            if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == definition)
            {
                return candidate;
            }
        }

        return null;
    }

    private static YamlTypeInfo BuildCollection(Type type, Type element, Type concrete, MethodInfo? finish)
    {
        var collectionType = typeof(ICollection<>).MakeGenericType(element);
        Func<object>? create = null;
        Action<object, object?>? add = null;
        if (collectionType.IsAssignableFrom(concrete) && concrete.GetConstructor(Type.EmptyTypes) is not null)
        {
            create = CompileCreate(concrete);
            var instance = Expression.Parameter(typeof(object));
            var item = Expression.Parameter(typeof(object));
            add = Expression.Lambda<Action<object, object?>>(
                Expression.Call(
                    Expression.Convert(instance, collectionType),
                    collectionType.GetMethod(nameof(ICollection<>.Add))!,
                    Expression.Convert(item, element)),
                instance,
                item).Compile();
        }

        Func<object, object>? finisher = null;
        if (finish is not null)
        {
            var list = Expression.Parameter(typeof(object));
            finisher = Expression.Lambda<Func<object, object>>(
                Expression.Convert(Expression.Call(Expression.Convert(list, finish.DeclaringType!), finish), typeof(object)),
                list).Compile();
        }

        return new()
        {
            Type = type,
            Kind = YamlTypeKind.Collection,
            ElementType = element,
            Create = create,
            Add = add,
            Finish = finisher,
        };
    }

    private static YamlTypeInfo BuildDictionary(Type type, Type[] arguments)
    {
        var (keyType, valueType) = (arguments[0], arguments[1]);
        var concrete = type.IsInterface || type.IsAbstract ? typeof(Dictionary<,>).MakeGenericType(arguments) : type;
        var dictionaryType = typeof(IDictionary<,>).MakeGenericType(arguments);
        Func<object>? create = null;
        Func<object, object, object?, bool>? tryAdd = null;
        if (dictionaryType.IsAssignableFrom(concrete) && concrete.GetConstructor(Type.EmptyTypes) is not null)
        {
            create = CompileCreate(concrete);
            var instance = Expression.Parameter(typeof(object));
            var key = Expression.Parameter(typeof(object));
            var value = Expression.Parameter(typeof(object));
            var typed = Expression.Variable(dictionaryType);
            var typedKey = Expression.Variable(keyType);
            var result = Expression.Label(typeof(bool));
            var body = Expression.Block(
                [typed, typedKey],
                Expression.Assign(typed, Expression.Convert(instance, dictionaryType)),
                Expression.Assign(typedKey, Expression.Convert(key, keyType)),
                Expression.IfThen(
                    Expression.Call(typed, dictionaryType.GetMethod(nameof(IDictionary<,>.ContainsKey))!, typedKey),
                    Expression.Return(result, Expression.Constant(false))),
                Expression.Call(
                    typed,
                    dictionaryType.GetMethod(nameof(IDictionary<,>.Add), [keyType, valueType])!,
                    typedKey,
                    Expression.Convert(value, valueType)),
                Expression.Label(result, Expression.Constant(true)));
            tryAdd = Expression.Lambda<Func<object, object, object?, bool>>(body, instance, key, value).Compile();
        }

        var pairType = typeof(KeyValuePair<,>).MakeGenericType(arguments);
        return new()
        {
            Type = type,
            Kind = YamlTypeKind.Dictionary,
            KeyType = keyType,
            ElementType = valueType,
            Create = create,
            TryAdd = tryAdd,
            KeyGetter = CompileGetter(pairType, pairType.GetProperty(nameof(KeyValuePair<,>.Key))!),
            ValueGetter = CompileGetter(pairType, pairType.GetProperty(nameof(KeyValuePair<,>.Value))!),
        };
    }

    private YamlTypeInfo BuildObject(Type type)
    {
        var comparer = options.PropertyNameCaseInsensitive ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var byName = new Dictionary<string, YamlPropertyInfo>(comparer);
        var properties = new List<YamlPropertyInfo>();
        var members = new List<MemberInfo>();
        var clrNames = new Dictionary<string, YamlPropertyInfo>(StringComparer.OrdinalIgnoreCase);
        var flags = BindingFlags.Public | BindingFlags.Instance;

        foreach (var member in type.GetProperties(flags).Cast<MemberInfo>().Concat(type.GetFields(flags)))
        {
            if (member.IsDefined(typeof(YamlIgnoreAttribute)))
            {
                continue;
            }

            Type memberType;
            Lazy<Action<object, object?>>? setter = null;
            if (member is PropertyInfo property)
            {
                if (property.GetIndexParameters().Length != 0 || property.GetMethod is not { IsPublic: true })
                {
                    continue;
                }

                memberType = property.PropertyType;
                if (property.SetMethod is { IsPublic: true })
                {
                    setter = new(() => CompileSetter(type, property));
                }
            }
            else
            {
                var field = (FieldInfo)member;
                memberType = field.FieldType;
                if (!field.IsInitOnly)
                {
                    setter = new(() => CompileSetter(type, field));
                }
            }

            var name = member.GetCustomAttribute<YamlPropertyNameAttribute>()?.Name
                ?? options.PropertyNamingPolicy?.ConvertName(member.Name)
                ?? member.Name;
            var info = new YamlPropertyInfo
            {
                Name = name,
                PropertyType = memberType,
                Index = properties.Count,
                SetterFactory = setter,
                ScalarSetterFactory = setter is null ? null : new(() => YamlScalarSetterCompiler.TryCompile(type, member, memberType)),
            };
            if (!byName.TryAdd(name, info))
            {
                throw new InvalidOperationException($"Type '{type}' has more than one property named '{name}'.");
            }

            properties.Add(info);
            members.Add(member);
            clrNames.TryAdd(member.Name, info);
        }

        Func<object>? create = null;
        ConstructorInfo? constructor = null;
        object?[]? defaults = null;
        if (type.IsValueType || type.GetConstructor(Type.EmptyTypes) is not null)
        {
            create = type.IsAbstract || type.IsInterface ? null : CompileCreate(type);
        }
        else
        {
            constructor = type.GetConstructors().OrderByDescending(static c => c.GetParameters().Length).FirstOrDefault();
            if (constructor is not null)
            {
                var parameters = constructor.GetParameters();
                defaults = new object?[parameters.Length];
                for (var i = 0; i < parameters.Length; i++)
                {
                    var parameter = parameters[i];
                    if (parameter.Name is null || !clrNames.TryGetValue(parameter.Name, out var match) ||
                        match.PropertyType != parameter.ParameterType)
                    {
                        throw new NotSupportedException(
                            $"Constructor parameter '{parameter.Name}' of '{type}' does not match a property.");
                    }

                    match.ConstructorParameter = i;
                    defaults[i] = parameter.HasDefaultValue
                        ? parameter.DefaultValue
                        : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;
                }
            }
        }

        return new()
        {
            Type = type,
            Kind = YamlTypeKind.Object,
            Create = create,
            Properties = [.. properties],
            ObjectWriterFactory = new(() => YamlObjectWriterCompiler.Compile(type, members, properties, options.OmitNullValues)),
#if NETSTANDARD2_0 || NETSTANDARD2_1
            PropertyLookup = byName,
#else
            PropertyLookup = byName.GetAlternateLookup<ReadOnlySpan<char>>(),
#endif
            Constructor = constructor,
            ConstructorParameterCount = defaults?.Length ?? 0,
            ConstructorDefaults = defaults,
        };
    }

    private static Func<object> CompileCreate(Type type) =>
        Expression.Lambda<Func<object>>(Expression.Convert(Expression.New(type), typeof(object))).Compile();

    private static Func<object, object?> CompileGetter(Type declaringType, MemberInfo member)
    {
        var instance = Expression.Parameter(typeof(object));
        var access = Expression.MakeMemberAccess(Expression.Convert(instance, declaringType), member);
        return Expression.Lambda<Func<object, object?>>(Expression.Convert(access, typeof(object)), instance).Compile();
    }

    private static Action<object, object?> CompileSetter(Type declaringType, MemberInfo member)
    {
        if (declaringType.IsValueType)
        {
            // Setting through a compiled delegate would mutate a copy; reflection updates the boxed instance.
            return member is PropertyInfo property ? property.SetValue : ((FieldInfo)member).SetValue;
        }

        var memberType = member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;
        var instance = Expression.Parameter(typeof(object));
        var value = Expression.Parameter(typeof(object));
        var access = Expression.MakeMemberAccess(Expression.Convert(instance, declaringType), member);
        return Expression.Lambda<Action<object, object?>>(
            Expression.Assign(access, Expression.Convert(value, memberType)),
            instance,
            value).Compile();
    }
}
