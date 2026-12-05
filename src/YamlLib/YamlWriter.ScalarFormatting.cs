using System.Globalization;

namespace YamlLib;

/// <summary>Contains scalar classification and YAML escaping operations for <see cref="YamlWriter"/>.</summary>
public sealed partial class YamlWriter
{
    /// <summary>Writes the scalar; returns true when it ended with its own line break (block scalar).</summary>
    /// <param name="value">Scalar text to write.</param>
    /// <param name="isKey">Whether the scalar is a mapping key.</param>
    /// <param name="contentIndent">Indentation for literal block content.</param>
    /// <returns>Whether writing the scalar already ended the line.</returns>
    private bool WriteScalarText(
        ReadOnlySpan<char> value,
        bool isKey,
        int contentIndent)
    {
        switch (Classify(
            value,
            isKey))
        {
            case ScalarKind.Plain:
                Write(value);
                return false;
            case ScalarKind.SingleQuoted:
                WriteSingleQuoted(value);
                return false;
            case ScalarKind.Literal:
                WriteLiteral(
                value,
                contentIndent);
                return true;
            default:
                WriteDoubleQuoted(value);
                return false;
        }
    }

    /// <summary>Identifies the representation selected for a scalar.</summary>
    private enum ScalarKind
    {
        Plain,
        SingleQuoted,
        DoubleQuoted,
        Literal,
    }

    /// <summary>Chooses a safe plain, quoted, or literal representation for scalar text.</summary>
    /// <param name="value">Text to classify.</param>
    /// <param name="isKey">Whether the scalar is a mapping key.</param>
    /// <returns>The chosen scalar representation.</returns>
    private static ScalarKind Classify(
        ReadOnlySpan<char> value,
        bool isKey)
    {
        // Empty scalars need quotes so they are not parsed as omitted values.
        if (value.IsEmpty)
        {
            ScalarKind result = ScalarKind.SingleQuoted;
            return result;
        }

        // Fast path: printable ASCII without ':' or '#' can only be disqualified by its first/last character or by
        // looking like a null/bool literal, so one vectorized scan replaces the per-character checks below.
        if (!value.ContainsAnyExcept(PlainBodyChars))
        {
            var fastKind = IsPlainSafeEnds(value) ? ScalarKind.Plain : ScalarKind.SingleQuoted;
            return fastKind;
        }

        var hasBreak = false;
        var needsEscape = false;
        foreach (var c in value)
        {
            // Newlines permit a literal block only when every other character is printable.
            if (c == '\n')
            {
                hasBreak = true;
            }
            else if (!IsPrintable(c))
            {
                // Mark the scalar for double-quoted output because this character needs escaping.
                needsEscape = true;
                break;
            }
        }

        // Escapes are available only in the double-quoted representation.
        if (needsEscape)
        {
            ScalarKind result1 = ScalarKind.DoubleQuoted;
            return result1;
        }

        // Literal style is reserved for multiline values that are not mapping keys.
        if (hasBreak)
        {
            var multilineKind = !isKey && CanBeLiteral(value) ? ScalarKind.Literal : ScalarKind.DoubleQuoted;
            return multilineKind;
        }

        var plainKind = IsPlainSafe(value) ? ScalarKind.Plain : ScalarKind.SingleQuoted;
        return plainKind;
    }

    /// <summary>Tests whether a character can be emitted without an escape.</summary>
    /// <param name="c">Character to test.</param>
    /// <returns>Whether the character is printable in this writer.</returns>
    private static bool IsPrintable(char c)
    {
        bool result2 = c is '\t' or (>= ' ' and <= '~') or
        (>= '\u00A0' and <= '\uD7FF' and not '\u2028' and not '\u2029') or
        (>= '\uD800' and <= '\uFFFD' and not '\uFEFF');
        return result2;
    }

    /// <summary>Checks whether the first nonempty line permits unambiguous literal block indentation.</summary>
    /// <param name="value">Multiline text to inspect.</param>
    /// <returns>Whether literal block style can be used.</returns>
    private static bool CanBeLiteral(ReadOnlySpan<char> value)
    {
        foreach (var line in value.EnumerateLines())
        {
            // Blank lines do not determine the indentation rule for a literal scalar.
            if (line.IsEmpty)
            {
                continue;
            }

            var canIndent = line[0] is not (' ' or '\t');
            return canIndent;
        }

        return false;
    }

    /// <summary>Checks whether scalar text can be written plain without YAML ambiguity.</summary>
    /// <param name="value">Nonempty scalar text.</param>
    /// <returns>Whether plain style is safe.</returns>
    private static bool IsPlainSafe(ReadOnlySpan<char> value)
    {
        // Boundary and reserved-word checks reject scalar forms before internal separators are considered.
        if (!IsPlainSafeEnds(value))
        {
            return false;
        }

        var hasAmbiguousSeparator = value.Contains(
            ": ",
            StringComparison.Ordinal) ||
            value.Contains(
            " #",
            StringComparison.Ordinal) ||
            value.Contains(
            ":\t",
            StringComparison.Ordinal) ||
            value.Contains(
            "\t#",
            StringComparison.Ordinal);
        var isSafe = !hasAmbiguousSeparator;
        return isSafe;
    }

