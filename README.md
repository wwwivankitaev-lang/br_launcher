# Bloodrusher Launcher

WPF desktop launcher for Windows 10/11, targeting .NET 10 LTS.

## Build

Requirements: Windows 10/11 and the .NET 10 SDK.

    dotnet restore Bloodrusher.sln
    dotnet build Bloodrusher.sln -c Release -p:LauncherEdition=Developer
    dotnet build Bloodrusher.sln -c Release -p:LauncherEdition=Player

Publish a standalone Windows x64 build:

    dotnet publish src/BloodrusherLauncher/BloodrusherLauncher.csproj -c Release -r win-x64 --self-contained true -p:LauncherEdition=Player -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true

## Solution structure

- src/Bloodrusher.Core — domain models and rules. Must not depend on WPF or infrastructure.
- src/Bloodrusher.Application — use-case contracts, navigation lifecycle contracts and view-model base types.
- src/Bloodrusher.Infrastructure — file system, logging and external integrations.
- src/BloodrusherLauncher — WPF shell, themes and feature views.
- tests/BloodrusherLauncher.Core.Tests — executable checks for core behavior and WPF skin rendering.

## Architecture migration

The migration is incremental. The WPF shell now starts through .NET Generic Host and resolves the main window through Dependency Injection. Application paths and file logging are registered centrally.

Existing feature code-behind remains in place during this first foundation step. Features will move one at a time into independent views and view models; do not reintroduce cross-page references to WPF controls or move data rules into code-behind.

See docs/ARCHITECTURE.md for dependency rules and the migration sequence.
