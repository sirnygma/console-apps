using System.Globalization;
using System.Text.RegularExpressions;
using YamlConverterApp.Models;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace YamlConverterApp.Services.Yaml;

/// <summary>
/// Parses a single YAML document into a plain .NET tree:
/// <c>Dictionary&lt;string, object?&gt;</c> (mapping), <c>List&lt;object?&gt;</c> (sequence), and scalars of type
/// <c>null</c>, <c>bool</c>, <c>int</c>, <c>long</c>, <c>decimal</c>, <c>double</c>, <see cref="YamlTimestamp"/> or <c>string</c>.
/// Scalars follow the YAML 1.2 core schema; quoted/block scalars are always strings.
/// </summary>
public sealed partial class YamlParserService
{
    public object? Parse(string yaml)
    {
        YamlStream stream = new();
        try
        {
            stream.Load(new StringReader(yaml));
        }
        catch (YamlException ex)
        {
            throw new ToolException($"Invalid YAML at line {ex.Start.Line}, column {ex.Start.Column}: {ex.Message.Split('\n')[0]}", ex);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // e.g. duplicate mapping keys
            throw new ToolException($"Invalid YAML: {ex.Message}", ex);
        }

        if (stream.Documents.Count == 0)
            throw new ToolException("The YAML file is empty (no document found).");
        if (stream.Documents.Count > 1)
            throw new ToolException($"The YAML file contains {stream.Documents.Count} documents; only single-document files are supported.");

        var root = stream.Documents[0].RootNode;
        if (root is YamlScalarNode { Style: ScalarStyle.Plain, Value: null or "" or "~" })
            throw new ToolException("The YAML file is empty (the document has no content).");

        return Convert(root);
    }

    private static object? Convert(YamlNode node) => node switch
    {
        YamlMappingNode map => ConvertMapping(map),
        YamlSequenceNode seq => seq.Children.Select(Convert).ToList(),
        YamlScalarNode scalar => ConvertScalar(scalar),
        _ => throw new ToolException($"Unsupported YAML node type '{node.GetType().Name}'."),
    };

    private static Dictionary<string, object?> ConvertMapping(YamlMappingNode map)
    {
        var result = new Dictionary<string, object?>(map.Children.Count);
        foreach (var (key, value) in map.Children)
        {
            if (key is not YamlScalarNode k)
                throw new ToolException($"Invalid YAML at line {key.Start.Line}: complex (non-scalar) mapping keys are not supported.");
            result[k.Value ?? string.Empty] = Convert(value);
        }
        return result;
    }

    private static object? ConvertScalar(YamlScalarNode node)
    {
        var text = node.Value ?? string.Empty;
        if (node.Style != ScalarStyle.Plain || node.Tag == "tag:yaml.org,2002:str")
            return text;

        switch (text)
        {
            case "" or "~" or "null" or "Null" or "NULL": return null;
            case "true" or "True" or "TRUE": return true;
            case "false" or "False" or "FALSE": return false;
            case ".inf" or ".Inf" or ".INF" or "+.inf" or "+.Inf" or "+.INF": return double.PositiveInfinity;
            case "-.inf" or "-.Inf" or "-.INF": return double.NegativeInfinity;
            case ".nan" or ".NaN" or ".NAN": return double.NaN;
        }

        if (IntegerRegex().IsMatch(text))
        {
            // Leading zeros (e.g. zip codes, "007") are kept as strings rather than silently changed.
            var digits = text.TrimStart('-', '+');
            if (digits.Length > 1 && digits[0] == '0') return text;
            if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l))
                return l is >= int.MinValue and <= int.MaxValue ? (object)(int)l : l;
            return decimal.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var d) ? d : text;
        }

        if (text.StartsWith("0x") && long.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex))
            return hex <= int.MaxValue ? (object)(int)hex : hex;
        if (text.StartsWith("0o") && TryParseOctal(text[2..], out var oct))
            return oct <= int.MaxValue ? (object)(int)oct : oct;

        if (FloatRegex().IsMatch(text))
        {
            var isPlainDecimal = !text.Contains('e') && !text.Contains('E');
            if (isPlainDecimal && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dec))
                return dec;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dbl))
                return dbl;
        }

        if (TimestampRegex().IsMatch(text) && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
            return new YamlTimestamp(text);

        return text;
    }

    private static bool TryParseOctal(string s, out long value)
    {
        value = 0;
        if (s.Length is 0 or > 21) return false;
        foreach (var c in s)
        {
            if (c is < '0' or > '7') return false;
            value = value * 8 + (c - '0');
        }
        return true;
    }

    [GeneratedRegex(@"^[-+]?[0-9]+$")]
    private static partial Regex IntegerRegex();

    [GeneratedRegex(@"^[-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?$")]
    private static partial Regex FloatRegex();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}([Tt ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?([Zz]|[-+]\d{2}(:?\d{2})?)?)?$")]
    private static partial Regex TimestampRegex();
}
