namespace YamlConverterApp.Commands;

/// <summary>A command that dispatches to named sub-commands and prints help for them.</summary>
public class CommandGroup(string name, string summary, IReadOnlyList<ICommand> subCommands) : ICommand
{
    public string Name { get; } = name;
    public string Summary { get; } = summary;

    /// <summary>Extra text (usually examples) appended to the help output.</summary>
    protected virtual string? HelpFooter => null;

    public async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            WriteHelp(output);
            return args.Length == 0 ? 1 : 0;
        }

        var sub = subCommands.FirstOrDefault(c => string.Equals(c.Name, args[0], StringComparison.OrdinalIgnoreCase));
        if (sub is null)
        {
            await error.WriteLineAsync($"Unknown command '{args[0]}'. Run '{Name} --help' for usage.");
            return 1;
        }

        return await sub.RunAsync(args[1..], output, error);
    }

    protected void WriteHelp(TextWriter output)
    {
        output.WriteLine(Summary);
        output.WriteLine();
        output.WriteLine($"Usage: {Name} <command> [options]");
        output.WriteLine();
        output.WriteLine("Commands:");
        foreach (var c in subCommands)
            output.WriteLine($"  {c.Name,-12}{c.Summary}");
        output.WriteLine();
        output.WriteLine($"Run '{Name} <command> --help' for details.");
        if (HelpFooter is { } footer)
        {
            output.WriteLine();
            output.WriteLine(footer);
        }
    }

    internal static bool IsHelp(string arg) => arg is "-h" or "--help" or "-?" or "help";
}
