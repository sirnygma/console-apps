using System.Text;
using YamlConverterApp.Models;

namespace YamlConverterApp.Commands;

/// <summary>Shared plumbing for commands of the form "&lt;name&gt; &lt;input-file&gt; [options]" that write one output file.</summary>
public abstract class FileConversionCommand : ICommand
{
    public abstract string Name { get; }
    public abstract string Summary { get; }

    protected abstract string Usage { get; }
    protected abstract string OptionsHelp { get; }
    protected abstract string ExamplesHelp { get; }
    protected abstract string DefaultExtension { get; }
    protected abstract IReadOnlyDictionary<string, string> Options { get; }

    /// <summary>Converts the input text into output text. Throw <see cref="ToolException"/> for user errors.</summary>
    protected abstract string Convert(string inputText, CommandOptions options, TextWriter error);

    public async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            var options = CommandOptions.Parse(args, Options);
            if (options.Help)
            {
                output.WriteLine($"{Summary}\n\nUsage: {Usage}\n\nOptions:\n{OptionsHelp}\n\nExamples:\n{ExamplesHelp}");
                return 0;
            }
            if (options.Input is null)
                throw new ToolException($"Missing input file. Usage: {Usage}");

            var inputPath = Path.GetFullPath(options.Input);
            var outputPath = options.Get("output") is { } o
                ? Path.GetFullPath(o)
                : Path.ChangeExtension(inputPath, DefaultExtension);

            var text = await ReadAsync(inputPath);
            var result = Convert(text, options, error);
            await WriteAsync(outputPath, result);

            await output.WriteLineAsync($"Wrote {outputPath}");
            return 0;
        }
        catch (ToolException ex)
        {
            await error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    }

    private static async Task<string> ReadAsync(string path)
    {
        if (!File.Exists(path))
            throw new ToolException($"Input file not found: {path}");
        try { return await File.ReadAllTextAsync(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot read '{path}': {ex.Message}", ex);
        }
    }

    private static async Task WriteAsync(string path, string content)
    {
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(path, content, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot write '{path}': {ex.Message}", ex);
        }
    }
}
