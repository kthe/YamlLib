using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

/// <summary>Builds one typed writer per object shape; scalar members never pass through object.</summary>
internal static class YamlObjectWriterCompiler
{
    internal static Action<YamlSerializer, YamlWriter, object, int> Compile(
        Type type, List<MemberInfo> members, List<YamlPropertyInfo> properties, bool omitNulls)
    {
        var serializer = Expression.Parameter(typeof(YamlSerializer));
        var writer = Expression.Parameter(typeof(YamlWriter));
        var instance = Expression.Parameter(typeof(object));
        var depth = Expression.Parameter(typeof(int));
        var expressions = new List<Expression> { Expression.Call(writer, nameof(YamlWriter.WriteStartMapping), null) };
        var variables = new List<ParameterExpression>();

        for (var i = 0; i < properties.Count; i++)
        {
            var property = properties[i];
            var local = Expression.Variable(property.PropertyType);
            variables.Add(local);
            // Evaluate getters exactly once, including getters with side effects or reentrant serialization.
            expressions.Add(Expression.Assign(local, Expression.MakeMemberAccess(Expression.Convert(instance, type), members[i])));
            var underlying = Nullable.GetUnderlyingType(property.PropertyType);
            Expression scalar = underlying is null ? local : Expression.Property(local, "Value");
            var writeScalar = ScalarWrite(writer, scalar);
            if (writeScalar is null)
            {
                expressions.Add(Expression.Call(serializer, nameof(YamlSerializer.WriteProperty), null,
                    writer, Expression.Convert(local, typeof(object)), Expression.Constant(property), depth));
                continue;
            }

            var name = Expression.Call(writer, nameof(YamlWriter.WritePropertyName), null, Expression.Constant(property.Name));
            Expression body = Expression.Block(name, writeScalar);
            if (underlying is not null)
            {
                var whenNull = omitNulls ? (Expression)Expression.Empty() :
                    Expression.Block(name, Expression.Call(writer, nameof(YamlWriter.WriteNullValue), null));
                body = Expression.IfThenElse(Expression.Property(local, "HasValue"), body, whenNull);
            }
            else if (property.PropertyType == typeof(string) && omitNulls)
            {
                body = Expression.IfThen(Expression.NotEqual(local, Expression.Constant(null, typeof(string))), body);
            }
            expressions.Add(body);
        }

        expressions.Add(Expression.Call(writer, nameof(YamlWriter.WriteEndMapping), null));
        return Expression.Lambda<Action<YamlSerializer, YamlWriter, object, int>>(
            Expression.Block(variables, expressions), serializer, writer, instance, depth).Compile();
    }

    private static Expression? ScalarWrite(ParameterExpression writer, Expression value)
    {
        var type = value.Type;
        string method;
        Type argument;
        if (type == typeof(string)) { method = nameof(YamlWriter.WriteStringValue); argument = type; }
        else if (type == typeof(bool)) { method = nameof(YamlWriter.WriteBooleanValue); argument = type; }
        else
        {
            method = nameof(YamlWriter.WriteNumberValue);
            if (type == typeof(sbyte) || type == typeof(byte) || type == typeof(short) || type == typeof(ushort) || type == typeof(int))
                argument = typeof(int);
            else if (type == typeof(uint)) argument = typeof(long);
            else if (type == typeof(long) || type == typeof(ulong) || type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                argument = type;
            else return null;
        }
        return Expression.Call(writer, typeof(YamlWriter).GetMethod(method, [argument])!,
            argument == type ? value : Expression.Convert(value, argument));
    }
}
