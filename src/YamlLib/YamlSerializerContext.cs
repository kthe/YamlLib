namespace YamlLib;

/// <summary>Supplies generated contracts without changing the default reflection-based serializer.</summary>
public abstract class YamlSerializerContext
{
    /// <summary>Initializes a generated contract resolver.</summary>
    protected YamlSerializerContext()
    {
    }

    /// <summary>Gets the generated contract for a type, or null when it is not registered.</summary>
    /// <param name="type">The requested CLR type.</param>
    /// <returns>A generated contract, or null.</returns>
    public abstract YamlTypeContract? GetTypeInfo(Type type);
}

/// <summary>Registers a root type and its reachable graph for source generation.</summary>
/// <param name="type">The root type to generate.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class YamlSerializableAttribute(Type type) : Attribute
{
    /// <summary>Gets the registered root type.</summary>
    public Type Type { get; } = type;
}
