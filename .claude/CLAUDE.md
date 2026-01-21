# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build Commands

```bash
# Build entire solution
dotnet build Source/DotPilot.slnx

# Build specific project
dotnet build Source/Presentation/DotPilot.App.Desktop/DotPilot.App.Desktop.csproj

# Run the application
dotnet run --project Source/Presentation/DotPilot.App.Desktop/DotPilot.App.Desktop.csproj
```

## Code Quality

- All warnings are treated as errors (`TreatWarningsAsErrors: true`)
- Code style is enforced in build (`EnforceCodeStyleInBuild: true`)
- Nullable reference types are enabled
- Target framework: .NET 10.0

## Architecture

DotPilot is a .NET IDE built on Avalonia and Roslyn, using layered architecture with MVVM:

```
Source/
├── Core/                          # Domain logic
│   ├── DotPilot.Core.Abstractions/  # Interfaces and models
│   └── DotPilot.Core/               # Core implementations
├── Infrastructure/                # Technical services
│   ├── DotPilot.Workspace/          # Solution/project management via Roslyn
│   ├── DotPilot.Build/              # MSBuild integration
│   ├── DotPilot.LanguageServices/   # Code analysis, completions, diagnostics
│   └── DotPilot.Debugger/           # Debugging capabilities
├── Editor/
│   └── DotPilot.Editor/             # AvaloniaEdit-based code editor
├── Presentation/                  # UI layer (Avalonia MVVM)
│   ├── DotPilot.App/                # App shell, DI configuration
│   ├── DotPilot.App.Desktop/        # Desktop entry point
│   ├── DotPilot.ViewModels/         # ViewModels
│   └── DotPilot.Views/              # XAML views
└── Resources/
    └── DotPilot.Resources/          # Shared resources, fonts
```

## Key Technologies

- **Avalonia 11.x** - Cross-platform XAML UI framework
- **Roslyn** - C# code analysis and compilation
- **CommunityToolkit.Mvvm** - MVVM utilities with source generators
- **Dock.Avalonia** - Window docking system
- **Material.Icons.Avalonia** - Icon library

## Entry Points

- **Desktop:** `Source/Presentation/DotPilot.App.Desktop/Program.cs`
- **DI Setup:** `DotPilot.App.Services.ServiceConfiguration`

## Examples and Reference Code
The ref/ directory contains code examples and reference code from other projects.
If there is a need to eg. clone a repository to study its code, it can be cloned there.
