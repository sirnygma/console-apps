using System.Text;
using System.Text.RegularExpressions;
using YamlConverterApp.Models;

namespace YamlConverterApp.Services.Yaml;

public sealed record CSharpGenerationResult(string Code, IReadOnlyList<string> Warnings);

/// <summary>
/// Generates C# classes from the shape of a YAML document.
/// Type inference is conservative: whenever values disagree (e.g. a string and a number under the same key) or
/// nothing can be learned (an empty list, only nulls) the property becomes <c>object?</c> and a warning is reported.
/// </summary>
public sealed partial class YamlToCSharpService(YamlParserService parser)
{
    public CSharpGenerationResult Convert(string yaml, string rootClassName = "Root", string? @namespace = null)
    {
        ValidateIdentifier(rootClassName, "class name");
        if (!string.IsNullOrWhiteSpace(@namespace))
            foreach (var part in @namespace.Split('.'))
                ValidateIdentifier(part, "namespace");

        var tree = parser.Parse(yaml);
        var shape = Shape.From(tree);
        var warnings = new List<string>();

        if (shape.Kind == Kind.List)
        {
            if (shape.Element is not { Kind: Kind.Object } item)
                throw new ToolException("The root is a sequence but its items are not all mappings; cannot generate a class.");
            warnings.Add("The root of the YAML is a sequence; the generated root class describes one item of that sequence.");
            shape = item;
        }
        else if (shape.Kind != Kind.Object)
        {
            throw new ToolException("The root of the YAML must be a mapping (or a sequence of mappings) to generate classes.");
        }

        var generator = new Generator(warnings);
        generator.AddRoot(shape, rootClassName);
        return new CSharpGenerationResult(generator.Render(string.IsNullOrWhiteSpace(@namespace) ? null : @namespace), warnings);
    }

    private static readonly HashSet<string> Keywords = new(
    [
        "abstract","as","base","bool","break","byte","case","catch","char","checked","class","const","continue","decimal",
        "default","delegate","do","double","else","enum","event","explicit","extern","false","finally","fixed","float","for",
        "foreach","goto","if","implicit","in","int","interface","internal","is","lock","long","namespace","new","null","object",
        "operator","out","override","params","private","protected","public","readonly","ref","return","sbyte","sealed","short",
        "sizeof","stackalloc","static","string","struct","switch","this","throw","true","try","typeof","uint","ulong","unchecked",
        "unsafe","ushort","using","virtual","void","volatile","while",
    ]);

