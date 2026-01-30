# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build Commands

```bash
# Build entire solution
dotnet build Source/DotPilot.slnx

# Build specific project
dotnet build Source/DotPilot.App/DotPilot.App.csproj

# Run the application
dotnet run --project Source/DotPilot.App/DotPilot.App.csproj

# Run all tests
dotnet test --solution Source/DotPilot.slnx

# Run a specific test project
dotnet test --project Source/Test/DotPilot.Services.Tests/DotPilot.Services.Tests.csproj

# Run tests in a specific class (TUnit uses --treenode-filter with path: /Assembly/Namespace/Class/Test)
dotnet test --project Source/Test/DotPilot.Services.Tests/DotPilot.Services.Tests.csproj -- --treenode-filter "/*/*/PreferencesServiceTests/*"

# Run a specific test by name
dotnet test --project Source/Test/DotPilot.Services.Tests/DotPilot.Services.Tests.csproj -- --treenode-filter "/*/*/*/Load_ReturnsSuccess*"

# List tests in a project
dotnet test --project Source/Test/DotPilot.Services.Tests/DotPilot.Services.Tests.csproj --list-tests
```

## Code Quality

- Code style is enforced in build (`EnforceCodeStyleInBuild: true`)
- Nullable reference types are enabled
- Target framework: .NET 10.0
- Never disable warnings (`#pragma warning disable`, `[SuppressMessage]`, etc.) without consulting the user first
- Use expression-bodied members (arrow notation) for single-line methods and properties, keeping them on one line unless very long

## Architecture

DotPilot is a .NET IDE built on Avalonia and Roslyn, using MVP+ (Model-View-Presenter Plus) architecture. See `ARCHITECTURE.md` for detailed patterns.

### Project Structure

Projects use namespace-based flat layout:

```
Source/
├── DotPilot.Abstractions/    # Interfaces and contracts
├── DotPilot.Models/          # Observable models
├── DotPilot.Services/        # Business logic services
├── DotPilot.Presenters/      # UI business logic
├── DotPilot.Views/           # XAML views
├── DotPilot.App/             # App shell, DI configuration, desktop entry point
├── DotPilot.Resources/       # Shared resources, fonts
└── Test/
    ├── DotPilot.Tests.Common/      # Shared test utilities
    ├── DotPilot.Services.Tests/    # Service layer tests
    ├── DotPilot.Presenters.Tests/  # Presenter tests
    └── DotPilot.Views.Tests/       # View tests
```

### MVP+ Pattern Summary

- **Models**: Observable data containers inheriting from `ObservableModel`. Pure data with no logic.
- **Views**: Responsible for *displaying* the model. Bind to models, expose events for user actions, expose methods for presenter commands. May handle trivial UI conveniences (e.g., clearing a filter field). **Views have no reference to presenters or services**—they only know about the model.
- **Presenters**: Handle business logic and coordination across systems. Own views, subscribe to view events, call view methods.
- **Services**: Business logic not tied to specific views.

**View vs Presenter boundary**: If an operation just changes how data is displayed or is a trivial UI convenience, it belongs in the view. If it does meaningful work or coordinates between multiple systems, it belongs in the presenter.

### Dependency Injection

All dependencies must be constructor-injected. Never inject `IServiceProvider` or use `GetService()`/`GetRequiredService()`. If a class creates another class that needs a dependency, inject it and pass it explicitly.

### Background Worker Pattern

UI code avoids `async/await` to prevent blocking. Instead, use request/event pattern:

1. Presenter calls `service.Request(...)` - returns immediately with `Guid`
2. Service processes on background thread
3. Service raises event (marshaled to UI thread)
4. Presenter handles event, ignores stale results by checking request ID

## Design Principles

The public API of a class should adhere to:

- **Information Hiding** — Hide internal design decisions so they can change without affecting external code.
- **Encapsulation** — Bundle data with the methods that operate on it, controlling access to both.
- **Minimal Interface Principle** — Expose only what consumers need, nothing more.

Tests are consumers of your code like any other—they should verify what a class does through its public API, not how it does it internally. When tests depend on implementation details, they break during refactoring even when behavior is unchanged, turning your test suite into an obstacle rather than a safety net. If something feels too complex to test through the public interface, that's usually a signal to extract it into its own class with its own API—not to expose internals for testing. The "unit" in unit test is a unit of behavior, not a class or method.

## Namespace Naming

- **Gerund for concern areas** (`Threading`, `Logging`, `Debugging`) — noun for focused components (`Workspace`)
- **Plural for collections of types** (`Views`, `Services`, `Collections`)
- **Don't match type names** — avoid `Foo.Widget` containing class `Widget`
- **Avoid generic names** — no `Utilities`, `Helpers`, `Common`

### Refactoring Namespaces (CLI)

```bash
# 1. Move files
mv Source/Old.Project/*.cs Source/New.Project/

# 2. Replace namespace in all .cs files
find Source -name "*.cs" -not -path "*/obj/*" \
  -exec sed -i 's/Old\.Namespace/New.Namespace/g' {} \;

# 3. Build, fix duplicate usings from compiler warnings
```

## Key Technologies

- **Avalonia 11.x** - Cross-platform XAML UI framework
- **Roslyn** - C# code analysis and compilation
- **CommunityToolkit.Mvvm** - MVVM utilities with source generators
- **Dock.Avalonia** - Window docking system
- **Material.Icons.Avalonia** - Icon library

## Entry Points

- **Desktop:** `Source/DotPilot.App/Program.cs`
- **DI Setup:** `DotPilot.App.Services.ServiceConfiguration`

## Testing

Tests use TUnit, Moq, and AwesomeAssertions. Follow AAA (Arrange-Act-Assert) structure with `// Arrange`, `// Act`, `// Assert` comments. The object under test is stored in `_sut`. Every test must assert against `_sut` behavior, not mock internals.

Avoid redundant tests — if test A passing guarantees test B would pass, don't write test B. Use parameterized tests (`[Arguments]`) for similar cases. Aim for maximum coverage with minimum tests while keeping each test focused. See `TESTS.md` for full conventions.

## Examples and Reference Code

The ref/ directory contains code examples and reference code from other projects.
If there is a need to eg. clone a repository to study its code, it can be cloned there.

## Git Workflow

- "Commit everything" means all outstanding changes including unstaged and untracked files
