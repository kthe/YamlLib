using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;

namespace YamlForge.Configuration;

public static class YamlConfigurationExtensions
{
    public static IConfigurationBuilder AddYamlFile(
        this IConfigurationBuilder builder,
        string path,
        bool optional = false,
        bool reloadOnChange = false) =>
        builder.AddYamlFile(null, path, optional, reloadOnChange);

    public static IConfigurationBuilder AddYamlFile(
        this IConfigurationBuilder builder,
        IFileProvider? provider,
        string path,
        bool optional,
        bool reloadOnChange)
    {
        if (builder is null) throw new ArgumentNullException(nameof(builder));
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("The path cannot be null or whitespace.", nameof(path));

        return builder.AddYamlFile(source =>
        {
            source.FileProvider = provider;
            source.Path = path;
            source.Optional = optional;
            source.ReloadOnChange = reloadOnChange;
            source.ResolveFileProvider();
        });
    }

    public static IConfigurationBuilder AddYamlFile(
        this IConfigurationBuilder builder,
        Action<YamlConfigurationSource> configureSource)
    {
        if (builder is null) throw new ArgumentNullException(nameof(builder));
        if (configureSource is null) throw new ArgumentNullException(nameof(configureSource));
        return builder.Add(configureSource);
    }

    /// <summary>
    /// Adds appsettings.yaml and an optional environment-specific YAML file.
    /// When matching JSON appsettings sources exist, each YAML source is inserted immediately
    /// after its JSON source so later providers keep their precedence.
    /// </summary>
    public static IConfigurationBuilder AddYamlAppSettings(
        this IConfigurationBuilder builder,
        string? environmentName = null,
        bool optional = true,
        bool reloadOnChange = true)
    {
        if (builder is null) throw new ArgumentNullException(nameof(builder));
        if (environmentName is not null &&
            (string.IsNullOrWhiteSpace(environmentName) ||
             environmentName.IndexOfAny(['/', '\\', ':']) >= 0 ||
             environmentName is "." or ".."))
        {
            throw new ArgumentException("The environment name must be a non-empty file name segment.", nameof(environmentName));
        }

        AddAlongsideJson(builder, "appsettings.json", "appsettings.yaml", optional, reloadOnChange);
        if (environmentName is not null)
        {
            AddAlongsideJson(builder, $"appsettings.{environmentName}.json",
                $"appsettings.{environmentName}.yaml", optional: true, reloadOnChange);
        }

        return builder;
    }

    private static void AddAlongsideJson(
        IConfigurationBuilder builder,
        string jsonName,
        string yamlName,
        bool optional,
        bool reloadOnChange)
    {
        var matched = false;
        for (var index = builder.Sources.Count - 1; index >= 0; index--)
        {
            if (builder.Sources[index] is not JsonConfigurationSource json ||
                !string.Equals(Path.GetFileName(json.Path), jsonName, StringComparison.OrdinalIgnoreCase))
                continue;

            builder.Sources.Insert(index + 1, new YamlConfigurationSource
            {
                FileProvider = json.FileProvider,
                Path = json.Path!.Substring(0, json.Path.Length - ".json".Length) + ".yaml",
                Optional = optional,
                ReloadOnChange = reloadOnChange,
                ReloadDelay = json.ReloadDelay,
                OnLoadException = json.OnLoadException,
            });
            matched = true;
        }

        if (!matched)
            builder.AddYamlFile(yamlName, optional, reloadOnChange);
    }
}
