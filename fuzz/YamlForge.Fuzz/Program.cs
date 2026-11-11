using SharpFuzz;
using YamlForge;

Fuzzer.OutOfProcess.Run(stream =>
{
    using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
    var yaml = reader.ReadToEnd();
    if (yaml.Length > YamlParser.DefaultMaxInputLength)
    {
        return;
    }

    try
    {
        _ = YamlNode.Parse(yaml);
    }
    catch (YamlException)
    {
    }
});
