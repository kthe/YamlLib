using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

/// <summary>Parses and assigns a scalar member on an object.</summary>
/// <param name="instance">Object whose member is assigned.</param>
/// <param name="text">Scalar text to parse.</param>
/// <param name="isNull">Whether the scalar resolves to null.</param>
/// <returns>Whether the value was assigned successfully.</returns>
internal delegate bool YamlScalarSetter(
    object instance,
    ReadOnlySpan<char> text,
    bool isNull);

/// <summary>Parses common scalar members straight into their destination, without boxed intermediates.</summary>
internal static class YamlScalarSetterCompiler
{
    /// <summary>Compiles a direct scalar parser and member assignment when the types are supported.</summary>
    /// <param name="declaringType">Type of the destination object.</param>
    /// <param name="member">Field or property to assign.</param>
    /// <param name="memberType">Declared type of the member.</param>
    /// <returns>The compiled setter, or <see langword="null"/> when reflection is required.</returns>
    internal static YamlScalarSetter? TryCompile(
        Type declaringType,
        MemberInfo member,
        Type memberType)
    {
        // A boxed struct must be updated through the existing reflection setter.
        if (declaringType.IsValueType)
        {
            return null;
        }

        var instance = Expression.Parameter(typeof(object));
        var text = Expression.Parameter(typeof(ReadOnlySpan<char>));
        var isNull = Expression.Parameter(typeof(bool));
        var access = Expression.MakeMemberAccess(
            Expression.Convert(
                instance,
                declaringType),
            member);
        var underlying = Nullable.GetUnderlyingType(memberType);
        var type = underlying ?? memberType;
        Expression body;

        // Strings preserve null resolution and need no numeric parser or conversion.
        if (type == typeof(string))
        {
            body = Expression.Block(
                Expression.Assign(
                    access,
                    Expression.Condition(
                        isNull,
                        Expression.Constant(
                            null,
                            typeof(string)),
                        Expression.Call(
                            text,
                            nameof(ToString),
                            null))),
                Expression.Constant(true));
        }
        else
        {
            // Parse numeric values into a typed local before assigning the member.
            Type parsedType;
            string method;
            var parser = typeof(YamlScalarResolver);
            long min = long.MinValue;
            long max = long.MaxValue;

            // Boolean spellings use YAML resolution instead of CLR Boolean parsing.
            if (type == typeof(bool))
            {
                parsedType = type;
                method = nameof(YamlScalarResolver.TryParseBoolean);
            }
            // UInt64 needs its own parser because its upper range exceeds Int64.
            else if (type == typeof(ulong))
            {
                parsedType = type;
                method = nameof(YamlScalarResolver.TryParseUInt64);
            }
            // The shared floating-point parser also handles YAML infinity and NaN spellings.
            else if (type == typeof(float) || type == typeof(double))
            {
                parsedType = typeof(double);
                method = nameof(YamlScalarResolver.TryParseDouble);
            }
            // Decimal parsing must retain decimal precision instead of passing through double.
            else if (type == typeof(decimal))
            {
                parsedType = type;
                method = nameof(TryParseDecimal);
                parser = typeof(YamlScalarSetterCompiler);
            }
            else
            {
                // Narrow integral types share Int64 parsing with explicit destination range checks.
                parsedType = typeof(long);
                method = nameof(YamlScalarResolver.TryParseInt64);
                // Each narrow destination needs its own bounds before a converting assignment.
                if (type == typeof(sbyte))
                {
                    min = sbyte.MinValue;
                    max = sbyte.MaxValue;
                }
                // Byte rejects negative magnitudes and values above its unsigned maximum.
                else if (type == typeof(byte))
                {
                    min = byte.MinValue;
                    max = byte.MaxValue;
                }
                // Int16 must reject magnitudes outside its signed range.
                else if (type == typeof(short))
                {
                    min = short.MinValue;
                    max = short.MaxValue;
                }
                // UInt16 must reject negative magnitudes and values above its unsigned maximum.
                else if (type == typeof(ushort))
                {
                    min = ushort.MinValue;
                    max = ushort.MaxValue;
                }
                // Int32 must reject magnitudes outside its signed range.
                else if (type == typeof(int))
                {
                    min = int.MinValue;
                    max = int.MaxValue;
                }
                // UInt32 uses Int64 parsing while retaining its full unsigned range.
                else if (type == typeof(uint))
                {
                    min = uint.MinValue;
                    max = uint.MaxValue;
                }
                // Unsupported scalar shapes retain the existing runtime conversion path.
                else if (type != typeof(long))
                {
                    return null;
                }
            }

            var parsed = Expression.Variable(parsedType);
            Expression condition = Expression.Call(
                parser,
                method,
                null,
                text,
                parsed);
            // Skip a redundant comparison when the parser already enforces the destination minimum.
            if (min != long.MinValue)
            {
                condition = Expression.AndAlso(
                    condition,
                    Expression.GreaterThanOrEqual(
                        parsed,
                        Expression.Constant(min)));
            }

            // Skip a redundant comparison when the parser already enforces the destination maximum.
            if (max != long.MaxValue)
            {
                condition = Expression.AndAlso(
                    condition,
                    Expression.LessThanOrEqual(
                        parsed,
                        Expression.Constant(max)));
            }

            Expression converted = type == parsedType ? parsed : Expression.Convert(
                parsed,
                type);
            // A parsed underlying value must be wrapped before assignment to a nullable member.
            if (underlying is not null)
            {
                converted = Expression.Convert(
                    converted,
                    memberType);
            }

            body = Expression.Block(
                [parsed],
                Expression.AndAlso(
                    condition,
                    Expression.Block(
                        Expression.Assign(
                            access,
                            converted),
                        Expression.Constant(true))));
            // Resolved YAML null bypasses numeric parsing and assigns the nullable default.
            if (underlying is not null)
            {
                body = Expression.Condition(
                    isNull,
                    Expression.Block(
                        Expression.Assign(
                            access,
                            Expression.Default(memberType)),
                        Expression.Constant(true)),
                    body);
            }
        }

        YamlScalarSetter? result = Expression.Lambda<YamlScalarSetter>(
            body,
            instance,
            text,
            isNull).Compile();
        return result;
    }

    /// <summary>Parses an invariant-culture decimal with floating-point number syntax.</summary>
    /// <param name="text">Text to parse.</param>
    /// <param name="value">Receives the parsed decimal on success.</param>
    /// <returns>Whether parsing succeeded.</returns>
    private static bool TryParseDecimal(
        ReadOnlySpan<char> text,
        out decimal value)
    {
        // Retain the portable string overload for the .NET Standard targets.
#if NETSTANDARD2_0 || NETSTANDARD2_1
        bool parsed = decimal.TryParse(
            text.ToString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
#else
        bool parsed = decimal.TryParse(
            text,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
#endif
        return parsed;
    }
}