    private static void ValidateIdentifier(string name, string what)
    {
        if (!IdentifierRegex().IsMatch(name) || Keywords.Contains(name))
            throw new ToolException($"'{name}' is not a valid C# {what}.");
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierRegex();

    // ---------- inferred shape ----------

    private enum Kind { Null, Bool, Int, Long, Decimal, Double, String, DateTime, Object, List, Mixed }

    private sealed class Shape
    {
        public Kind Kind;
        public bool Nullable;
        public int ObjectCount;                                              // Object: how many mappings were merged
        public Dictionary<string, (Shape Shape, int Count)> Props = new();   // Object: insertion-ordered in practice
        public Shape? Element;                                               // List: merged item shape (null = no items seen)

        public static Shape From(object? value) => value switch
        {
            null => new Shape { Kind = Kind.Null, Nullable = true },
            bool => new Shape { Kind = Kind.Bool },
            int => new Shape { Kind = Kind.Int },
            long => new Shape { Kind = Kind.Long },
            decimal => new Shape { Kind = Kind.Decimal },
            double => new Shape { Kind = Kind.Double },
            YamlTimestamp => new Shape { Kind = Kind.DateTime },
            string => new Shape { Kind = Kind.String },
            Dictionary<string, object?> map => FromMap(map),
            List<object?> list => new Shape
            {
                Kind = Kind.List,
                Element = list.Count == 0 ? null : list.Select(From).Aggregate(Merge),
            },
            _ => new Shape { Kind = Kind.Mixed },
        };

        private static Shape FromMap(Dictionary<string, object?> map)
        {
            var s = new Shape { Kind = Kind.Object, ObjectCount = 1 };
            foreach (var (k, v) in map) s.Props[k] = (From(v), 1);
            return s;
        }

        public static Shape Merge(Shape a, Shape b)
        {
            if (a.Kind == Kind.Null) return b.CloneNullable(true);
            if (b.Kind == Kind.Null) return a.CloneNullable(true);

            var nullable = a.Nullable || b.Nullable;
            if (a.Kind == b.Kind)
            {
                switch (a.Kind)
                {
                    case Kind.Object:
                        var merged = new Shape { Kind = Kind.Object, Nullable = nullable, ObjectCount = a.ObjectCount + b.ObjectCount };
                        foreach (var (k, (s, c)) in a.Props) merged.Props[k] = (s, c);
                        foreach (var (k, (s, c)) in b.Props)
                            merged.Props[k] = merged.Props.TryGetValue(k, out var existing)
                                ? (Merge(existing.Shape, s), existing.Count + c)
                                : (s, c);
                        return merged;
                    case Kind.List:
                        var element = a.Element is null ? b.Element : b.Element is null ? a.Element : Merge(a.Element, b.Element);
                        return new Shape { Kind = Kind.List, Nullable = nullable, Element = element };
                    default:
                        return new Shape { Kind = a.Kind, Nullable = nullable };
                }
            }

            var numeric = MergeNumeric(a.Kind, b.Kind);
            return new Shape { Kind = numeric ?? Kind.Mixed, Nullable = nullable };
        }

        private static Kind? MergeNumeric(Kind a, Kind b)
        {
            static bool IsNum(Kind k) => k is Kind.Int or Kind.Long or Kind.Decimal or Kind.Double;
            if (!IsNum(a) || !IsNum(b)) return null;
            if (a == Kind.Double || b == Kind.Double) return Kind.Double;
            if (a == Kind.Decimal || b == Kind.Decimal) return Kind.Decimal;
            return Kind.Long;
        }

        private Shape CloneNullable(bool nullable) => new()
        {
            Kind = Kind, Nullable = nullable || Nullable, ObjectCount = ObjectCount, Props = Props, Element = Element,
        };
    }

    // ---------- code generation ----------

    private sealed class ClassDef(string name)
    {
        public string Name = name;
        public string? Signature;      // null while reserved (root) or unfinished
        public List<string> Lines = [];
    }

    private sealed class Generator(List<string> warnings)
    {
        private readonly List<ClassDef> _classes = [];

        public void AddRoot(Shape shape, string name)
        {
            var def = new ClassDef(name);
            _classes.Add(def);
            Fill(def, shape, "$", fixedName: true);
        }

        public string Render(string? ns)
        {
            var body = new StringBuilder();
            var indent = ns is null ? "" : "    ";
            foreach (var (def, index) in _classes.Select((d, i) => (d, i)))
            {
                if (index > 0) body.AppendLine();
                body.AppendLine($"{indent}public class {def.Name}");
                body.AppendLine($"{indent}{{");
                foreach (var line in def.Lines) body.AppendLine(line.Length == 0 ? "" : $"{indent}    {line}");
                body.AppendLine($"{indent}}}");
            }

            var text = body.ToString();
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated> by yaml-converter-app. Review types marked 'object' manually. </auto-generated>");
            sb.AppendLine("#nullable enable");
            if (text.Contains("DateTime")) sb.AppendLine("using System;");
            if (text.Contains("List<")) sb.AppendLine("using System.Collections.Generic;");
            if (text.Contains("[JsonPropertyName")) sb.AppendLine("using System.Text.Json.Serialization;");
            sb.AppendLine();
            if (ns is not null)
            {
                sb.AppendLine($"namespace {ns}");
                sb.AppendLine("{");
            }
            sb.Append(text);
            if (ns is not null) sb.AppendLine("}");
            return sb.ToString();
        }

        private record Prop(string Key, string Name, string Type, bool Nullable, Kind Kind);

        /// <summary>Returns the C# type for a shape (may end in '?' for types that must always be nullable).</summary>
        private string TypeOf(Shape s, string hint, string path)
        {
            switch (s.Kind)
            {
                case Kind.Bool: return "bool";
                case Kind.Int: return "int";
                case Kind.Long: return "long";
                case Kind.Decimal: return "decimal";
                case Kind.Double: return "double";
                case Kind.String: return "string";
                case Kind.DateTime: return "DateTime";
                case Kind.Object: return NewClass(s, hint, path);
                case Kind.List:
                    if (s.Element is null)
                    {
                        warnings.Add($"{path}: empty sequence, item type unknown; using List<object>.");
                        return "List<object>";
                    }
                    var item = TypeOf(s.Element, Singular(hint), path + "[]");
                    if (s.Element.Nullable && !item.EndsWith('?')) item += "?";
                    return $"List<{item}>";
                case Kind.Null:
                    warnings.Add($"{path}: value is always null, type unknown; using object?.");
                    return "object?";
                default:
                    warnings.Add($"{path}: values have incompatible types; using object?.");
                    return "object?";
            }
        }

        private string NewClass(Shape obj, string hint, string path)
        {
            var def = new ClassDef(hint);
            Fill(def, obj, path, fixedName: false);
            return def.Name;
        }

        /// <summary>Builds the members of <paramref name="def"/>, picks a unique name, and registers it unless an identical class exists.</summary>
        private void Fill(ClassDef def, Shape obj, string path, bool fixedName)
        {
            var props = new List<Prop>();
            var used = new HashSet<string>();
            foreach (var (key, (shape, count)) in obj.Props)
            {
                var name = Unique(ToPascal(key), used);
                var type = TypeOf(shape, name, $"{path}.{key}");
                var nullable = shape.Nullable || count < obj.ObjectCount || type.EndsWith('?');
                props.Add(new Prop(key, name, type.TrimEnd('?'), nullable, shape.Kind));
            }

            if (fixedName)
            {
                def.Lines = BuildLines(props, def.Name);
                def.Signature = string.Join("\n", def.Lines);
                return;
            }

            var baseName = Reserved.Contains(def.Name) ? def.Name + "Model" : def.Name;
            for (var n = 1; ; n++)
            {
                var candidate = n == 1 ? baseName : baseName + n;
                var lines = BuildLines(props, candidate);
                var signature = string.Join("\n", lines);
                var existing = _classes.FirstOrDefault(c => c.Name == candidate);
                if (existing is null)
                {
                    def.Name = candidate; def.Lines = lines; def.Signature = signature;
                    _classes.Add(def);
                    return;
                }
                if (existing.Signature == signature) { def.Name = candidate; return; }   // identical class already generated
            }
        }

        private static List<string> BuildLines(List<Prop> props, string className)
        {
            var lines = new List<string>();
            foreach (var p in props)
            {
                var name = p.Name == className ? p.Name + "Value" : p.Name;   // members cannot share the enclosing type's name
                if (lines.Count > 0) lines.Add("");
                if (name != p.Key) lines.Add($"[JsonPropertyName(\"{Escape(p.Key)}\")]");
                var type = p.Nullable ? p.Type + "?" : p.Type;
                var init = p.Nullable ? "" : p.Kind switch
                {
                    Kind.String => " = string.Empty;",
                    Kind.List or Kind.Object => " = new();",
                    _ => "",
                };
                lines.Add($"public {type} {name} {{ get; set; }}{init}");
            }
            return lines;
        }

        private static readonly HashSet<string> Reserved = ["List", "DateTime", "String", "Object", "JsonPropertyName"];

        private static string Unique(string name, HashSet<string> used)
        {
            var candidate = name;
            for (var i = 2; !used.Add(candidate); i++) candidate = name + i;
            return candidate;
        }

        private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

        private static string Singular(string name) =>
            name.EndsWith("ies") && name.Length > 3 ? name[..^3] + "y"
            : name.EndsWith('s') && !name.EndsWith("ss") && name.Length > 1 ? name[..^1]
            : name;
    }

    /// <summary>Converts "first-name", "first_name", "first name" to "FirstName"; always yields a valid identifier.</summary>
    internal static string ToPascal(string key)
    {
        var sb = new StringBuilder();
        var upperNext = true;
        foreach (var c in key)
        {
            if (!char.IsLetterOrDigit(c)) { upperNext = true; continue; }
            sb.Append(upperNext ? char.ToUpperInvariant(c) : c);
            upperNext = false;
        }
        if (sb.Length == 0) return "Property";
        if (char.IsDigit(sb[0])) sb.Insert(0, '_');
        return sb.ToString();
    }
}
