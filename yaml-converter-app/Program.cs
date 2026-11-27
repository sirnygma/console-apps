using YamlConverterApp.Commands;
using YamlConverterApp.Commands.Yaml;

// Register new utilities here.
var root = new CommandGroup(
    "yaml-converter-app",
    "A small collection of developer utilities.",
    [new YamlCommand()]);

return await root.RunAsync(args, Console.Out, Console.Error);
