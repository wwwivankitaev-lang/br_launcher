# Bloodrusher Launcher

WPF desktop launcher prototype targeting .NET 8 for Windows 10/11.

## Build

Requirements: Windows 10/11 and .NET 8 SDK.

```powershell
dotnet restore .\src\BloodrusherLauncher\BloodrusherLauncher.csproj
dotnet build .\src\BloodrusherLauncher\BloodrusherLauncher.csproj -c Release
dotnet publish .\src\BloodrusherLauncher\BloodrusherLauncher.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .rtifacts\publish
```

## Project layout

- `MainWindow.*.cs` — partial code-behind separated by feature area.
- `InteractionEffects.cs` — single owner for card and button hover animations.
- `ResponsiveMetrics.cs` — responsive breakpoints and scale calculations.
- `GridLengthAnimation.cs` — details-panel animation.
- `Assets/References/` — approved visual references.

## Current prototype boundaries

The interface, navigation, responsive layout, carousel, details panel, modal dialogs, toast notifications and local UI preferences are prototype functionality. Real authentication, purchases, server telemetry, Minecraft process launch, update delivery, system tray integration and remote bug-report submission require backend/service integration and are not represented as working features yet.
