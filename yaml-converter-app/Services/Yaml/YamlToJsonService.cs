using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using YamlConverterApp.Models;

namespace YamlConverterApp.Services.Yaml;

public sealed class YamlToJsonService(YamlParserService parser)
{
    public string Convert(string yaml)
    {
        var tree = parser.Parse(yaml);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            Write(writer, tree);
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Write(Utf8JsonWriter w, object? value)
    {
        switch (value)
        {
            case null: w.WriteNullValue(); break;
            case bool b: w.WriteBooleanValue(b); break;
            case int i: w.WriteNumberValue(i); break;
            case long l: w.WriteNumberValue(l); break;
            case decimal d: w.WriteNumberValue(d); break;
            case double d when double.IsFinite(d): w.WriteNumberValue(d); break;
            case double: throw new ToolException("The YAML contains .inf or .nan, which JSON cannot represent.");
            case YamlTimestamp t: w.WriteStringValue(t.Text); break;
            case string s: w.WriteStringValue(s); break;
            case Dictionary<string, object?> map:
                w.WriteStartObject();
                foreach (var (k, v) in map) { w.WritePropertyName(k); Write(w, v); }
                w.WriteEndObject();
                break;
            case List<object?> list:
                w.WriteStartArray();
                foreach (var item in list) Write(w, item);
                w.WriteEndArray();
                break;
            default: throw new ToolException($"Cannot convert value of type {value.GetType().Name} to JSON.");
        }
    }
}
