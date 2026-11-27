using System.Text.Json;
using YamlConverterApp.Commands;
using YamlConverterApp.Commands.Yaml;
using YamlConverterApp.Models;
using YamlConverterApp.Services.Yaml;

namespace YamlConverterApp.Tests;

public class YamlConverterTests
{
    private static readonly YamlParserService Parser = new();
    private static readonly YamlToJsonService ToJson = new(Parser);
    private static readonly YamlToCSharpService ToCSharp = new(Parser);

    private static JsonElement Json(string yaml) => JsonDocument.Parse(ToJson.Convert(yaml)).RootElement;

    // ---- YAML -> JSON ----

    [Fact]
    public void Json_Simple()
    {
        var json = ToJson.Convert("name: Alice\nage: 30\n");
        Assert.Contains("\n  \"name\": \"Alice\"", json);   // indented
        var root = Json("name: Alice\nage: 30");
        Assert.Equal("Alice", root.GetProperty("name").GetString());
        Assert.Equal(30, root.GetProperty("age").GetInt32());
    }

    [Fact]
    public void Json_Nested()
    {
        var root = Json("a:\n  b:\n    c: deep\n");
        Assert.Equal("deep", root.GetProperty("a").GetProperty("b").GetProperty("c").GetString());
    }

    [Fact]
    public void Json_Arrays()
    {
        var root = Json("tags: [a, b]\nitems:\n  - id: 1\n  - id: 2\n");
        Assert.Equal(2, root.GetProperty("tags").GetArrayLength());
        Assert.Equal(2, root.GetProperty("items")[1].GetProperty("id").GetInt32());
    }

    [Fact]
    public void Json_PrimitiveTypes()
    {
        var root = Json("""
            s: hello
            quoted: "123"
            i: 42
            f: 1.5
            e: 1e3
            t: true
            n: null
            tilde: ~
            empty:
            zip: 01234
            date: 2024-01-31
            """);
        Assert.Equal("hello", root.GetProperty("s").GetString());
        Assert.Equal(JsonValueKind.String, root.GetProperty("quoted").ValueKind);
        Assert.Equal(42, root.GetProperty("i").GetInt32());
        Assert.Equal(1.5m, root.GetProperty("f").GetDecimal());
        Assert.Equal(1000d, root.GetProperty("e").GetDouble());
        Assert.True(root.GetProperty("t").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("n").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("tilde").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("empty").ValueKind);
        Assert.Equal("01234", root.GetProperty("zip").GetString());
        Assert.Equal("2024-01-31", root.GetProperty("date").GetString());
    }

    [Fact]
    public void Invalid_Yaml_Throws_ToolException_With_Line()
    {
        var ex = Assert.Throws<ToolException>(() => ToJson.Convert("a: [1, 2\nb: 3"));
        Assert.Contains("Invalid YAML", ex.Message);
    }

    [Fact]
    public void Duplicate_Keys_Throw_ToolException()
        => Assert.Throws<ToolException>(() => ToJson.Convert("a: 1\na: 2"));

    [Theory]
    [InlineData("")]
    [InlineData("   \n")]
    [InlineData("# only a comment\n")]
    public void Empty_Document_Throws(string yaml)
    {
        var ex = Assert.Throws<ToolException>(() => ToJson.Convert(yaml));
        Assert.Contains("empty", ex.Message);
    }

    [Fact]
    public void Multiple_Documents_Throw()
    {
        var ex = Assert.Throws<ToolException>(() => ToJson.Convert("a: 1\n---\nb: 2\n"));
        Assert.Contains("2 documents", ex.Message);
    }

    // ---- YAML -> C# ----

    [Fact]
    public void CSharp_NestedObjects_And_Types()
    {
        var code = ToCSharp.Convert("""
            name: x
            count: 3
            big: 5000000000
            price: 9.99
            ratio: 1e-3
            enabled: true
            created: 2024-05-01T10:00:00Z
            address:
              city: Madrid
            """, "Config", "My.Models").Code;

        Assert.Contains("namespace My.Models", code);
        Assert.Contains("public class Config", code);
        Assert.Contains("public string Name { get; set; } = string.Empty;", code);
        Assert.Contains("public int Count { get; set; }", code);
        Assert.Contains("public long Big { get; set; }", code);
        Assert.Contains("public decimal Price { get; set; }", code);
        Assert.Contains("public double Ratio { get; set; }", code);
        Assert.Contains("public bool Enabled { get; set; }", code);
        Assert.Contains("public DateTime Created { get; set; }", code);
        Assert.Contains("public Address Address { get; set; } = new();", code);
        Assert.Contains("public class Address", code);
    }

