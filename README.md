# console-apps

Small .NET console applications used to experiment with custom libraries.

This repository currently contains one app:

- `aes-app`: Interactive AES encryption/decryption console app (Windows only)

## aes-app

The `aes-app` project is a command-line utility that lets you:

1. Encrypt plain text to Base64
2. Decrypt Base64 text back to plain text
3. Save encrypted output to `encrypted_data.txt`

It uses an external library reference:

- `aes-app/library/CryptographyLibrary.dll`

## Requirements

- Windows OS (the app exits early on non-Windows systems)
- .NET SDK 8.0+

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

## Notes

- `CryptographyLibrary.dll` source code is not included in this repository.
- If the DLL is missing or invalid, the app may fail at runtime when calling `AesWrapper`.
- The app includes basic input validation and exception handling for encryption/decryption operations.
