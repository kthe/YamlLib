using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>A scalar value. The text is kept verbatim; typed accessors resolve it on demand.</summary>
public sealed class YamlScalar : YamlNode
{
    /// <summary>Creates a scalar with the specified text and style.</summary>
    /// <param name="value">Scalar text, or <see langword="null"/> to create a null scalar.</param>
    /// <param name="style">Scalar style metadata used for resolution; writing chooses a safe representation.</param>
    public YamlScalar(
        string? value,
        YamlScalarStyle style = YamlScalarStyle.Plain)
    {
        Value = value ?? "";
        Style = value is null ? YamlScalarStyle.Plain : style;
        // Preserve the caller's explicit null as a tagged YAML null rather than empty text.
        if (value is null)
        {
            Tag = "!!null";
        }
    }

    /// <summary>Creates a parsed scalar without applying null-constructor semantics.</summary>
    /// <param name="value">Parsed scalar text.</param>
    /// <param name="style">Parsed scalar style.</param>
    /// <param name="parsed">Marker selecting the parser construction path.</param>
    internal YamlScalar(
        string value,
        YamlScalarStyle style,
        bool parsed)
    {
        _ = parsed;
        data = value;
        // Parsed plain values use the unboxed representation and need no metadata allocation.
        if (style != YamlScalarStyle.Plain)
        {
            StyleCore = style;
        }
    }

    // Holds the value string itself in the common case (plain style, no tag or anchor), which keeps a scalar at
    // the minimum object size; otherwise a Box with the value and its properties.
    private object? data;

    /// <summary>Gets or sets the scalar's text.</summary>
    public string Value
    {
        get
        {
            string result = data is Box box ? box.Value : Unsafe.As<string>(data)!;
            return result;
        }
        set
        {
            // A boxed scalar keeps the same metadata object when only its text changes.
            if (data is Box box)
            {
                box.Value = value;
            }
            // Plain scalars store their text directly to avoid an extra object allocation.
            else
            {
                data = value;
            }
        }
    }

    private protected override NodeProperties? Props
    {
        get
        {
            NodeProperties? result1 = data is Box box ? box.Properties : null;
            return result1;
        }
        set
        {
            // Existing boxes must keep their identity because they hold both text and properties.
            if (data is Box box)
            {
                box.Properties = value;
            }
            else if (value is not null)
            {
                // Delay boxing until nondefault metadata needs storage beside the scalar text.
                data = new Box { Value = Unsafe.As<string>(data)!, Properties = value };
            }
        }
    }

    /// <summary>Combines scalar text with nondefault metadata.</summary>
    private sealed class Box
    {
        public string Value = "";
        public NodeProperties? Properties;
    }

    /// <summary>Gets or sets scalar style metadata used for resolution; output style is selected by the writer.</summary>
    public YamlScalarStyle Style
    {
        get
        {
            return StyleCore;
        }
        set
        {
            StyleCore = value;
        }
    }

    /// <summary>True when the scalar resolves to null under the core schema.</summary>
    public bool IsNull
    {
        get
        {
            bool result2 = YamlScalarResolver.IsNull(
            Value,
            Style,
            Tag);
            return result2;
        }
    }

    /// <summary>Creates a double-quoted scalar from a string.</summary>
    /// <param name="value">Text to represent.</param>
    /// <returns>A scalar containing the text.</returns>
    public static implicit operator YamlScalar(string? value)
    {
        YamlScalar scalar = new(
            value,
            YamlScalarStyle.DoubleQuoted);
        return scalar;
    }

    /// <summary>Creates a scalar representing a Boolean value.</summary>
    /// <param name="value">Boolean value to represent.</param>
    /// <returns>A scalar with the Boolean spelling.</returns>
    public static YamlScalar FromBoolean(bool value)
    {
        YamlScalar result3 = new(value ? "true" : "false");
        return result3;
    }

