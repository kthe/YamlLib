namespace YamlLib.SourceGeneration.NetStandardConsumer;

[YamlSerializable(typeof(StandardModel))]
public partial class StandardContext : YamlSerializerContext;

public class StandardModel
{
    public int Count
    {
        get; set;
    }
    public string? Name
    {
        get; set;
    }
    public List<StandardModel> Children { get; set; } = [];
    public Dictionary<string, int[]> Values { get; set; } = [];
}

public static class StandardConsumer
{
    public static YamlSerializer CreateSerializer()
    {
        return new YamlSerializer(new YamlSerializerOptions
        {
            TypeInfoResolver = new StandardContext(),
            RequireGeneratedTypes = true,
        });
    }

    public static string RoundTrip(string yaml, YamlSerializer serializer)
    {
        return serializer.Serialize(serializer.Deserialize<StandardModel>(yaml));
    }
}
