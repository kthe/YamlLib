using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

internal delegate bool YamlScalarSetter(object instance, ReadOnlySpan<char> text, bool isNull);

/// <summary>Parses common scalar members straight into their destination, without boxed intermediates.</summary>
internal static class YamlScalarSetterCompiler
{
    internal static YamlScalarSetter? TryCompile(Type declaringType, MemberInfo member, Type memberType)
    {
        // A boxed struct must be updated through the existing reflection setter.
        if (declaringType.IsValueType) return null;
        var instance = Expression.Parameter(typeof(object));
        var text = Expression.Parameter(typeof(ReadOnlySpan<char>));
        var isNull = Expression.Parameter(typeof(bool));
        var access = Expression.MakeMemberAccess(Expression.Convert(instance, declaringType), member);
        var underlying = Nullable.GetUnderlyingType(memberType);
        var type = underlying ?? memberType;
        Expression body;

        if (type == typeof(string))
        {
            body = Expression.Block(Expression.Assign(access,
                Expression.Condition(isNull, Expression.Constant(null, typeof(string)),
                    Expression.Call(text, nameof(ToString), null))), Expression.Constant(true));
        }
        else
        {
            Type parsedType;
            string method;
            var parser = typeof(YamlScalarResolver);
            long min = long.MinValue, max = long.MaxValue;
            if (type == typeof(bool)) { parsedType = type; method = nameof(YamlScalarResolver.TryParseBoolean); }
            else if (type == typeof(ulong)) { parsedType = type; method = nameof(YamlScalarResolver.TryParseUInt64); }
            else if (type == typeof(float) || type == typeof(double)) { parsedType = typeof(double); method = nameof(YamlScalarResolver.TryParseDouble); }
            else if (type == typeof(decimal)) { parsedType = type; method = nameof(TryParseDecimal); parser = typeof(YamlScalarSetterCompiler); }
            else
            {
                parsedType = typeof(long); method = nameof(YamlScalarResolver.TryParseInt64);
                if (type == typeof(sbyte)) { min = sbyte.MinValue; max = sbyte.MaxValue; }
                else if (type == typeof(byte)) { min = byte.MinValue; max = byte.MaxValue; }
                else if (type == typeof(short)) { min = short.MinValue; max = short.MaxValue; }
                else if (type == typeof(ushort)) { min = ushort.MinValue; max = ushort.MaxValue; }
                else if (type == typeof(int)) { min = int.MinValue; max = int.MaxValue; }
                else if (type == typeof(uint)) { min = uint.MinValue; max = uint.MaxValue; }
                else if (type != typeof(long)) return null;
            }

            var parsed = Expression.Variable(parsedType);
            Expression condition = Expression.Call(parser, method, null, text, parsed);
            if (min != long.MinValue)
                condition = Expression.AndAlso(condition, Expression.GreaterThanOrEqual(parsed, Expression.Constant(min)));
            if (max != long.MaxValue)
                condition = Expression.AndAlso(condition, Expression.LessThanOrEqual(parsed, Expression.Constant(max)));
            Expression converted = type == parsedType ? parsed : Expression.Convert(parsed, type);
            if (underlying is not null) converted = Expression.Convert(converted, memberType);
            body = Expression.Block([parsed], Expression.AndAlso(condition,
                Expression.Block(Expression.Assign(access, converted), Expression.Constant(true))));
            if (underlying is not null)
            {
                body = Expression.Condition(isNull,
                    Expression.Block(Expression.Assign(access, Expression.Default(memberType)), Expression.Constant(true)), body);
            }
        }

        return Expression.Lambda<YamlScalarSetter>(body, instance, text, isNull).Compile();
    }

    private static bool TryParseDecimal(ReadOnlySpan<char> text, out decimal value) =>
#if NETSTANDARD2_0 || NETSTANDARD2_1
        decimal.TryParse(text.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
#else
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
#endif
}