    /// <summary>Creates a scalar representing a signed 64-bit integer.</summary>
    /// <param name="value">Integer value to represent.</param>
    /// <returns>A scalar with invariant-culture numeric text.</returns>
    public static YamlScalar FromInt64(long value)
    {
        YamlScalar result4 = new(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return result4;
    }

    /// <summary>Creates a scalar representing a floating-point value.</summary>
    /// <param name="value">Floating-point value to represent.</param>
    /// <returns>A scalar with invariant-culture numeric or special-value text.</returns>
    public static YamlScalar FromDouble(double value)
    {
        YamlScalar result5 = new(!double.IsNaN(value) && !double.IsInfinity(value)
        ? value.ToString(
                "R",
                System.Globalization.CultureInfo.InvariantCulture)
        : double.IsNaN(value) ? ".nan" : value > 0 ? ".inf" : "-.inf");
        return result5;
    }

    /// <summary>Tries to interpret this scalar as a Boolean value.</summary>
    /// <param name="value">Receives the parsed Boolean on success.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public bool TryGetBoolean(out bool value)
    {
        bool result6 = YamlScalarResolver.TryParseBoolean(
            Value,
            out value);
        return result6;
    }

    /// <summary>Tries to interpret this scalar as a signed 64-bit integer.</summary>
    /// <param name="value">Receives the parsed integer on success.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public bool TryGetInt64(out long value)
    {
        bool result7 = YamlScalarResolver.TryParseInt64(
            Value,
            out value);
        return result7;
    }

    /// <summary>Tries to interpret this scalar as a floating-point value.</summary>
    /// <param name="value">Receives the parsed number on success.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public bool TryGetDouble(out double value)
    {
        bool result8 = YamlScalarResolver.TryParseDouble(
            Value,
            out value);
        return result8;
    }

    /// <summary>Resolves the scalar to null, bool, long, double or string using the core schema.</summary>
    /// <returns>The resolved value.</returns>
    public object? GetValue()
    {
        object? result9 = YamlScalarResolver.ResolveUntyped(
            Value,
            Style,
            Tag);
        return result9;
    }

    /// <summary>Writes this scalar to a YAML writer.</summary>
    /// <param name="writer">Destination writer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is <see langword="null"/>.</exception>
    public override void WriteTo(YamlWriter writer)
    {
        YamlGuard.ThrowIfNull(writer);
        // Unboxed plain scalars can use a fast path without materializing metadata.
        if (data is string plain)
        {
            // No Box: plain style without tag or anchor, so only the core-schema checks apply.
            // Null spelling is canonicalized even though ordinary plain text is preserved.
            if (YamlScalarResolver.IsNullLiteral(plain))
            {
                writer.WriteNullValue();
            }
            else if (YamlScalarResolver.IsPlainNonString(plain))
            {
                // Preserve core-schema scalar types by emitting their recognized lexemes raw.
                writer.WriteRawValue(plain);
            }
            // Ambiguous strings are quoted to prevent them resolving as another type.
            else
            {
                writer.WriteStringValue(plain.AsSpan());
            }

            return;
        }

        // Tagged and styled scalars must use their resolved metadata, not the unboxed shortcut.
        if (IsNull)
        {
            writer.WriteNullValue();
        }
        else if (Style == YamlScalarStyle.Plain && Tag is null && YamlScalarResolver.IsPlainNonString(Value))
        {
            // Explicit metadata can change interpretation, so raw output is safe only without it.
            writer.WriteRawValue(Value);
        }
        // All remaining metadata-bearing scalars are written as strings.
        else
        {
            writer.WriteStringValue(Value);
        }
    }

    /// <summary>Creates a copy of this scalar, including its style, tag, and anchor metadata.</summary>
    /// <returns>The cloned scalar.</returns>
    public override YamlNode DeepClone()
    {
        YamlNode result10 = new YamlScalar(
            Value,
            Style)
        {
            Tag = Tag,
            Anchor = Anchor
        };
        return result10;
    }

    /// <summary>Gets the unboxed text when this scalar has no non-default metadata.</summary>
    internal string? PlainText
    {
        get
        {
            string? result11 = data as string;
            return result11;
        }
    }

    internal string KeyText
    {
        get
        {
            string result12 = data is string plain
        ? (YamlScalarResolver.IsNullLiteral(plain) ? "null" : plain)
        : (IsNull ? "null" : Value);
            return result12;
        }
    }
}
