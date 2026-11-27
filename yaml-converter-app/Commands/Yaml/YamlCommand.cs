namespace YamlConverterApp.Commands.Yaml;

public sealed class YamlCommand() : CommandGroup(
    "yaml",
    "Convert YAML files to other formats.",
    [new YamlToJsonCommand(), new YamlToCSharpCommand()])
{
    protected override string? HelpFooter =>
        "Examples:\n" +
        "  yaml-converter-app yaml to-json input.yaml\n" +
        "  yaml-converter-app yaml to-json input.yaml -o output.json\n" +
        "  yaml-converter-app yaml to-csharp input.yaml --namespace MyApp.Models --class-name Configuration";
}
