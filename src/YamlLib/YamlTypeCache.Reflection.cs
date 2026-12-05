using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

/// <summary>Builds reflection-based collection and object contracts with compiled member accessors.</summary>
internal sealed partial class YamlTypeCache
{

    /// <summary>Compiles construction and insertion delegates for a reflection-based sequence.</summary>
    /// <param name="type">The declared sequence type.</param>
    /// <param name="element">The element type.</param>
    /// <param name="concrete">The mutable implementation used while reading.</param>
    /// <param name="finish">The optional buffer-to-result conversion method.</param>
    /// <returns>The collection conversion shape.</returns>
    private static YamlTypeInfo BuildCollection(
        Type type,
        Type element,
        Type concrete,
        MethodInfo? finish)
    {
        var collectionType = typeof(ICollection<>).MakeGenericType(element);
        Func<object>? create = null;
        Action<object, object?>? add = null;
        // Reading needs both a mutable collection interface and a callable parameterless constructor.
        if (collectionType.IsAssignableFrom(concrete) && concrete.GetConstructor(Type.EmptyTypes) is not null)
        {
            create = CompileCreate(concrete);
            var instance = Expression.Parameter(typeof(object));
            var item = Expression.Parameter(typeof(object));
            add = Expression.Lambda<Action<object, object?>>(
                Expression.Call(
                    Expression.Convert(
                        instance,
                        collectionType),
                    collectionType.GetMethod(nameof(ICollection<>.Add))!,
                    Expression.Convert(
                        item,
                        element)),
                instance,
                item).Compile();
        }

        Func<object, object>? finisher = null;
        // Arrays need finalization; ordinary mutable collections already have their final identity.
        if (finish is not null)
        {
            var list = Expression.Parameter(typeof(object));
            finisher = Expression.Lambda<Func<object, object>>(
                Expression.Convert(
                    Expression.Call(
                        Expression.Convert(
                            list,
                            finish.DeclaringType!),
                        finish),
                    typeof(object)),
                list).Compile();
        }

        YamlTypeInfo result20 = new()
        {
            Type = type,
            Kind = YamlTypeKind.Collection,
            ElementType = element,
            Create = create,
            Add = add,
            Finish = finisher,
        };
        return result20;
    }

