# console-apps

Small .NET console applications used to experiment with custom libraries.

This repository currently contains:

- `aes-app`: Interactive AES encryption/decryption console app (Windows only)
- `yaml-converter-app`: Command-line developer toolbox, currently with YAML to JSON and YAML to C# converters ([docs](#yaml-converter-app))
- `yaml-converter-app.tests`: xunit tests for `yaml-converter-app`

## aes-app

The `aes-app` project is a command-line utility that lets you:

1. Encrypt plain text to Base64
2. Decrypt Base64 text back to plain text
3. Save encrypted output to `encrypted_data.txt`

It uses an external library reference:

- `aes-app/library/CryptographyLibrary.dll`

## Requirements

- `aes-app`: Windows OS (the app exits early on non-Windows systems), .NET SDK 8.0+
- `yaml-converter-app`: .NET SDK 10.0+ (any OS)

Check your SDK version:

```bash
dotnet --version
```

## Build

From repository root:

```bash
dotnet build aes-app/aes-app.csproj
```

Or build the solution:

```bash
dotnet build console-apps.sln
```

## Run

From repository root:

```bash
dotnet run --project aes-app/aes-app.csproj
```

You will see a menu:

```text
1. Encrypt Data
2. Decrypt Data
3. Exit
```

### Encrypt flow

- Select option `1`
- Enter text to encrypt
- App prints encrypted Base64 output
- App writes the same value to `aes-app/encrypted_data.txt` (relative to the app working directory)

### Decrypt flow

- Select option `2`
- Paste Base64 encrypted text
- App prints the decrypted plain text

## Example encrypted output

Current sample stored in `aes-app/encrypted_data.txt`:

```text
ZTIOJeDwUykBbN5ZUKsPgA==
```

## Project structure

```text
console-apps/
	console-apps.sln
	README.md
	aes-app/
		aes-app.csproj
		program.cs
		encrypted_data.txt
		library/
			cryptographylibrary.dll
```

## aes-app notes

- `CryptographyLibrary.dll` source code is not included in this repository.
- If the DLL is missing or invalid, the app may fail at runtime when calling `AesWrapper`.
- The app includes basic input validation and exception handling for encryption/decryption operations.

## yaml-converter-app

A small command-line toolbox. The first utility is a YAML converter.

### Build, test, run

```bash
dotnet build console-apps.sln
dotnet test yaml-converter-app.tests
dotnet run --project yaml-converter-app -- <arguments>
```

The examples below use `yaml-converter-app` as the command name. It is **not** on your PATH after a plain build, so use one of:

```bash
# 1. Run from source (from the repo root)
dotnet run --project yaml-converter-app -- yaml to-json input.yaml

# 2. Run the built executable directly (from yaml-converter-app/)
.\bin\Debug\net10.0\yaml-converter-app.exe yaml to-json input.yaml

# 3. Install it as a global .NET tool, then use `yaml-converter-app` anywhere
dotnet pack yaml-converter-app -o nupkg
dotnet tool install --global --add-source nupkg yaml-converter-app
#   after changes: dotnet tool update --global --add-source nupkg yaml-converter-app
#   remove:        dotnet tool uninstall --global yaml-converter-app
```

### Commands

```bash
yaml-converter-app --help
yaml-converter-app yaml --help

yaml-converter-app yaml to-json input.yaml
yaml-converter-app yaml to-json input.yaml -o output.json

yaml-converter-app yaml to-csharp input.yaml
yaml-converter-app yaml to-csharp input.yaml -o Models.cs
yaml-converter-app yaml to-csharp input.yaml --namespace MyApp.Models --class-name Configuration
```

| Command | Argument / option | Description |
| --- | --- | --- |
| `yaml to-json` | `<input.yaml>` | YAML file to convert |
| | `-o`, `--output <path>` | Output file (default: input path with `.json`) |
| `yaml to-csharp` | `<input.yaml>` | YAML file to analyse |
| | `-o`, `--output <path>` | Output file (default: input path with `.cs`) |
| | `-n`, `--namespace <name>` | Namespace of the generated classes (default: none) |
| | `-c`, `--class-name <name>` | Root class name (default: `Root`) |

Exit code is `0` on success and `1` on any error (message on stderr).

### Behaviour and limitations

- Only single-document YAML is supported; empty files and multi-document files produce an error.
- Scalars follow the YAML 1.2 core schema: `true/false`, `null/~/empty`, integers, floats, hex (`0x`) and octal (`0o`).
  Quoted scalars are always strings. Numbers with leading zeros (e.g. `01234`) stay strings so no data is altered.
  `yes/no/on/off` are strings. Merge keys (`<<`) are not expanded. `.inf`/`.nan` cannot be written to JSON (error).
- Dates (`2024-01-31`, `2024-01-31T10:00:00Z`) are written to JSON as strings and become `DateTime` in C# only when unquoted and ISO 8601.
- C# type inference: `int`, `long`, `decimal` (plain decimals), `double` (exponent form or mixed with other numbers),
  `bool`, `string`, `DateTime`, `List<T>`, nested classes. Values that were null or missing in some items become nullable.
  Items of a list are merged into one class.
- When types cannot be inferred (conflicting types such as a string and a number, an empty list, only `null`s)
  the property is `object?` / `List<object>` and a warning is printed. Review those by hand.
- Classes with identical members and the same name are emitted once; name clashes with different members get a numeric suffix.
- Property names are PascalCased; a `[JsonPropertyName("original-key")]` attribute (System.Text.Json) is added whenever the C# name differs from the YAML key.
- The root must be a mapping, or a sequence of mappings (the root class then describes one item).

### Adding a new utility

1. Create `Services/<Tool>/...` with the conversion logic as plain classes (text in, text out), so they are reusable and easy to test.
2. Create `Commands/<Tool>/<Tool>Command.cs` deriving from `CommandGroup`, listing its sub-commands.
   Sub-commands that read one input file and write one output file can derive from `FileConversionCommand`
   (it handles path validation, default output paths, async I/O and error reporting); otherwise implement `ICommand`.
3. Register the group in the `CommandGroup` list in `yaml-converter-app/Program.cs`.
4. Add tests in `yaml-converter-app.tests`.
