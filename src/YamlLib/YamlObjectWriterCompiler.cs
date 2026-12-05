using System.Linq.Expressions;
using System.Reflection;

namespace YamlLib;

/// <summary>Builds typed writers with direct paths for common string, Boolean, and numeric members.</summary>
internal static class YamlObjectWriterCompiler
{
    /// <summary>Compiles a mapping writer that reads each member once and writes supported scalars directly.</summary>
    /// <param name="type">Runtime type declaring the members.</param>
    /// <param name="members">Members to read, in the same order as <paramref name="properties"/>.</param>
    /// <param name="properties">Serialization metadata for the members.</param>
    /// <param name="omitNulls">Whether null scalar members should be omitted.</param>
    /// <returns>A delegate that writes an object using the supplied serializer, writer, and depth.</returns>
    internal static Action<YamlSerializer, YamlWriter, object, int> Compile(
        Type type,
        List<MemberInfo> members,
        List<YamlPropertyInfo> properties,
        bool omitNulls)
    {
        var serializer = Expression.Parameter(typeof(YamlSerializer));
        var writer = Expression.Parameter(typeof(YamlWriter));
        var instance = Expression.Parameter(typeof(object));
        var depth = Expression.Parameter(typeof(int));
        var expressions = new List<Expression> { Expression.Call(
                writer,
                nameof(YamlWriter.WriteStartMapping),
                null) };
        var variables = new List<ParameterExpression>();

        for (var i = 0; i < properties.Count; i++)
        {
            var property = properties[i];
            var local = Expression.Variable(property.PropertyType);
            variables.Add(local);
            // Evaluate getters exactly once, including getters with side effects or reentrant serialization.
            expressions.Add(Expression.Assign(
                    local,
                    Expression.MakeMemberAccess(
                        Expression.Convert(
                            instance,
                            type),
                        members[i])));
            var underlying = Nullable.GetUnderlyingType(property.PropertyType);
            Expression scalar = underlying is null ? local : Expression.Property(
                local,
                "Value");
            var writeScalar = ScalarWrite(
                writer,
                scalar);
            // Complex values retain the serializer's graph checks and normal nested-value conversion.
            if (writeScalar is null)
            {
                expressions.Add(Expression.Call(
                        serializer,
                        nameof(YamlSerializer.WriteProperty),
                        null,
                        writer,
                        Expression.Convert(
                            local,
                            typeof(object)),
                        Expression.Constant(property),
                        depth));
                continue;
            }

            var name = Expression.Call(
                writer,
                nameof(YamlWriter.WritePropertyName),
                null,
                Expression.Constant(property.Name));
            Expression body = Expression.Block(
                name,
                writeScalar);
            // Nullable primitives need a null branch before their Value property can be read.
            if (underlying is not null)
            {
                var whenNull = omitNulls ? (Expression)Expression.Empty() :
                    Expression.Block(
                    name,
                    Expression.Call(
                        writer,
                        nameof(YamlWriter.WriteNullValue),
                        null));
                body = Expression.IfThenElse(
                    Expression.Property(
                        local,
                        "HasValue"),
                    body,
                    whenNull);
            }
            // Reference-type scalar omission uses the already-read local, never a second getter call.
            else if (property.PropertyType == typeof(string) && omitNulls)
            {
                body = Expression.IfThen(
                    Expression.NotEqual(
                        local,
                        Expression.Constant(
                            null,
                            typeof(string))),
                    body);
            }

            expressions.Add(body);
        }

        expressions.Add(Expression.Call(
                writer,
                nameof(YamlWriter.WriteEndMapping),
                null));
        Action<YamlSerializer, YamlWriter, object, int> result = Expression.Lambda<Action<YamlSerializer, YamlWriter, object, int>>(
            Expression.Block(
                variables,
                expressions),
            serializer,
            writer,
            instance,
            depth).Compile();
        return result;
    }

    /// <summary>Builds a direct writer call for a supported scalar expression.</summary>
    /// <param name="writer">Expression identifying the destination writer.</param>
    /// <param name="value">Expression producing the scalar value.</param>
    /// <returns>The writer call, or <see langword="null"/> for unsupported types.</returns>
    private static MethodCallExpression? ScalarWrite(
        ParameterExpression writer,
        Expression value)
    {
        var type = value.Type;
        string method;
        Type argument;
        // Strings use their own quoting and null-handling writer contract.
        if (type == typeof(string))
        {
            method = nameof(YamlWriter.WriteStringValue);
            argument = type;
        }
        // Boolean output must use YAML Boolean syntax rather than the numeric overload family.
        else if (type == typeof(bool))
        {
            method = nameof(YamlWriter.WriteBooleanValue);
            argument = type;
        }
        else
        {
            // Select numeric overloads that can represent the original value without loss.
            method = nameof(YamlWriter.WriteNumberValue);
            // Narrow signed and unsigned values fit losslessly in the Int32 overload.
            if (type == typeof(sbyte) || type == typeof(byte) || type == typeof(short) || type == typeof(ushort) || type == typeof(int))
            {
                argument = typeof(int);
            }
            // UInt32 needs the Int64 overload to retain its full unsigned range.
            else if (type == typeof(uint))
            {
                argument = typeof(long);
            }
            // These numeric types already have an exact matching writer overload.
            else if (type == typeof(long) || type == typeof(ulong) || type == typeof(float) || type == typeof(double) || type == typeof(decimal))
            {
                argument = type;
            }
            else
            {
                // Other scalar shapes must use the established runtime conversion pipeline.
                return null;
            }

        }
        MethodCallExpression? result1 = Expression.Call(
            writer,
            typeof(YamlWriter).GetMethod(
                method,
                [argument])!,
            argument == type ? value : Expression.Convert(
                value,
                argument));
        return result1;
    }
}
