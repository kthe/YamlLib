using Microsoft.Extensions.Configuration;

namespace YamlForge.Configuration;

public sealed class YamlConfigurationSource : FileConfigurationSource
{
    /// <summary>Maximum number of UTF-16 characters accepted from a configuration file.</summary>
    public int MaxInputLength { get; set; } = YamlFlattener.DefaultMaxInputLength;

    public override IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        if (MaxInputLength < 1)
            throw new InvalidOperationException($"{nameof(MaxInputLength)} must be greater than zero.");

        EnsureDefaults(builder);
        return new YamlConfigurationProvider(this);
    }
}
