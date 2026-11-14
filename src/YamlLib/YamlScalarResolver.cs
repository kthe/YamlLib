using System.Globalization;

namespace YamlLib;

/// <summary>YAML 1.2 core-schema scalar resolution helpers.</summary>
public static class YamlScalarResolver
{
    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';
    public const string NullTag = "tag:yaml.org,2002:null";
    public const string StringTag = "tag:yaml.org,2002:str";

    /// <summary>True when an untagged/plain scalar or a !!null tagged scalar represents null.</summary>
    public static bool IsNull(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> tag)
    {
        if (tag.Length != 0)
        {
            return IsTag(tag, "null");
        }

        return style == YamlScalarStyle.Plain && IsNullLiteral(value);
    }

    public static bool IsNullLiteral(ReadOnlySpan<char> value) =>
        value.Length == 0 || value is "~" or "null" or "Null" or "NULL";

    /// <summary>True for '!!name' or 'tag:yaml.org,2002:name' / '!&lt;tag:yaml.org,2002:name&gt;'.</summary>
    public static bool IsTag(ReadOnlySpan<char> tag, string name)
    {
        if (tag.StartsWith("!!"))
        {
            return tag[2..].SequenceEqual(name);
        }

        if (tag.StartsWith("!<") && tag.EndsWith(">"))
        {
            tag = tag[2..^1];
        }

        return tag.StartsWith("tag:yaml.org,2002:") && tag[18..].SequenceEqual(name);
    }

    public static bool TryParseBoolean(ReadOnlySpan<char> value, out bool result)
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

    public static bool TryParseInt64(ReadOnlySpan<char> value, out long result)
    {
        if (value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o')
        {
            var hex = value[1] == 'x';
            if (TryParseRadix(value[2..], hex ? 16 : 8, out var unsigned) && unsigned <= long.MaxValue)
            {
                result = (long)unsigned;
                return true;
            }

            result = 0;
            return false;
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        return long.TryParse(value.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result);
#else
        return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result);
#endif
    }

    public static bool TryParseUInt64(ReadOnlySpan<char> value, out ulong result)
    {
        if (value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o')
        {
            return TryParseRadix(value[2..], value[1] == 'x' ? 16 : 8, out result);
        }

        if (value.Length > 0 && value[0] == '+')
        {
            value = value[1..];
        }

#if NETSTANDARD2_0 || NETSTANDARD2_1
        return ulong.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out result);
#else
        return ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);
#endif
    }

    public static bool TryParseDouble(ReadOnlySpan<char> value, out double result)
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

        if (TryParseInt64(value, out var integer))
        {
            result = integer;
            return true;
        }

        return double.TryParse(
#if NETSTANDARD2_0 || NETSTANDARD2_1
            value.ToString(),
#else
            value,
#endif
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture,
            out result);
    }

    /// <summary>
    /// Resolves an untyped scalar to null, bool, long, double or string using the core schema.
    /// Quoted and block scalars are always strings.
    /// </summary>
    public static object? ResolveUntyped(ReadOnlySpan<char> value, YamlScalarStyle style, ReadOnlySpan<char> tag)
    {
        if (tag.Length != 0)
        {
            if (IsTag(tag, "null"))
            {
                return null;
            }

            if (IsTag(tag, "bool") && TryParseBoolean(value, out var tagged))
            {
                return tagged;
            }

            if (IsTag(tag, "int") && TryParseInt64(value, out var taggedInteger))
            {
                return taggedInteger;
            }

            if (IsTag(tag, "float") && TryParseDouble(value, out var taggedFloat))
            {
                return taggedFloat;
            }

            return value.ToString();
        }

        if (style != YamlScalarStyle.Plain)
        {
            return value.ToString();
        }

        if (IsNullLiteral(value))
        {
            return null;
        }

        if (TryParseBoolean(value, out var boolean))
        {
            return boolean;
        }

        if (value.Length > 0 && (IsAsciiDigit(value[0]) || value[0] is '-' or '+' or '.'))
        {
            if (TryParseInt64(value, out var integer))
            {
                return integer;
            }

            if (TryParseDouble(value, out var number))
            {
                return number;
            }
        }

        return value.ToString();
    }

    /// <summary>
    /// True when an untagged plain, non-null scalar resolves to bool, int or float (what
    /// <see cref="ResolveUntyped"/> would return as a non-string) without allocating.
    /// </summary>
    internal static bool IsPlainNonString(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return false;
        }

        var first = value[0];
        if (first is 't' or 'T' or 'f' or 'F')
        {
            return TryParseBoolean(value, out _);
        }

        if (!(IsAsciiDigit(first) || first is '-' or '+' or '.'))
        {
            return false;
        }

        return ScanDecimal(value) switch
        {
            1 => true,
            0 => false,
            _ => TryParseInt64(value, out _) || TryParseDouble(value, out _),
        };
    }

    /// <summary>
    /// Matches <c>[sign] digits [. digits] [e [sign] digits]</c>, which is what the integer/float parsers above accept
    /// once at least one leading digit is present. Returns 1 (number), 0 (not a number) or -1 when the parsers must
    /// decide: radix prefixes, no leading digit ('.5', '.inf', '-Infinity') or NUL characters they trim.
    /// </summary>
    private static int ScanDecimal(ReadOnlySpan<char> value)
    {
        var start = value[0] is '+' or '-' ? 1 : 0;
        var i = start;
        while (i < value.Length && IsAsciiDigit(value[i]))
        {
            i++;
        }

        if (i == start || (start == 0 && i == 1 && value.Length > 2 && value[0] == '0' && value[1] is 'x' or 'o'))
        {
            return -1;
        }

        if (i < value.Length && value[i] == '.')
        {
            i++;
            while (i < value.Length && IsAsciiDigit(value[i]))
            {
                i++;
            }
        }

        if (i < value.Length && value[i] is 'e' or 'E')
        {
            var j = i + 1;
            if (j < value.Length && value[j] is '+' or '-')
            {
                j++;
            }

            var digits = j;
            while (j < value.Length && IsAsciiDigit(value[j]))
            {
                j++;
            }

            if (j > digits)
            {
                i = j;
            }
        }

        if (i == value.Length)
        {
            return 1;
        }

        return value[i] == '\0' ? -1 : 0;
    }

    private static bool TryParseRadix(ReadOnlySpan<char> digits, int radix, out ulong result)
    {
        result = 0;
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
            if (digit >= radix || result > (ulong.MaxValue - (ulong)digit) / (ulong)radix)
            {
                return false;
            }

            result = (result * (ulong)radix) + (ulong)digit;
        }

        return true;
    }
}
