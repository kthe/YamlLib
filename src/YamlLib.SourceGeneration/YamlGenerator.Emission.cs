using System.Text;
using Microsoft.CodeAnalysis;

namespace YamlLib.SourceGeneration;

/// <summary>Emits typed object and collection writers and direct scalar assignment delegates.</summary>
public sealed partial class YamlGenerator
{

    /// <summary>Emits one immutable object or collection contract.</summary>
    /// <param name="code">The source buffer.</param>
    /// <param name="type">The validated graph node.</param>
    /// <param name="index">The generated contract identifier.</param>
    private static void EmitContract(
        StringBuilder code,
        ITypeSymbol type,
        int index)
    {
        var name = Name(type);
        code.Append("private static readonly global::YamlLib.YamlTypeContract Contract");
        code.Append(index);
        code.Append(" = global::YamlLib.YamlTypeContract.");
        // Buffer array elements in a mutable list and finalize them as the declared array type.
        if (type is IArrayTypeSymbol array)
        {
            var element = Name(array.ElementType);
            var list = "global::System.Collections.Generic.List<" + element + ">";
            code.Append("Collection(typeof(");
            code.Append(name);
            code.Append("), typeof(");
            code.Append(element)
            ;
            code.Append("), () => new ");
            code.Append(list);
            code.Append("(), (o,v) => ((");
            code.Append(list);
            code.Append(")o).Add((")
            ;
            code.Append(element);
            code.Append(")v!), o => ((");
            code.Append(list);
            code.Append(")o).ToArray());\n");
            return;
        }
        var model = (INamedTypeSymbol)type;
        var kind = CollectionKind(model);
        // Lists can be filled directly without an additional finalization conversion.
        if (kind == "List")
        {
            code.Append("Collection(typeof(");
            code.Append(name);
            code.Append("), typeof(");
            code.Append(Name(model.TypeArguments[0]))
            ;
            code.Append("), () => new ");
            code.Append(name);
            code.Append("(), (o,v) => ((");
            code.Append(name);
            code.Append(")o).Add((")
            ;
            code.Append(Name(model.TypeArguments[0]));
            code.Append(")v!));\n");
            return;
        }
        // Dictionary contracts must detect duplicate keys before mutating the target mapping.
        if (kind == "Dictionary")
        {
            var key = Name(model.TypeArguments[0]);
            var value = Name(model.TypeArguments[1]);
            var pair = "global::System.Collections.Generic.KeyValuePair<" + key + "," + value + ">";
            code.Append("Dictionary(typeof(");
            code.Append(name);
            code.Append("),typeof(");
            code.Append(key);
            code.Append("),typeof(");
            code.Append(value)
            ;
            code.Append("), () => new ");
            code.Append(name);
            code.Append("(), (o,k,v) => { var d = (");
            code.Append(name)
            ;
            code.Append(")o; var key = (");
            code.Append(key);
            code.Append(")k; if (d.ContainsKey(key)) return false; d.Add(key, (")
            ;
            code.Append(value);
            code.Append(")v!); return true; }, o => ((");
            code.Append(pair);
            code.Append(")o).Key, o => ((")
            ;
            code.Append(pair);
            code.Append(")o).Value);\n");
            return;
        }
        var members = Members(model).ToList();
        code.Append("Object(typeof(");
        code.Append(name);
        code.Append("), () => new ");
        code.Append(name)
        ;
        code.Append("(), new global::YamlLib.YamlMemberContract[] {\n");
        foreach (var member in members)
        {
            var explicitName = member.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "YamlLib.YamlPropertyNameAttribute");
            code.Append("new global::YamlLib.YamlMemberContract(");
            code.Append(Literal(member.Name));
            code.Append(", typeof(")
            ;
            code.Append(Name(MemberType(member)));
            code.Append("), (o,v) => ((");
            code.Append(name);
            code.Append(")o).")
            ;
            code.Append(Escape(member.Name));
            code.Append(" = (");
            code.Append(Name(MemberType(member)));
            code.Append(")v!");
            code.Append(", ");
            code.Append(explicitName != null && explicitName.ConstructorArguments[0].Value is string text ? Literal(text) : "null");
            code.Append(", ");
            code.Append(ScalarSetter(
                                MemberType(member),
                                "((" + name + ")o)." + Escape(member.Name)) ?? "null");
            code.Append("),\n");
        }
        code.Append("}, (s,w,o,d,n) => { var value = (");
        code.Append(name);
        code.Append(")o; w.WriteStartMapping();\n");
        for (var i = 0; i < members.Count; i++)
        {
            var typeName = MemberType(members[i]);
            code.Append("var v");
            code.Append(i);
            code.Append(" = value.");
            code.Append(Escape(members[i].Name));
            code.Append(";\n");
            var local = "v" + i;
            var nullable = typeName is INamedTypeSymbol t && t.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
            var canNull = typeName.IsReferenceType || nullable;
            // Null omission applies only to members whose declared type can actually represent null.
            if (canNull)
            {
                code.Append("if (");
                code.Append(local);
                code.Append(" != null || !s.Options.OmitNullValues) {\n");
            }

            code.Append("w.WritePropertyName(n[");
            code.Append(i);
            code.Append("]);\n");
            var scalarType = nullable ? ((INamedTypeSymbol)typeName).TypeArguments[0] : typeName;
            var expression = nullable ? local + ".Value" : local;
            var fast = FastWrite(
                scalarType,
                expression);
            // Common primitives use typed writer overloads to avoid boxed intermediate values.
            if (fast != null)
            {
                // Nullable primitives need a separate null path before accessing Value.
                if (nullable)
                {
                    code.Append("if (");
                    code.Append(local);
                    code.Append(".HasValue) { ");
                    code.Append(fast);
                    code.Append(" } else w.WriteNullValue();\n");
                }
                else
                {
                    // Non-nullable primitives can use the typed call without a presence check.
                    code.Append(fast);
                    code.Append('\n');
                }
            }
            else
            {
                // Complex scalars and nested objects retain the serializer's depth-checked conversion pipeline.
                code.Append("global::YamlLib.YamlTypeContract.WriteValue(s,w,");
                code.Append(local);
                code.Append(",typeof(")
                ;
                code.Append(Name(typeName));
                code.Append("),d+1);\n");
            }

            // Balance the omission guard only when it was emitted for this member.
            if (canNull)
            {
                code.Append("}\n");
            }
        }
        code.Append("w.WriteEndMapping(); });\n");
    }

    /// <summary>Emits an unboxed primitive writer call when one is available.</summary>
    /// <param name="type">The non-nullable member type.</param>
    /// <param name="value">The value expression.</param>
    /// <returns>A typed writer statement, or null for the general scalar pipeline.</returns>
    private static string? FastWrite(
        ITypeSymbol type,
        string value)
    {
        string? result11 = type.SpecialType switch
        {
            SpecialType.System_String => "w.WriteStringValue(" + value + ");",
            SpecialType.System_Boolean => "w.WriteBooleanValue(" + value + ");",
            SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
            SpecialType.System_Int32 => "w.WriteNumberValue((int)" + value + ");",
            SpecialType.System_UInt32 => "w.WriteNumberValue((long)" + value + ");",
            SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double or
            SpecialType.System_Decimal => "w.WriteNumberValue(" + value + ");",
            _ => null,
        };
        return result11;
    }

    /// <summary>Emits a direct scalar parse-and-assignment delegate matching the runtime fast path.</summary>
    /// <param name="memberType">The declared member type, including nullable wrappers.</param>
    /// <param name="access">The destination member access expression.</param>
    /// <returns>A generated delegate expression, or null for general scalar conversion.</returns>
    private static string? ScalarSetter(
        ITypeSymbol memberType,
        string access)
    {
        // String assignment preserves YAML null resolution without numeric parsing.
        if (memberType.SpecialType == SpecialType.System_String)
        {
            string? result12 = "(o,t,z) => { " + access + " = z ? null! : t.ToString(); return true; }";
            return result12;
        }
        var nullable = memberType is INamedTypeSymbol n && n.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        var type = nullable ? ((INamedTypeSymbol)memberType).TypeArguments[0] : memberType;
        var resolver = "global::YamlLib.YamlScalarResolver.";
        string parse;
        string range = "";
        switch (type.SpecialType)
        {
            case SpecialType.System_Boolean:
                parse = resolver + "TryParseBoolean(t, out var p)";
                break;
            case SpecialType.System_UInt64:
                parse = resolver + "TryParseUInt64(t, out var p)";
                break;
            case SpecialType.System_Single:
            case SpecialType.System_Double:
                parse = resolver + "TryParseDouble(t, out var p)";
                break;
            case SpecialType.System_Decimal:
                parse = "global::YamlLib.YamlTypeContract.TryParseDecimal(t, out var p)";
                break;
            case SpecialType.System_SByte:
            case SpecialType.System_Byte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
                range = " && p >= " + Name(type) + ".MinValue && p <= " + Name(type) + ".MaxValue";
                parse = resolver + "TryParseInt64(t, out var p)";
                break;
            case SpecialType.System_Int64:
                parse = resolver + "TryParseInt64(t, out var p)";
                break;
            default:
                return null;
        }
        string? result13 = "(o,t,z) => { " + (nullable ? "if (z) { " + access + " = null; return true; } " : "") +
            "if (" + parse + range + ") { " + access + " = (" + Name(type) +
            ")p; return true; } return false; }";
        return result13;
    }
}
