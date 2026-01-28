using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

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
}

public enum DebugState
{
    Idle,
    Starting,
    Running,
    Paused,
    Stopping
}

public enum StopReason
{
    Step,
    Breakpoint,
    Exception,
    Pause,
    Entry
}

public enum OutputCategory
{
    Console,
    Stdout,
    Stderr,
    Telemetry
}
