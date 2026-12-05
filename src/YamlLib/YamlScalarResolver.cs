using System.Globalization;

namespace YamlLib;

/// <summary>YAML 1.2 core-schema scalar resolution helpers.</summary>
public static class YamlScalarResolver
{
    /// <summary>Tests whether a character is an ASCII decimal digit.</summary>
    /// <param name="c">Character to test.</param>
    /// <returns>Whether the character is between zero and nine.</returns>
    private static bool IsAsciiDigit(char c)
    {
        bool result1 = c is >= '0' and <= '9';
        return result1;
    }

    /// <summary>Canonical YAML tag URI for null scalars.</summary>
    public const string NullTag = "tag:yaml.org,2002:null";

    /// <summary>Canonical YAML tag URI for string scalars.</summary>
    public const string StringTag = "tag:yaml.org,2002:str";

    /// <summary>Determines whether a scalar represents null under the YAML core schema.</summary>
    /// <param name="value">Scalar text.</param>
    /// <param name="style">Scalar style.</param>
    /// <param name="tag">Scalar tag, or an empty span when untagged.</param>
    /// <returns><see langword="true"/> when the scalar represents null.</returns>
    public static bool IsNull(
        ReadOnlySpan<char> value,
        YamlScalarStyle style,
        ReadOnlySpan<char> tag)
    {
        // Explicit tags override implicit null resolution, including the scalar's quoting style.
        if (tag.Length != 0)
        {
            bool result2 = IsTag(
                tag,
                "null");
            return result2;
        }

        bool result3 = style == YamlScalarStyle.Plain && IsNullLiteral(value);
        return result3;
    }

    /// <summary>Determines whether text is one of the YAML null literal spellings.</summary>
    /// <param name="value">Scalar text to examine.</param>
    /// <returns><see langword="true"/> for an empty value, <c>~</c>, or a case variant of <c>null</c>.</returns>
    public static bool IsNullLiteral(ReadOnlySpan<char> value)
    {
        bool result4 = value.Length == 0 || value is "~" or "null" or "Null" or "NULL";
        return result4;
    }

    /// <summary>Determines whether a tag uses the specified YAML core-schema name.</summary>
    /// <param name="tag">Tag to examine.</param>
    /// <param name="name">Core-schema tag name, such as <c>str</c> or <c>null</c>.</param>
    /// <returns><see langword="true"/> when the tag matches.</returns>
    public static bool IsTag(
        ReadOnlySpan<char> tag,
        string name)
    {
        // Expand shorthand core-schema tags before comparing their names.
        if (tag.StartsWith("!!"))
        {
            bool result5 = tag[2..].SequenceEqual(name);
            return result5;
        }

        // Verbatim URI tags include delimiters that are not part of their canonical name.
        if (tag.StartsWith("!<") && tag.EndsWith(">"))
        {
            tag = tag[2..^1];
        }

        bool result6 = tag.StartsWith("tag:yaml.org,2002:") && tag[18..].SequenceEqual(name);
        return result6;
    }

    /// <summary>Tries to parse a YAML boolean spelling.</summary>
    /// <param name="value">Scalar text to parse.</param>
    /// <param name="result">When successful, the parsed boolean value.</param>
    /// <returns><see langword="true"/> if the scalar is a supported boolean spelling.</returns>
    public static bool TryParseBoolean(
        ReadOnlySpan<char> value,
        out bool result)
    {
        switch (value)
        {
            case "true" or "True" or "TRUE":
                result = true;
                return true;
            case "false" or "False" or "FALSE":
                result = false;
                return true;
            default:
                result = false;
                return false;
        }
    }