    /// <summary>Checks scalar boundaries and reserved words that disallow plain style.</summary>
    /// <param name="value">Nonempty scalar text.</param>
    /// <returns>Whether its boundaries and spelling are safe.</returns>
    private static bool IsPlainSafeEnds(ReadOnlySpan<char> value)
    {
        var first = value[0];
        // Leading indicators can change a plain scalar into YAML syntax.
        if (first is '-' or '?' or ':' or ',' or '[' or ']' or '{' or '}' or '#' or '&' or '*' or '!' or '|' or '>' or
            '\'' or '"' or '%' or '@' or '`' or ' ' or '\t' or '.' or '+' or '~' or (>= '0' and <= '9'))
        {
            return false;
        }

        // Trailing whitespace or colon can merge with following YAML syntax.
        if (value[^1] is ' ' or '\t' or ':')
        {
            return false;
        }

        // Quote null/bool literals, including YAML 1.1 booleans for compatibility with older parsers.
        var isSafe = value.Length > 5 || !IsReservedWord(value);
        return isSafe;
    }

    /// <summary>
    /// Case-insensitive match against null, true, false, y, yes, n, no, on, off. Only ASCII letters can match: no
    /// non-ASCII character lower-cases (invariant) to one of the letters involved, so ASCII folding is exact.
    /// </summary>
    /// <param name="value">Nonempty scalar text to inspect.</param>
    /// <returns>Whether the text is a reserved null or Boolean spelling.</returns>
    private static bool IsReservedWord(ReadOnlySpan<char> value)
    {
        var a = value[0] | 0x20;
        switch (value.Length)
        {
            case 1:
                var isShortBoolean = a is 'y' or 'n';
                return isShortBoolean;
            case 2:
                var b = value[1] | 0x20;
                var isTwoLetterBoolean = (a == 'n' && b == 'o') || (a == 'o' && b == 'n');
                return isTwoLetterBoolean;
            case 3:
                {
                    bool result3 = (a == 'y' && (value[1] | 0x20) == 'e' && (value[2] | 0x20) == 's') ||
                    (a == 'o' && (value[1] | 0x20) == 'f' && (value[2] | 0x20) == 'f');
                    return result3;
                }
            case 4:
                {
                    bool result4 = (a == 'n' && (value[1] | 0x20) == 'u' && (value[2] | 0x20) == 'l' && (value[3] | 0x20) == 'l') ||
                    (a == 't' && (value[1] | 0x20) == 'r' && (value[2] | 0x20) == 'u' && (value[3] | 0x20) == 'e');
                    return result4;
                }
            case 5:
                {
                    bool result5 = a == 'f' && (value[1] | 0x20) == 'a' && (value[2] | 0x20) == 'l' && (value[3] | 0x20) == 's' &&
                    (value[4] | 0x20) == 'e';
                    return result5;
                }
            default:
                return false;
        }
    }

    /// <summary>Writes single-quoted text, doubling embedded apostrophes.</summary>
    /// <param name="value">Scalar text.</param>
    private void WriteSingleQuoted(ReadOnlySpan<char> value)
    {
        Write('\'');
        while (true)
        {
            var index = value.IndexOf('\'');
            // Write the remaining span directly once no apostrophe needs doubling.
            if (index < 0)
            {
                Write(value);
                break;
            }

            Write(value[..(index + 1)]);
            Write('\'');
            value = value[(index + 1)..];
        }

        Write('\'');
    }

    /// <summary>Writes double-quoted text with YAML escapes for special characters.</summary>
    /// <param name="value">Scalar text.</param>
    private void WriteDoubleQuoted(ReadOnlySpan<char> value)
    {
        Span<char> hex = stackalloc char[6];
        hex[0] = '\\';
        hex[1] = 'u';
        Write('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    Write("\\\"");
                    break;
                case '\\':
                    Write("\\\\");
                    break;
                case '\0':
                    Write("\\0");
                    break;
                case '\a':
                    Write("\\a");
                    break;
                case '\b':
                    Write("\\b");
                    break;
                case '\t':
                    Write("\\t");
                    break;
                case '\n':
                    Write("\\n");
                    break;
                case '\v':
                    Write("\\v");
                    break;
                case '\f':
                    Write("\\f");
                    break;
                case '\r':
                    Write("\\r");
                    break;
                case '\x1B':
                    Write("\\e");
                    break;
                case '\u0085':
                    Write("\\N");
                    break;
                case '\u00A0':
                    Write("\\_");
                    break;
                case '\u2028':
                    Write("\\L");
                    break;
                case '\u2029':
                    Write("\\P");
                    break;
                default:
                    // Printable characters need no escape; encode the rest as Unicode escapes.
                    if (IsPrintable(c))
                    {
                        Write(c);
                    }
                    // Control and nonprintable characters use YAML's fixed-width Unicode escape.
                    else
                    {
                        ((int)c).TryFormat(
                        hex[2..],
                        out _,
                        "X4",
                        CultureInfo.InvariantCulture);
                        Write(hex);
                    }

                    break;
            }
        }

        Write('"');
    }

    /// <summary>Writes a literal block scalar with a chomping indicator matching its trailing newlines.</summary>
    /// <param name="value">Nonempty multiline scalar text.</param>
    /// <param name="indent">Indentation of nonempty content lines.</param>
    private void WriteLiteral(
        ReadOnlySpan<char> value,
        int indent)
    {
        Write('|');
        // Strip trailing newlines only through the chomping indicator chosen below.
        if (value[^1] != '\n')
        {
            Write('-');
        }
        else if (value.Length > 1 && value[^2] == '\n')
        {
            // Preserve additional trailing line breaks using YAML's keep-chomping indicator.
            Write('+');
        }

        WriteNewLine();
        var body = value[^1] == '\n' ? value[..^1] : value;
        foreach (var line in body.EnumerateLines())
        {
            // Empty lines carry a newline but need no indentation prefix.
            if (!line.IsEmpty)
            {
                WriteIndent(indent);
                Write(line);
            }

            WriteNewLine();
        }

        // Flush only after a standalone block scalar completes the document root.
        if (depth == 0)
        {
            FlushIfNeeded();
        }
    }

}
