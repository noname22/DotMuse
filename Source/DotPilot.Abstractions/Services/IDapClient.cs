using System.Text.Json;

namespace DotPilot.Abstractions.Services;

/// <summary>
/// Interface for the Debug Adapter Protocol client.
/// </summary>
public interface IDapClient : IDisposable
{
    event EventHandler<DapEvent>? EventReceived;

    Task StartAsync(string debuggerPath, CancellationToken cancellationToken = default);
    Task StopAsync();

    Task<JsonElement> LaunchAsync(
        string program,
        string workingDirectory,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string> environment,
        bool stopAtEntry = false,
        CancellationToken cancellationToken = default);

    Task<JsonElement> SetBreakpointsAsync(
        string filePath,
        IEnumerable<DapBreakpoint> breakpoints,
        CancellationToken cancellationToken = default);

    Task ConfigurationDoneAsync(CancellationToken cancellationToken = default);

    Task ContinueAsync(int threadId, CancellationToken cancellationToken = default);
    Task PauseAsync(int threadId, CancellationToken cancellationToken = default);
    Task NextAsync(int threadId, CancellationToken cancellationToken = default);
    Task StepInAsync(int threadId, CancellationToken cancellationToken = default);
    Task StepOutAsync(int threadId, CancellationToken cancellationToken = default);

    Task<JsonElement> GetThreadsAsync(CancellationToken cancellationToken = default);
    Task<JsonElement> GetStackTraceAsync(int threadId, CancellationToken cancellationToken = default);
    Task<JsonElement> GetScopesAsync(int frameId, CancellationToken cancellationToken = default);
    Task<JsonElement> GetVariablesAsync(int variablesReference, CancellationToken cancellationToken = default);
    Task<JsonElement> EvaluateAsync(string expression, int frameId, string context = "watch", CancellationToken cancellationToken = default);

    Task DisconnectAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents a DAP event received from the debugger.
/// </summary>
public sealed record DapEvent(string Event, JsonElement Body);

/// <summary>
/// Represents a breakpoint for the DAP client.
/// </summary>
public sealed record DapBreakpoint(int Line, int? Column = null, string? Condition = null);

/// <summary>
/// Exception thrown when a DAP operation fails.
/// </summary>
public sealed class DapException : Exception
{
    public DapException() { }
    public DapException(string message) : base(message) { }
    public DapException(string message, Exception innerException) : base(message, innerException) { }
}