    /// <summary>Tries to parse a signed 64-bit YAML integer.</summary>
    /// <param name="value">Scalar text to parse.</param>
    /// <param name="result">When successful, the parsed integer.</param>
    /// <returns><see langword="true"/> if parsing succeeds.</returns>
    public static bool TryParseInt64(
        ReadOnlySpan<char> value,
        out long result)
    {
        // YAML radix-prefixed integers require digit validation beyond the decimal CLR parser.
        if (value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o')
        {
            var hex = value[1] == 'x';
            // A successfully parsed unsigned magnitude must still fit the signed destination.
            if (TryParseRadix(
                value[2..],
                hex ? 16 : 8,
                out var unsigned) && unsigned <= long.MaxValue)
            {
                result = (long)unsigned;
                return true;
            }

            result = 0;
            return false;
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        bool result7 = long.TryParse(
            value.ToString(),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out result);
        return result7;
#else
        bool result7 = long.TryParse(
            value,
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out result);
        return result7;
#endif
    }

    /// <summary>Tries to parse an unsigned 64-bit YAML integer.</summary>
    /// <param name="value">Scalar text to parse.</param>
    /// <param name="result">When successful, the parsed integer.</param>
    /// <returns><see langword="true"/> if parsing succeeds.</returns>
    public static bool TryParseUInt64(
        ReadOnlySpan<char> value,
        out ulong result)
    {
        // Hexadecimal and octal YAML prefixes are handled before ordinary unsigned decimal parsing.
        if (value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o')
        {
            bool result8 = TryParseRadix(
                value[2..],
                value[1] == 'x' ? 16 : 8,
                out result);
            return result8;
        }

        // YAML permits an explicit positive sign even though NumberStyles.None does not.
        if (value.Length > 0 && value[0] == '+')
        {
            value = value[1..];
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        bool result9 = ulong.TryParse(
            value.ToString(),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out result);
        return result9;
#else
        bool result9 = ulong.TryParse(
            value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out result);
        return result9;
#endif
    }

    /// <summary>Tries to parse a YAML floating-point number, including infinity and NaN spellings.</summary>
    /// <param name="value">Scalar text to parse.</param>
    /// <param name="result">When successful, the parsed number.</param>
    /// <returns><see langword="true"/> if parsing succeeds.</returns>
    public static bool TryParseDouble(
        ReadOnlySpan<char> value,
        out double result)
    {
        switch (value)
        {
            case ".inf" or ".Inf" or ".INF" or "+.inf" or "+.Inf" or "+.INF":
                result = double.PositiveInfinity;
                return true;
            case "-.inf" or "-.Inf" or "-.INF":
                result = double.NegativeInfinity;
                return true;
            case ".nan" or ".NaN" or ".NAN":
                result = double.NaN;
                return true;
        }

        // Integer-compatible YAML syntax, including radix prefixes, must also resolve as a double.
        if (TryParseInt64(
            value,
            out var integer))
        {
            result = integer;
            return true;
        }

        bool result10 = double.TryParse(
#if NETSTANDARD2_0 || NETSTANDARD2_1
            value.ToString(),
#else
            value,
#endif
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture,
            out result);
        return result10;
    }

    /// <summary>
    /// Resolves a scalar to null, Boolean, signed integer, floating-point, or string using the YAML 1.2 core schema.
    /// Explicit tags take precedence over style; untagged quoted and block scalars resolve to strings.
    /// </summary>
    /// <param name="value">Scalar text to resolve.</param>
    /// <param name="style">Scalar style.</param>
    /// <param name="tag">Scalar tag, or an empty span when untagged.</param>
    /// <returns>The resolved value, which is <see langword="null"/>, a Boolean, a numeric value, or a string.</returns>
    public static object? ResolveUntyped(
        ReadOnlySpan<char> value,
        YamlScalarStyle style,
        ReadOnlySpan<char> tag)
    {
        // Tagged values must be resolved before implicit quoting or plain-scalar rules.
        if (tag.Length != 0)
        {
            // Explicit null tags represent null independently of their text spelling.
            if (IsTag(
                tag,
                "null"))
            {
                return null;
            }

            // Parse explicit Boolean tags only with YAML's accepted Boolean spellings.
            if (IsTag(
                tag,
                "bool") && TryParseBoolean(
                value,
                out var tagged))
            {
                return tagged;
            }

            // Preserve signed integer resolution when the explicit tag and text both match.
            if (IsTag(
                tag,
                "int") && TryParseInt64(
                value,
                out var taggedInteger))
            {
                return taggedInteger;
            }

            // Explicit floating-point tags retain YAML infinity, NaN, and numeric syntax.
            if (IsTag(
                tag,
                "float") && TryParseDouble(
                value,
                out var taggedFloat))
            {
                return taggedFloat;
            }

            object? result11 = value.ToString();
            return result11;
        }

        // Untagged quoted and block scalars must remain strings, even when they resemble numbers.
        if (style != YamlScalarStyle.Plain)
        {
            object? result12 = value.ToString();
            return result12;
        }

        // Null literals take precedence over the remaining untagged plain-scalar conversions.
        if (IsNullLiteral(value))
        {
            return null;
        }

        // The core schema recognizes Boolean spellings before attempting numeric resolution.
        if (TryParseBoolean(
            value,
            out var boolean))
        {
            return boolean;
        }

        // Only plausible numeric prefixes need the more expensive integer and floating-point parsers.
        if (value.Length > 0 && (IsAsciiDigit(value[0]) || value[0] is '-' or '+' or '.'))
        {
            // Prefer an exact signed integer representation over a floating-point value.
            if (TryParseInt64(
                value,
                out var integer))
            {
                return integer;
            }

            // Values outside the integer grammar may still be valid floating-point scalars.
            if (TryParseDouble(
                value,
                out var number))
            {
                return number;
            }
        }

        object? result13 = value.ToString();
        return result13;
    }

    /// <summary>
    /// True when an untagged plain, non-null scalar resolves to bool, int or float (what
    /// <see cref="ResolveUntyped"/> would return as a non-string) without allocating.
    /// </summary>
    /// <param name="value">Untagged plain scalar text to examine.</param>
    /// <returns>Whether the scalar resolves to a Boolean or number.</returns>
    internal static bool IsPlainNonString(ReadOnlySpan<char> value)
    {
        // Empty plain scalars resolve to null, not a Boolean or number.
        if (value.IsEmpty)
        {
            return false;
        }

        var first = value[0];
        // Boolean candidates can be decided without invoking numeric scanning.
        if (first is 't' or 'T' or 'f' or 'F')
        {
            bool result14 = TryParseBoolean(
                value,
                out _);
            return result14;
        }

        // Other leading characters cannot match the supported numeric grammar.
        if (!(IsAsciiDigit(first) || first is '-' or '+' or '.'))
        {
            return false;
        }

        bool result15 = ScanDecimal(value) switch
        {
            1 => true,
            0 => false,
            _ => TryParseInt64(
            value,
            out _) || TryParseDouble(
            value,
            out _),
        };
        return result15;
    }

    /// <summary>
    /// Matches <c>[sign] digits [. digits] [e [sign] digits]</c>, which is what the integer/float parsers above accept
    /// once at least one leading digit is present. Returns 1 (number), 0 (not a number) or -1 when the parsers must
    /// decide: radix prefixes, no leading digit ('.5', '.inf', '-Infinity') or NUL characters they trim.
    /// </summary>
    /// <param name="value">Nonempty candidate scalar text.</param>
    /// <returns>One for a decimal, zero for a non-number, or minus one when full parsing is needed.</returns>
    private static int ScanDecimal(ReadOnlySpan<char> value)
    {
        var start = value[0] is '+' or '-' ? 1 : 0;
        var i = start;
        while (i < value.Length && IsAsciiDigit(value[i]))
        {
            i++;
        }

        // Radix prefixes and missing leading digits require the full parsers' extended grammar.
        if (i == start || (start == 0 && i == 1 && value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o'))
        {
            int result16 = -1;
            return result16;
        }

        // A decimal fraction may follow the required leading digits.
        if (i < value.Length && value[i] == '.')
        {
            i++;
            while (i < value.Length && IsAsciiDigit(value[i]))
            {
                i++;
            }
        }

        // An exponent is valid only when it contains digits after its optional sign.
        if (i < value.Length && value[i] is 'e' or 'E')
        {
            var j = i + 1;
            // The exponent sign belongs to the exponent, not the leading mantissa.
            if (j < value.Length && value[j] is '+' or '-')
            {
                j++;
            }

            var digits = j;
            while (j < value.Length && IsAsciiDigit(value[j]))
            {
                j++;
            }

            // Consume the exponent only after proving it has at least one digit.
            if (j > digits)
            {
                i = j;
            }
        }

        // A complete scan establishes the decimal grammar without allocating a parsed value.
        if (i == value.Length)
        {
            return 1;
        }

        int result17 = value[i] == '\0' ? -1 : 0;
        return result17;
    }

    /// <summary>Parses unsigned digits in the specified radix with overflow checking.</summary>
    /// <param name="digits">Digits following the radix prefix.</param>
    /// <param name="radix">Numeric base.</param>
    /// <param name="result">Receives the parsed value on success.</param>
    /// <returns>Whether all digits were valid and the value fit in an unsigned 64-bit integer.</returns>
    private static bool TryParseRadix(
        ReadOnlySpan<char> digits,
        int radix,
        out ulong result)
    {
        result = 0;
        // A radix prefix alone has no numeric magnitude to parse.
        if (digits.IsEmpty)
        {
            return false;
        }

        foreach (var c in digits)
        {
            var digit = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'f' => c - 'a' + 10,
                >= 'A' and <= 'F' => c - 'A' + 10,
                _ => 99,
            };
            // Check digit validity and overflow before multiplying the accumulated magnitude.
            if (digit >= radix || result > (ulong.MaxValue - (ulong)digit) / (ulong)radix)
            {
                return false;
            }

            result = (result * (ulong)radix) + (ulong)digit;
        }

        return true;
    }
}
