namespace DotPilot.Core.Abstractions.Models;

public sealed record Breakpoint(
    int Id,
    string FilePath,
    int Line,
    int? Column = null,
    string? Condition = null,
    bool IsEnabled = true,
    bool IsVerified = false);

public sealed record StackFrame(
    int Id,
    string Name,
    string? FilePath,
    int? Line,
    int? Column,
    string? ModuleName);

public sealed record Variable(
    string Name,
    string Value,
    string Type,
    int VariablesReference,
    bool HasChildren);

public sealed record Thread(
    int Id,
    string Name,
    ThreadState State);

public enum ThreadState
{
    Running,
    Stopped,
    Exited
}

public sealed record DebugConfiguration(
    string Name,
    string Program,
    string WorkingDirectory,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> EnvironmentVariables,
    bool StopAtEntry = false);
