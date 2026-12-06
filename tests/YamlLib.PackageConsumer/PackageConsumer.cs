using YamlLib;

namespace YamlLib.PackageConsumer;

[YamlSerializable(typeof(PackageModel))]
internal partial class PackageContext : YamlSerializerContext;

internal sealed class PackageModel
{
    public int Value
    {
        get; set;
    }
}

internal static class PackageConsumer
{
    public static string RoundTrip(PackageModel model)
    {
        YamlSerializerOptions options = new()
        {
            TypeInfoResolver = new PackageContext(),
            RequireGeneratedTypes = true,
        };
        YamlSerializer serializer = new(options);
        string yaml = serializer.Serialize(model);
        PackageModel? result = serializer.Deserialize<PackageModel>(yaml);
        return serializer.Serialize(result);
    }
}
