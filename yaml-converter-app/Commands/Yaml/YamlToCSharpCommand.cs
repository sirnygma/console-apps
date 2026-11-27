using YamlConverterApp.Services.Yaml;

namespace YamlConverterApp.Commands.Yaml;

public sealed class YamlToCSharpCommand : FileConversionCommand
{
    private readonly YamlToCSharpService _service = new(new YamlParserService());

    public override string Name => "to-csharp";
    public override string Summary => "Generate C# classes from the structure of a YAML file.";
    protected override string Usage => "yaml-converter-app yaml to-csharp <input.yaml> [-o <output.cs>] [-n <namespace>] [-c <class-name>]";
    protected override string DefaultExtension => ".cs";
    protected override string OptionsHelp =>
        "  -o, --output <path>      Output file (default: input name with .cs extension)\n" +
        "  -n, --namespace <name>   Namespace for the generated classes (default: none)\n" +
        "  -c, --class-name <name>  Name of the root class (default: Root)";
    protected override string ExamplesHelp =>
        "  yaml-converter-app yaml to-csharp config.yaml\n" +
        "  yaml-converter-app yaml to-csharp config.yaml -o Models.cs -n MyApp.Models -c Configuration";
    protected override IReadOnlyDictionary<string, string> Options { get; } = new Dictionary<string, string>
    {
        ["-o"] = "output", ["--output"] = "output",
        ["-n"] = "namespace", ["--namespace"] = "namespace",
        ["-c"] = "class", ["--class-name"] = "class",
    };

    protected override string Convert(string inputText, CommandOptions options, TextWriter error)
    {
        var result = _service.Convert(inputText, options.Get("class") ?? "Root", options.Get("namespace"));
        foreach (var warning in result.Warnings)
            error.WriteLine($"Warning: {warning}");
        return result.Code;
    }
}
