using YamlConverterApp.Services.Yaml;

namespace YamlConverterApp.Commands.Yaml;

public sealed class YamlToJsonCommand : FileConversionCommand
{
    private readonly YamlToJsonService _service = new(new YamlParserService());

    public override string Name => "to-json";
    public override string Summary => "Convert a YAML file to indented JSON.";
    protected override string Usage => "yaml-converter-app yaml to-json <input.yaml> [-o <output.json>]";
    protected override string DefaultExtension => ".json";
    protected override string OptionsHelp => "  -o, --output <path>   Output file (default: input name with .json extension)";
    protected override string ExamplesHelp => "  yaml-converter-app yaml to-json config.yaml\n  yaml-converter-app yaml to-json config.yaml -o out/config.json";
    protected override IReadOnlyDictionary<string, string> Options { get; } =
        new Dictionary<string, string> { ["-o"] = "output", ["--output"] = "output" };

    protected override string Convert(string inputText, CommandOptions options, TextWriter error)
        => _service.Convert(inputText);
}
