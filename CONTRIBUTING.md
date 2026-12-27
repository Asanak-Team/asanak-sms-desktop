# Contributing

Thank you for considering contributing to **Asanak SMS Panel**!

## Development Setup

1. Windows with **.NET Framework 4.6.2** (or newer).
2. Visual Studio 2019/2022 **or** the built-in MSBuild (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe`).
3. Clone the repository and build with:
   ```bat
   Build.bat
   ```

## Guidelines

- Keep the project **zero-dependency** (built-in .NET Framework 4.6.2 assemblies only) unless strictly necessary.
- Do **not** commit real phone numbers, credentials, API passwords, or `state.json`.
- Follow the existing C# coding style and RTL/Persian UI conventions.
- Before opening a Pull Request, verify that `Release|Any CPU` builds without errors.

## Submitting Changes

1. Fork the repository and create a branch from `main`.
2. Make your changes and test them thoroughly.
3. Open a Pull Request describing what changed and why.
