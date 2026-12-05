using System.Text.Json;

namespace YamlLib;

/// <summary>Options controlling <see cref="YamlSerializer"/>. Instances are immutable once used.</summary>
public sealed class YamlSerializerOptions
{
    /// <summary>Gets the default serializer options.</summary>
    public static YamlSerializerOptions Default { get; } = new();

    /// <summary>Policy used to convert CLR property names to YAML keys. Defaults to camelCase; null keeps names as-is.</summary>
    public JsonNamingPolicy? PropertyNamingPolicy { get; init; } = JsonNamingPolicy.CamelCase;

    /// <summary>Match YAML keys to properties case-insensitively when deserializing.</summary>
    public bool PropertyNameCaseInsensitive
    {
        get; init;
    }

    /// <summary>Skip unknown keys instead of throwing.</summary>
    public bool IgnoreUnknownProperties
    {
        get; init;
    }

    /// <summary>Do not write properties whose value is null.</summary>
    public bool OmitNullValues
    {
        get; init;
    }

    /// <summary>Gets the opt-in generated contract resolver; null preserves reflection-based metadata.</summary>
    public YamlSerializerContext? TypeInfoResolver
    {
        get; init;
    }

    /// <summary>Reject non-builtin types without generated contracts instead of falling back to reflection.</summary>
    public bool RequireGeneratedTypes
    {
        get; init;
    }

    /// <summary>Maximum object nesting depth for reading and writing.</summary>
    public int MaxDepth { get; init; } = 64;

    /// <summary>Maximum number of UTF-16 characters accepted by deserialization operations.</summary>
    public int MaxInputLength { get; init; } = YamlParser.DefaultMaxInputLength;

    /// <summary>Maximum number of YAML alias events accepted in one document stream.</summary>
    public int MaxAliasCount { get; init; } = YamlParser.DefaultMaxAliasCount;
}

/// <summary>Overrides the YAML key used for a property.</summary>
/// <param name="name">The explicit YAML mapping key.</param>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class YamlPropertyNameAttribute(string name) : Attribute
{
    /// <summary>Gets the YAML mapping key used for the annotated member.</summary>
    public string Name { get; } = name;
}

/// <summary>Excludes a property from serialization and deserialization.</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class YamlIgnoreAttribute : Attribute;
