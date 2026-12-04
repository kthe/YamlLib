using YamlLib;

const string input = """
    name: Orders API
    port: 8080
    """;

var serializer = new YamlSerializer();
var settings = serializer.Deserialize<ServiceSettings>(input)
    ?? throw new InvalidOperationException("The YAML document has no service settings.");
Console.WriteLine($"Read {settings.Name} on port {settings.Port}.");

settings.Port = 9090;
var yaml = serializer.Serialize(settings);
Console.WriteLine("Serialized settings:");
Console.WriteLine(yaml.TrimEnd());

var document = YamlNode.Parse(yaml) as YamlMapping
    ?? throw new InvalidOperationException("The YAML document must be a mapping.");
document.Add("status", new YamlScalar("ready"));
Console.WriteLine("Edited document:");
Console.Write(document.ToYaml());

public sealed class ServiceSettings
{
    public string Name { get; set; } = "";
    public int Port { get; set; }
}
