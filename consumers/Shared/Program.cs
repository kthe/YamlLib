using System;
using System.IO;
using Microsoft.Extensions.Configuration;
using YamlLib;
using YamlLib.Configuration;

internal static class Program
{
    private static int Main()
    {
        var input = new Settings { Name = "demo", Port = 8080, Tags = new[] { "one", "two" } };
        var serializer = new YamlSerializer();
        var text = serializer.Serialize(input);
        var output = serializer.Deserialize<Settings>(text);
        if (output == null || output.Name != input.Name || output.Port != input.Port ||
            output.Tags == null || output.Tags.Length != 2 || output.Tags[1] != "two")
            throw new Exception("Typed YAML round trip failed.");

        var node = YamlNode.Parse("App:\n  Port: 8080\n");
        if (node == null || YamlNode.Parse(node.ToYaml()) == null)
            throw new Exception("Document parse/write failed.");

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddYamlAppSettings("Production", optional: false, reloadOnChange: false)
            .AddYamlFile("app.config.yaml")
            .AddYamlFile("config.local.yml")
            .Build();
        if (configuration["App:Name"] != "production" ||
            configuration["App:Port"] != "8080" ||
            configuration["App:Custom"] != "local" ||
            configuration["App:LocalOnly"] != "present")
            throw new Exception("YAML file names or configuration precedence failed.");

        Console.WriteLine("PASS " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription +
            " | YamlLib=" + typeof(YamlNode).Assembly.GetName().Version +
            " | Config=" + configuration["App:Name"] + "/" + configuration["App:Port"]);
        return 0;
    }

    public sealed class Settings
    {
        public string Name { get; set; } = "";
        public int Port { get; set; }
        public string[] Tags { get; set; } = Array.Empty<string>();
    }
}
