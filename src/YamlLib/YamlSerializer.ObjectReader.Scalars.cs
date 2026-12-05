using System.Globalization;

namespace YamlLib;

/// <summary>Contains scalar conversion helpers for the serializer object reader.</summary>
public sealed partial class YamlSerializer
{
    /// <summary>Continues the object reader with scalar conversion support.</summary>
    private partial struct ObjectReader
    {
        /// <summary>Converts scalar text using builtin invariant-culture conversion rules.</summary>
        /// <param name="info">The destination scalar shape.</param>
        /// <param name="value">The decoded scalar text.</param>
        /// <param name="token">The original token used to recognize plain null values.</param>
        /// <returns>The converted scalar, or null.</returns>
        private readonly object? ConvertScalar(
            YamlTypeInfo info,
            ReadOnlySpan<char> value,
            in YamlToken token)
        {
            var code = info.Scalar;
            // String-like nullable targets accept YAML null before type-specific parsing.
            if (code is ScalarCode.String or ScalarCode.Uri or ScalarCode.Version && IsNull(token))
            {
                return null;
            }

            var invariant = CultureInfo.InvariantCulture;
            switch (code)
            {
                case ScalarCode.String:
                    var text = value.ToString();
                    return text;
                case ScalarCode.Boolean:
                    // Accept booleans only when the core-schema parser recognizes their spelling.
                    if (YamlScalarResolver.TryParseBoolean(
                    value,
                    out var boolean))
                    {
                        return boolean;
                    }

                    break;
                case ScalarCode.Char:
                    // A char requires exactly one UTF-16 code unit.
                    if (value.Length == 1)
                    {
                        var character = value[0];
                        return character;
                    }

                    break;
                case ScalarCode.SByte or ScalarCode.Byte or ScalarCode.Int16 or ScalarCode.UInt16 or ScalarCode.Int32 or
                    ScalarCode.UInt32 or ScalarCode.Int64:
                    // Parse signed text once, then use checked conversions to reject overflow.
                    if (YamlScalarResolver.TryParseInt64(
                    value,
                    out var integer))
                    {
                        try
                        {
                            var converted = code switch
                            {
                                ScalarCode.SByte => checked((sbyte)integer),
                                ScalarCode.Byte => checked((byte)integer),
                                ScalarCode.Int16 => checked((short)integer),
                                ScalarCode.UInt16 => checked((ushort)integer),
                                ScalarCode.Int32 => checked((int)integer),
                                ScalarCode.UInt32 => checked((uint)integer),
                                _ => (object)integer,
                            };
                            return converted;
                        }
                        catch (OverflowException)
                        {
                        }
                    }

                    break;
                case ScalarCode.UInt64:
                    // Unsigned parsing permits values beyond Int64.MaxValue.
                    if (YamlScalarResolver.TryParseUInt64(
                    value,
                    out var unsigned))
                    {
                        return unsigned;
                    }

                    break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                case ScalarCode.Int128:
                    // Wider integral types are supported only on modern target frameworks.
                    if (Int128.TryParse(
                    value,
                    NumberStyles.AllowLeadingSign,
                    invariant,
                    out var int128))
                    {
                        return int128;
                    }

                    break;
                case ScalarCode.UInt128:
                    // Keep the unsigned parse style aligned with the previous numeric contracts.
                    if (UInt128.TryParse(
                    value,
                    NumberStyles.None,
                    invariant,
                    out var uint128))
                    {
                        return uint128;
                    }

                    break;
#endif
#if NETSTANDARD2_0 || NETSTANDARD2_1
                case ScalarCode.Single or ScalarCode.Double:
#else
                case ScalarCode.Half or ScalarCode.Single or ScalarCode.Double:
#endif
                    // Floating-point inputs share one parser before narrowing to the requested type.
                    if (YamlScalarResolver.TryParseDouble(
                    value,
                    out var number))
                    {
                        var converted = code switch
                        {
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                            ScalarCode.Half => (Half)number,
#endif
                            ScalarCode.Single => (float)number,
                            _ => (object)number,
                        };
                        return converted;
                    }

                    break;
                case ScalarCode.Decimal:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older target APIs accept strings instead of spans for decimal parsing.
                    if (decimal.TryParse(
                    value.ToString(),
                    NumberStyles.Float,
                    invariant,
                    out var dec))
#else
                    // Use the span overload on modern targets to avoid temporary strings.
                    if (decimal.TryParse(
                    value,
                    NumberStyles.Float,
                    invariant,
                    out var dec))
#endif
                    {
                        return dec;
                    }

                    break;
                case ScalarCode.Enum:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Preserve the case-insensitive enum behavior on compatibility targets.
                    if (NetStandardCompat.TryParseEnum(
                    info.Type,
                    value,
                    out var enumValue))
#else
                    // The modern overload can parse the original span directly.
                    if (Enum.TryParse(
                    info.Type,
                    value,
                    ignoreCase: true,
                    out var enumValue))
#endif
                    {
                        return enumValue;
                    }

                    break;
                case ScalarCode.Guid:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older framework parsing requires a temporary string.
                    if (Guid.TryParse(
                    value.ToString(),
                    out var guid))
#else
                    // Prefer span parsing where the target framework exposes it.
                    if (Guid.TryParse(
                    value,
                    out var guid))
#endif
                    {
                        return guid;
                    }

                    break;
                case ScalarCode.DateTime:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older framework parsing requires a temporary string.
                    if (DateTime.TryParse(
                    value.ToString(),
                    invariant,
                    DateTimeStyles.RoundtripKind,
                    out var dateTime))
#else
                    // Prefer span parsing while retaining round-trip timezone semantics.
                    if (DateTime.TryParse(
                    value,
                    invariant,
                    DateTimeStyles.RoundtripKind,
                    out var dateTime))
#endif
                    {
                        return dateTime;
                    }

                    break;
                case ScalarCode.DateTimeOffset:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older framework parsing requires a temporary string.
                    if (DateTimeOffset.TryParse(
                    value.ToString(),
                    invariant,
                    DateTimeStyles.None,
                    out var offset))
#else
                    // Prefer span parsing on modern targets without changing accepted styles.
                    if (DateTimeOffset.TryParse(
                    value,
                    invariant,
                    DateTimeStyles.None,
                    out var offset))
#endif
                    {
                        return offset;
                    }

                    break;
#if !NETSTANDARD2_0 && !NETSTANDARD2_1
                case ScalarCode.DateOnly:
                    // DateOnly conversion is available only on supported modern targets.
                    if (DateOnly.TryParse(
                    value,
                    invariant,
                    out var date))
                    {
                        return date;
                    }

                    break;
                case ScalarCode.TimeOnly:
                    // TimeOnly conversion is available only on supported modern targets.
                    if (TimeOnly.TryParse(
                    value,
                    invariant,
                    out var time))
                    {
                        return time;
                    }

                    break;
#endif
                case ScalarCode.TimeSpan:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older framework parsing requires a temporary string.
                    if (TimeSpan.TryParse(
                    value.ToString(),
                    invariant,
                    out var span))
#else
                    // Use span parsing where available while preserving invariant culture.
                    if (TimeSpan.TryParse(
                    value,
                    invariant,
                    out var span))
#endif
                    {
                        return span;
                    }

                    break;
                case ScalarCode.Uri:
                    // Accept relative as well as absolute URI text, matching the public contract.
                    if (Uri.TryCreate(
                    value.ToString(),
                    UriKind.RelativeOrAbsolute,
                    out var uri))
                    {
                        return uri;
                    }

                    break;
                case ScalarCode.Version:
#if NETSTANDARD2_0 || NETSTANDARD2_1
                    // Older framework parsing requires a temporary string.
                    if (Version.TryParse(
                    value.ToString(),
                    out var version))
#else
                    // Parse directly from the source span on modern targets.
                    if (Version.TryParse(
                    value,
                    out var version))
#endif
                    {
                        return version;
                    }

                    break;
            }

            var scalarText = value.ToString();
            throw new YamlException($"Cannot convert '{scalarText}' to {info.Type.Name}.");
        }
    }
}
