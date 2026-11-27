using YamlConverterApp.Models;

namespace YamlConverterApp.Commands;

/// <summary>Minimal parser: one positional argument plus named options that each take a value.</summary>
public sealed class CommandOptions
{
    public string? Input { get; private set; }
    public bool Help { get; private set; }
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    /// <param name="args">Raw arguments.</param>
    /// <param name="options">Map of every accepted spelling (e.g. "-o", "--output") to a canonical option name.</param>
    public static CommandOptions Parse(string[] args, IReadOnlyDictionary<string, string> options)
    {
        var result = new CommandOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (CommandGroup.IsHelp(arg)) { result.Help = true; continue; }

            if (arg.StartsWith('-') && arg.Length > 1)
            {
                var name = arg;
                string? inlineValue = null;
                var eq = arg.IndexOf('=');
                if (arg.StartsWith("--") && eq > 0) { name = arg[..eq]; inlineValue = arg[(eq + 1)..]; }

                if (!options.TryGetValue(name, out var canonical))
                    throw new ToolException($"Unknown option '{name}'.");

                var value = inlineValue ?? (i + 1 < args.Length ? args[++i] : null);
                if (string.IsNullOrWhiteSpace(value))
                    throw new ToolException($"Option '{name}' requires a value.");
                result._values[canonical] = value;
            }
            else if (result.Input is null)
            {
                result.Input = arg;
            }
            else
            {
                throw new ToolException($"Unexpected argument '{arg}'. Quote paths that contain spaces.");
            }
        }
        return result;
    }

    public string? Get(string canonicalName) => _values.GetValueOrDefault(canonicalName);
}