    [Fact]
    public void CSharp_Collections_Merge_And_Dedupe()
    {
        var result = ToCSharp.Convert("""
            tags: [a, b]
            numbers: [1, 2.5]
            items:
              - id: 1
                label: one
              - id: 2
            other:
              - id: 3
                label: three
            """);
        var code = result.Code;

        Assert.Contains("public List<string> Tags { get; set; } = new();", code);
        Assert.Contains("public List<decimal> Numbers", code);
        Assert.Contains("public List<Item> Items { get; set; } = new();", code);
        Assert.Contains("public string? Label { get; set; }", code);   // missing in one element -> nullable
        Assert.Equal(1, CountOf(code, "public class Item"));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void CSharp_Identical_Classes_Are_Reused()
    {
        var code = ToCSharp.Convert("a:\n  x: 1\nb:\n  x: 2\n").Code;
        Assert.Contains("public A A", code);
        Assert.Contains("public B B", code);
        // different class names (A, B) stay separate, but same-named identical ones are shared:
        var code2 = ToCSharp.Convert("list:\n  - p: {v: 1}\n  - p: {v: 2}\n").Code;
        Assert.Equal(1, CountOf(code2, "public class P"));
    }

    [Fact]
    public void CSharp_Names_With_Hyphens_Spaces_Underscores()
    {
        var code = ToCSharp.Convert("first-name: A\nlast_name: B\nzip code: C\n9lives: 1\n").Code;
        Assert.Contains("[JsonPropertyName(\"first-name\")]", code);
        Assert.Contains("public string FirstName", code);
        Assert.Contains("public string LastName", code);
        Assert.Contains("public string ZipCode", code);
        Assert.Contains("public int _9lives", code);
        Assert.Contains("using System.Text.Json.Serialization;", code);
    }

    [Fact]
    public void CSharp_Ambiguous_Types_Warn_And_Use_Object()
    {
        var result = ToCSharp.Convert("mixed: [1, hello]\nempty: []\nnothing: null\n");
        Assert.Contains("public List<object?> Mixed", result.Code);
        Assert.Contains("public List<object> Empty", result.Code);
        Assert.Contains("public object? Nothing", result.Code);
        Assert.Equal(3, result.Warnings.Count);
    }

    [Fact]
    public void CSharp_Nullable_Value_When_Null_Seen()
    {
        var code = ToCSharp.Convert("rows:\n  - n: 1\n  - n: null\n").Code;
        Assert.Contains("public int? N", code);
    }

    [Theory]
    [InlineData("scalar")]
    [InlineData("- 1\n- 2")]
    public void CSharp_Root_Must_Be_Mapping(string yaml)
        => Assert.Throws<ToolException>(() => ToCSharp.Convert(yaml));

    [Fact]
    public void CSharp_Invalid_ClassName_Or_Namespace()
    {
        Assert.Throws<ToolException>(() => ToCSharp.Convert("a: 1", "class"));
        Assert.Throws<ToolException>(() => ToCSharp.Convert("a: 1", "Ok", "Bad-Namespace"));
    }

    // ---- Commands / file handling ----

    [Fact]
    public async Task Command_Missing_File_Returns_Error()
    {
        var (code, _, err) = await Run("to-json", Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid() + ".yaml"));
        Assert.Equal(1, code);
        Assert.Contains("not found", err);
    }

    [Fact]
    public async Task Command_Writes_Default_And_Explicit_Output()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var input = Path.Combine(dir, "in.yaml");
            await File.WriteAllTextAsync(input, "a: 1\n");

            Assert.Equal(0, (await Run("to-json", input)).Code);
            Assert.True(File.Exists(Path.Combine(dir, "in.json")));

            Assert.Equal(0, (await Run("to-csharp", input, "-n", "N", "-c", "Cfg")).Code);
            var cs = await File.ReadAllTextAsync(Path.Combine(dir, "in.cs"));
            Assert.Contains("class Cfg", cs);

            var custom = Path.Combine(dir, "sub", "out.json");
            Assert.Equal(0, (await Run("to-json", input, "-o", custom)).Code);
            Assert.True(File.Exists(custom));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Command_Invalid_Yaml_And_Empty_File_Return_Error()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var bad = Path.Combine(dir, "bad.yaml");
            await File.WriteAllTextAsync(bad, "a: [1\n");
            var (c1, _, e1) = await Run("to-json", bad);
            Assert.Equal(1, c1);
            Assert.Contains("Invalid YAML", e1);
            Assert.False(File.Exists(Path.Combine(dir, "bad.json")));

            var empty = Path.Combine(dir, "empty.yaml");
            await File.WriteAllTextAsync(empty, "");
            Assert.Equal(1, (await Run("to-json", empty)).Code);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Help_Is_Available()
    {
        var root = new CommandGroup("app", "Tools", [new YamlCommand()]);
        var o = new StringWriter();
        Assert.Equal(0, await root.RunAsync(["--help"], o, new StringWriter()));
        Assert.Contains("yaml", o.ToString());

        o = new StringWriter();
        Assert.Equal(0, await root.RunAsync(["yaml", "--help"], o, new StringWriter()));
        Assert.Contains("to-csharp", o.ToString());

        o = new StringWriter();
        Assert.Equal(0, await root.RunAsync(["yaml", "to-csharp", "--help"], o, new StringWriter()));
        Assert.Contains("--class-name", o.ToString());
    }

    private static async Task<(int Code, string Out, string Err)> Run(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var code = await new YamlCommand().RunAsync(args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    private static int CountOf(string text, string needle)
    {
        int count = 0, i = 0;
        while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { count++; i += needle.Length; }
        return count;
    }
}
