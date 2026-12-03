using System.Runtime.CompilerServices;

namespace YamlLib;

internal static class YamlGuard
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNull(object? value, [CallerArgumentExpression("value")] string? paramName = null)
    {
        if (value is null) throw new ArgumentNullException(paramName);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfLessThan(int value, int other, [CallerArgumentExpression("value")] string? paramName = null)
    {
        if (value < other) throw new ArgumentOutOfRangeException(paramName, value, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfGreaterThan(int value, int other, [CallerArgumentExpression("value")] string? paramName = null)
    {
        if (value > other) throw new ArgumentOutOfRangeException(paramName, value, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfNullOrWhiteSpace(string? value, [CallerArgumentExpression("value")] string? paramName = null)
    {
        if (value is null) throw new ArgumentNullException(paramName);
        if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Value cannot be empty or whitespace.", paramName);
    }
}
