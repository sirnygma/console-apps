namespace YamlConverterApp.Models;

/// <summary>An error with a message that is safe and useful to show directly to the user.</summary>
public sealed class ToolException(string message, Exception? inner = null) : Exception(message, inner);
