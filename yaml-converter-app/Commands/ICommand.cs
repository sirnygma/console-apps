namespace YamlConverterApp.Commands;

public interface ICommand
{
    string Name { get; }
    string Summary { get; }

    /// <summary>Runs the command and returns a process exit code (0 = success).</summary>
    Task<int> RunAsync(string[] args, TextWriter output, TextWriter error);
}
