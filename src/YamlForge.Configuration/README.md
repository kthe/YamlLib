# YamlForge.Configuration

A YAML file provider for `Microsoft.Extensions.Configuration`, backed by YamlForge.

```powershell
dotnet add package YamlForge.Configuration
```

```csharp
using Microsoft.Extensions.Configuration;
using YamlForge.Configuration;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddYamlFile("app.config.yaml", optional: true, reloadOnChange: true)
    .AddYamlFile("config.local.yml", optional: true, reloadOnChange: true)
    .Build();

Console.WriteLine(configuration["App:Port"]);
```

`AddYamlFile` accepts any path and either `.yaml` or `.yml`. It adds a configuration source, just like `AddJsonFile` or `AddIniFile`; later sources take precedence for duplicate keys. Existing JSON settings remain available.

In an ASP.NET Core app, add the conventional YAML appsettings files alongside the default JSON files:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddYamlAppSettings(builder.Environment.EnvironmentName);
```

`AddYamlAppSettings` adds `appsettings.yaml` and `appsettings.{Environment}.yaml`. When matching JSON appsettings sources exist, each YAML source is inserted immediately after its JSON counterpart, so environment variables and command-line sources retain their precedence. For `.yml` names or other file names, call `AddYamlFile` directly.

The configuration provider requires one document with a mapping root. It rejects aliases, duplicate keys, merge keys, and non-scalar mapping keys.

Configuration input is limited to 64 nested levels and 4 Mi UTF-16 characters by
default. Set `YamlConfigurationSource.MaxInputLength` in the source callback when
your application needs a lower bound:

```csharp
builder.Configuration.AddYamlFile(source =>
{
    source.Path = "appsettings.yaml";
    source.MaxInputLength = 256 * 1024;
});
```

See the repository's
[configuration limitations](https://github.com/kthe/1003-yaml#configuration) and
[security guidance](https://github.com/kthe/1003-yaml/blob/main/SECURITY.md) before
loading YAML from untrusted locations.