    /// <summary>Compiles dictionary construction, duplicate-aware insertion and pair accessors.</summary>
    /// <param name="type">The declared dictionary type.</param>
    /// <param name="arguments">The key and value types, in that order.</param>
    /// <returns>The dictionary conversion shape.</returns>
    private static YamlTypeInfo BuildDictionary(
        Type type,
        Type[] arguments)
    {
        var keyType = arguments[0];
        var valueType = arguments[1];
        var concrete = type.IsInterface || type.IsAbstract ? typeof(Dictionary<,>).MakeGenericType(arguments) : type;
        var dictionaryType = typeof(IDictionary<,>).MakeGenericType(arguments);
        Func<object>? create = null;
        Func<object, object, object?, bool>? tryAdd = null;
        // Insertion delegates are usable only for constructible, mutable dictionary implementations.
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
                Expression.Assign(
                    typed,
                    Expression.Convert(
                        instance,
                        dictionaryType)),
                Expression.Assign(
                    typedKey,
                    Expression.Convert(
                        key,
                        keyType)),
                Expression.IfThen(
                    Expression.Call(
                        typed,
                        dictionaryType.GetMethod(nameof(IDictionary<,>.ContainsKey))!,
                        typedKey),
                    Expression.Return(
                        result,
                        Expression.Constant(false))),
                Expression.Call(
                    typed,
                    dictionaryType.GetMethod(
                        nameof(IDictionary<,>.Add),
                        [keyType, valueType])!,
                    typedKey,
                    Expression.Convert(
                        value,
                        valueType)),
                Expression.Label(
                    result,
                    Expression.Constant(true)));
            tryAdd = Expression.Lambda<Func<object, object, object?, bool>>(
                body,
                instance,
                key,
                value).Compile();
        }

        var pairType = typeof(KeyValuePair<,>).MakeGenericType(arguments);
        YamlTypeInfo result21 = new()
        {
            Type = type,
            Kind = YamlTypeKind.Dictionary,
            KeyType = keyType,
            ElementType = valueType,
            Create = create,
            TryAdd = tryAdd,
            KeyGetter = CompileGetter(
                pairType,
                pairType.GetProperty(nameof(KeyValuePair<,>.Key))!),
            ValueGetter = CompileGetter(
                pairType,
                pairType.GetProperty(nameof(KeyValuePair<,>.Value))!),
        };
        return result21;
    }

    /// <summary>Reflects public members and prepares lazy accessors and constructor bindings.</summary>
    /// <param name="type">The object type.</param>
    /// <returns>The options-adjusted reflection-based object shape.</returns>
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
            // Ignored members must not appear in either the read contract or the emitted mapping.
            if (member.IsDefined(typeof(YamlIgnoreAttribute)))
            {
                continue;
            }

            Type memberType;
            Lazy<Action<object, object?>>? setter = null;
            // Properties need accessibility checks that do not apply to already-public fields.
            if (member is PropertyInfo property)
            {
                // Indexers and inaccessible getters cannot represent a named YAML object member.
                if (property.GetIndexParameters().Length != 0 || property.GetMethod is not { IsPublic: true })
                {
                    continue;
                }

                memberType = property.PropertyType;
                // Read-only properties remain writable through constructor binding, not an assignment delegate.
                if (property.SetMethod is { IsPublic: true })
                {
                    setter = new(() => CompileSetter(
                            type,
                            property));
                }
            }
            else
            {
                // Public fields participate in the same naming and constructor-binding contract as properties.
                var field = (FieldInfo)member;
                memberType = field.FieldType;
                // Readonly fields must not receive a generated assignment expression.
                if (!field.IsInitOnly)
                {
                    setter = new(() => CompileSetter(
                            type,
                            field));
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
                ScalarSetterFactory = setter is null ? null : new(() => YamlScalarSetterCompiler.TryCompile(
                        type,
                        member,
                        memberType)),
            };
            // Naming policies and attributes must not make distinct members indistinguishable.
            if (!byName.TryAdd(
                name,
                info))
            {
                throw new InvalidOperationException($"Type '{type}' has more than one property named '{name}'.");
            }

            properties.Add(info);
            members.Add(member);
            clrNames.TryAdd(
                member.Name,
                info);
        }

        Func<object>? create = null;
        ConstructorInfo? constructor = null;
        object?[]? defaults = null;
        // Prefer normal construction when the model can be created before streaming its members.
        if (type.IsValueType || type.GetConstructor(Type.EmptyTypes) is not null)
        {
            create = type.IsAbstract || type.IsInterface ? null : CompileCreate(type);
        }
        else
        {
            // Immutable models collect values first and bind them to the selected public constructor.
            constructor = type.GetConstructors().OrderByDescending(static c => c.GetParameters().Length).FirstOrDefault();
            // Models without a usable constructor retain an unavailable factory for an explicit read failure.
            if (constructor is not null)
            {
                var parameters = constructor.GetParameters();
                defaults = new object?[parameters.Length];
                for (var i = 0; i < parameters.Length; i++)
                {
                    var parameter = parameters[i];
                    // Constructor binding requires an exact CLR type match and a matching member name.
                    if (parameter.Name is null || !clrNames.TryGetValue(
                        parameter.Name,
                        out var match) ||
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

        YamlTypeInfo result22 = new()
        {
            Type = type,
            Kind = YamlTypeKind.Object,
            Create = create,
            Properties = [.. properties],
            ObjectWriterFactory = new(() => YamlObjectWriterCompiler.Compile(
                    type,
                    members,
                    properties,
                    options.OmitNullValues)),
#if NETSTANDARD2_0 || NETSTANDARD2_1
            PropertyLookup = byName,
#else
            PropertyLookup = byName.GetAlternateLookup<ReadOnlySpan<char>>(),
#endif
            Constructor = constructor,
            ConstructorParameterCount = defaults?.Length ?? 0,
            ConstructorDefaults = defaults,
        };
        return result22;
    }

    /// <summary>Compiles a boxed parameterless-constructor factory.</summary>
    /// <param name="type">The concrete object type.</param>
    /// <returns>A reusable instance factory.</returns>
    private static Func<object> CompileCreate(Type type)
    {
        Func<object> result23 = Expression.Lambda<Func<object>>(Expression.Convert(
                Expression.New(type),
                typeof(object))).Compile();
        return result23;
    }

    /// <summary>Compiles a boxed member getter.</summary>
    /// <param name="declaringType">The owning object type.</param>
    /// <param name="member">The readable field or property.</param>
    /// <returns>A reusable getter delegate.</returns>
    private static Func<object, object?> CompileGetter(
        Type declaringType,
        MemberInfo member)
    {
        var instance = Expression.Parameter(typeof(object));
        var access = Expression.MakeMemberAccess(
            Expression.Convert(
                instance,
                declaringType),
            member);
        Func<object, object?> result24 = Expression.Lambda<Func<object, object?>>(
            Expression.Convert(
                access,
                typeof(object)),
            instance).Compile();
        return result24;
    }

    /// <summary>Builds an assignment delegate, preserving mutation of boxed value types.</summary>
    /// <param name="declaringType">The owning object type.</param>
    /// <param name="member">The writable field or property.</param>
    /// <returns>A reusable setter delegate.</returns>
    private static Action<object, object?> CompileSetter(
        Type declaringType,
        MemberInfo member)
    {
        if (declaringType.IsValueType)
        {
            // Setting through a compiled delegate would mutate a copy; reflection updates the boxed instance.
            Action<object, object?> result25 = member is PropertyInfo property ? property.SetValue : ((FieldInfo)member).SetValue;
            return result25;
        }

        var memberType = member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;
        var instance = Expression.Parameter(typeof(object));
        var value = Expression.Parameter(typeof(object));
        var access = Expression.MakeMemberAccess(
            Expression.Convert(
                instance,
                declaringType),
            member);
        Action<object, object?> result26 = Expression.Lambda<Action<object, object?>>(
            Expression.Assign(
                access,
                Expression.Convert(
                    value,
                    memberType)),
            instance,
            value).Compile();
        return result26;
    }
}
