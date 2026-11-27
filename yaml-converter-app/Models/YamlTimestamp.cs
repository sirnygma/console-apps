namespace YamlConverterApp.Models;

/// <summary>A plain (unquoted) YAML scalar that is safely recognisable as an ISO 8601 date or date-time.</summary>
public sealed record YamlTimestamp(string Text);
