using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IDebugService
{
    DebugState State { get; }
    int? CurrentThreadId { get; }

    Task StartDebuggingAsync(DebugConfiguration configuration, CancellationToken cancellationToken = default);
    Task StopDebuggingAsync(CancellationToken cancellationToken = default);
    Task PauseAsync(CancellationToken cancellationToken = default);
    Task ContinueAsync(CancellationToken cancellationToken = default);
    Task StepOverAsync(CancellationToken cancellationToken = default);
    Task StepIntoAsync(CancellationToken cancellationToken = default);
    Task StepOutAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Models.Thread>> GetThreadsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<StackFrame>> GetStackFramesAsync(int threadId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Variable>> GetVariablesAsync(int variablesReference, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Variable>> GetScopesAsync(int frameId, CancellationToken cancellationToken = default);

    Task<string?> EvaluateExpressionAsync(string expression, int frameId, CancellationToken cancellationToken = default);

    event EventHandler<DebugStateChangedEventArgs>? StateChanged;
    event EventHandler<DebugStoppedEventArgs>? Stopped;
    event EventHandler<DebugOutputEventArgs>? Output;
}

public enum DebugState
{
    Idle,
    Starting,
    Running,
    Paused,
    Stopping
}

public sealed class DebugStateChangedEventArgs(DebugState oldState, DebugState newState) : EventArgs
{
    public DebugState OldState { get; } = oldState;
    public DebugState NewState { get; } = newState;
}

public sealed class DebugStoppedEventArgs(StopReason reason, int threadId, string? description = null) : EventArgs
{
    public StopReason Reason { get; } = reason;
    public int ThreadId { get; } = threadId;
    public string? Description { get; } = description;
}

public enum StopReason
{
    Step,
    Breakpoint,
    Exception,
    Pause,
    Entry
}

public sealed class DebugOutputEventArgs(string output, OutputCategory category = OutputCategory.Console) : EventArgs
{
    public string Output { get; } = output;
    public OutputCategory Category { get; } = category;
}

public enum OutputCategory
{
    Console,
    Stdout,
    Stderr,
    Telemetry
}
