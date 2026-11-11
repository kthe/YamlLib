using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using YamlForge;
using YamlForge.Configuration;

var builder = Host.CreateApplicationBuilder(args);

// Replace the default JSON sources, then restore environment/CLI override precedence.
builder.Configuration.Sources.Clear();
builder.Configuration
    .SetBasePath(AppContext.BaseDirectory)
    .AddYamlAppSettings(builder.Environment.EnvironmentName, optional: false)
    .AddEnvironmentVariables()
    .AddCommandLine(args);

builder.Services.Configure<AppSettings>(builder.Configuration.GetSection("App"));
using var host = builder.Build();
var settings = host.Services.GetRequiredService<IOptions<AppSettings>>().Value;

Console.WriteLine($"Environment: {builder.Environment.EnvironmentName}");
Console.WriteLine($"Hello from {settings.Name}! Port: {settings.Port}");
Console.WriteLine($"Features: {string.Join(", ", settings.Features)}");

var yaml = new YamlSerializer();
var serialized = yaml.Serialize(settings);
Console.WriteLine("\nSerialized settings:");
Console.WriteLine(serialized);
var restored = yaml.Deserialize<AppSettings>(serialized)
    ?? throw new InvalidOperationException("The settings round-trip returned null.");
Console.WriteLine($"Round-trip: {restored.Name}, {restored.Features.Length} features");

// Edit an arbitrary YAML document through the DOM without a .NET model.
var document = (YamlMapping)YamlNode.Parse(serialized)!;
document.Remove("port");
((YamlSequence)document["features"]!).Add(new YamlScalar("dom editing"));
document.Add("notes", new YamlScalar("multi-line\ntext is written as a block\n"));
Console.WriteLine("\nEdited document:");
Console.Write(document.ToYaml());

public sealed class AppSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
    public string[] Features { get; set; } = [];
}
