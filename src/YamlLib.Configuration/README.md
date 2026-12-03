# YamlLib.Configuration

Load `.yaml` and `.yml` files through `Microsoft.Extensions.Configuration`.

Install:

```powershell
dotnet add package YamlLib.Configuration --version 1.0.0
```

```csharp
using Microsoft.Extensions.Configuration;
using YamlLib.Configuration;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddYamlFile("app.config.yaml", optional: true, reloadOnChange: true)
    .AddYamlFile("config.local.yml", optional: true, reloadOnChange: true)
    .Build();

Console.WriteLine(configuration["App:Port"]);
```

`AddYamlFile` works like `AddJsonFile` or `AddIniFile`. Later configuration sources
keep their normal precedence, so YAML can be used alongside JSON and environment
variables.

In an ASP.NET Core app, add conventional YAML appsettings files alongside JSON:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddYamlAppSettings(builder.Environment.EnvironmentName);
```

`AddYamlAppSettings` adds `appsettings.yaml` and
`appsettings.{Environment}.yaml` next to matching JSON files. Use `AddYamlFile`
for `.yml` or custom file names.

The configuration file must contain one mapping document. Aliases, duplicate keys,
merge keys, and non-scalar keys are rejected.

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

## Feedback

Report issues or request features at
[github.com/kthe/1003-yaml/issues](https://github.com/kthe/1003-yaml/issues).
