using Microsoft.Extensions.Configuration.Json;
using YamlLib.Configuration;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    EnvironmentName = "Production",
    ContentRootPath = AppContext.BaseDirectory,
});

if (builder.Configuration["App:Name"] != "json-env")
    throw new InvalidOperationException("The default web host did not load the JSON fixture.");

var jsonSources = builder.Configuration.Sources.OfType<JsonConfigurationSource>()
    .Where(source => source.Path?.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase) == true)
    .ToArray();
builder.Configuration.AddYamlAppSettings(builder.Environment.EnvironmentName);
if (builder.Configuration["App:Name"] != "yaml-env" ||
    builder.Configuration["App:Port"] != "8080" ||
    builder.Configuration["App:JsonOnly"] != "old")
    throw new InvalidOperationException("The web host did not combine JSON and YAML appsettings.");

if (!jsonSources.SequenceEqual(builder.Configuration.Sources.OfType<JsonConfigurationSource>()
        .Where(source => source.Path?.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase) == true)) ||
    builder.Configuration.Sources.OfType<YamlConfigurationSource>().Count() != 2)
    throw new InvalidOperationException("The web host did not retain its JSON sources and add two YAML sources.");

var app = builder.Build();
Console.WriteLine("PASS ASP.NET Core " + Environment.Version + " additive YAML appsettings");
await app.DisposeAsync();
