using System.Runtime.CompilerServices;

namespace YamlLib;

/// <summary>Provides argument validation helpers across target frameworks.</summary>
internal static class YamlGuard
{
    /// <summary>Throws if the argument is null.</summary>
    /// <param name="value">Value to validate.</param>
    /// <param name="paramName">Argument name used in the exception.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNull(
        object? value,
        [CallerArgumentExpression("value")] string? paramName = null)
    {
        // Fail at the API boundary with the caller's parameter name rather than a later null dereference.
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    /// <summary>Throws if the value is less than the specified lower bound.</summary>
    /// <param name="value">Value to validate.</param>
    /// <param name="other">Inclusive lower bound.</param>
    /// <param name="paramName">Argument name used in the exception.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfLessThan(
        int value,
        int other,
        [CallerArgumentExpression("value")] string? paramName = null)
    {
        // Enforce the caller's inclusive lower bound before invalid state reaches the operation.
        if (value < other)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                null);
        }
    }

    /// <summary>Throws if the value is greater than the specified upper bound.</summary>
    /// <param name="value">Value to validate.</param>
    /// <param name="other">Inclusive upper bound.</param>
    /// <param name="paramName">Argument name used in the exception.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfGreaterThan(
        int value,
        int other,
        [CallerArgumentExpression("value")] string? paramName = null)
    {
        // Enforce the caller's inclusive upper bound before invalid state reaches the operation.
        if (value > other)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                value,
                null);
        }
    }

    /// <summary>Throws if the string is null, empty, or entirely whitespace.</summary>
    /// <param name="value">String to validate.</param>
    /// <param name="paramName">Argument name used in the exception.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNullOrWhiteSpace(
        string? value,
        [CallerArgumentExpression("value")] string? paramName = null)
    {
        // Preserve the distinct null-argument exception before checking the string's contents.
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }

        // A supplied name must contain usable characters, not merely exist as a string.
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
                "Value cannot be empty or whitespace.",
                paramName);
        }
    }
}
