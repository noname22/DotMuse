using System.Text.Json;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.Debugger;

public sealed class DebugService : IDebugService, IDisposable
{
    private readonly IBreakpointService _breakpointService;
    private readonly IToolDownloadService _toolDownloadService;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<DebugService> _logger;
    private DapClient? _dapClient;
    private DebugState _state = DebugState.Idle;
    private int? _currentThreadId;

    public DebugState State => _state;
    public int? CurrentThreadId => _currentThreadId;

    public event EventHandler<DebugStateChangedEventArgs>? StateChanged;
    public event EventHandler<DebugStoppedEventArgs>? Stopped;
    public event EventHandler<DebugOutputEventArgs>? Output;

    public DebugService(IBreakpointService breakpointService, IToolDownloadService toolDownloadService, ILoggerFactory loggerFactory)
    {
        _breakpointService = breakpointService;
        _toolDownloadService = toolDownloadService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<DebugService>();
    }

    public async Task StartDebuggingAsync(DebugConfiguration configuration, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("StartDebuggingAsync called, current state: {State}", _state);

        if (_state != DebugState.Idle)
        {
            throw new InvalidOperationException("Debug session already in progress");
        }

        SetState(DebugState.Starting);

        try
        {
            _logger.LogInformation("Ensuring debugger tool is available...");
            var debuggerPath = await _toolDownloadService.EnsureToolAvailableAsync("netcoredbg", cancellationToken);
            _logger.LogInformation("Debugger path: {Path}", debuggerPath);

            _dapClient = new DapClient(_loggerFactory.CreateLogger<DapClient>());
            _dapClient.EventReceived += OnDapEvent;

            _logger.LogInformation("Starting DAP client...");
            await _dapClient.StartAsync(debuggerPath, cancellationToken);

            _logger.LogInformation("Launching program: {Program}", configuration.Program);
            await _dapClient.LaunchAsync(
                configuration.Program,
                configuration.WorkingDirectory,
                configuration.Arguments,
                configuration.EnvironmentVariables,
                configuration.StopAtEntry,
                cancellationToken);
            _logger.LogInformation("Launch complete, state: {State}", _state);

            _logger.LogInformation("Setting breakpoints...");
            await SetAllBreakpointsAsync(cancellationToken);
            _logger.LogInformation("Breakpoints set, state: {State}", _state);

            _logger.LogInformation("Sending ConfigurationDone...");
            await _dapClient.ConfigurationDoneAsync(cancellationToken);
            _logger.LogInformation("ConfigurationDone complete, state: {State}", _state);

            // Only set Running if we haven't already received a stopped event
            // (e.g., breakpoint on first line hit before ConfigurationDone returns)
            if (_state == DebugState.Starting)
            {
                _logger.LogInformation("Setting state to Running");
                SetState(DebugState.Running);
            }
            else
            {
                _logger.LogInformation("State already changed to {State}, not setting Running", _state);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start debugging");
            await StopDebuggingAsync(cancellationToken);
            throw;
        }
    }

    public async Task StopDebuggingAsync(CancellationToken cancellationToken = default)
    {
        if (_state == DebugState.Idle) return;

        SetState(DebugState.Stopping);

        try
        {
            if (_dapClient is not null)
            {
                try
                {
                    await _dapClient.DisconnectAsync(cancellationToken);
                }
                catch (IOException)
                {
                    // Expected when debugger process already terminated
                }

                await _dapClient.StopAsync();
                _dapClient.Dispose();
                _dapClient = null;
            }
        }
        finally
        {
            _currentThreadId = null;
            SetState(DebugState.Idle);
        }
    }

    public async Task PauseAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Running) return;

        var threads = await GetThreadsAsync(cancellationToken);
        if (threads.Count > 0)
        {
            await _dapClient.PauseAsync(threads[0].Id, cancellationToken);
        }
    }

    public async Task ContinueAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused || _currentThreadId is null) return;

        await _dapClient.ContinueAsync(_currentThreadId.Value, cancellationToken);
        SetState(DebugState.Running);
    }

    public async Task StepOverAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused || _currentThreadId is null) return;

        await _dapClient.NextAsync(_currentThreadId.Value, cancellationToken);
        SetState(DebugState.Running);
    }

    public async Task StepIntoAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused || _currentThreadId is null) return;

        await _dapClient.StepInAsync(_currentThreadId.Value, cancellationToken);
        SetState(DebugState.Running);
    }

    public async Task StepOutAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused || _currentThreadId is null) return;

        await _dapClient.StepOutAsync(_currentThreadId.Value, cancellationToken);
        SetState(DebugState.Running);
    }

    public async Task<IReadOnlyList<Core.Abstractions.Models.Thread>> GetThreadsAsync(CancellationToken cancellationToken = default)
    {
        if (_dapClient is null) return [];

        var response = await _dapClient.GetThreadsAsync(cancellationToken);
        if (!response.TryGetProperty("threads", out var threadsElement)) return [];

        return threadsElement.EnumerateArray()
            .Select(t => new Core.Abstractions.Models.Thread(
                t.GetProperty("id").GetInt32(),
                t.GetProperty("name").GetString() ?? "Unknown",
                _state == DebugState.Paused ? Core.Abstractions.Models.ThreadState.Stopped : Core.Abstractions.Models.ThreadState.Running))
            .ToList();
    }

    public async Task<IReadOnlyList<StackFrame>> GetStackFramesAsync(int threadId, CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused) return [];

        var response = await _dapClient.GetStackTraceAsync(threadId, cancellationToken);
        if (!response.TryGetProperty("stackFrames", out var framesElement)) return [];

        return framesElement.EnumerateArray()
            .Select(f =>
            {
                string? filePath = null;
                if (f.TryGetProperty("source", out var source) && source.TryGetProperty("path", out var path))
                {
                    filePath = path.GetString();
                }

                return new StackFrame(
                    f.GetProperty("id").GetInt32(),
                    f.GetProperty("name").GetString() ?? "Unknown",
                    filePath,
                    f.TryGetProperty("line", out var line) ? line.GetInt32() : null,
                    f.TryGetProperty("column", out var col) ? col.GetInt32() : null,
                    f.TryGetProperty("moduleId", out var moduleId) ? moduleId.GetString() : null);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<Variable>> GetVariablesAsync(int variablesReference, CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused) return [];

        var response = await _dapClient.GetVariablesAsync(variablesReference, cancellationToken);
        if (!response.TryGetProperty("variables", out var variablesElement)) return [];

        return variablesElement.EnumerateArray()
            .Select(v => new Variable(
                v.GetProperty("name").GetString() ?? "Unknown",
                v.GetProperty("value").GetString() ?? "",
                v.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "",
                v.TryGetProperty("variablesReference", out var varRef) ? varRef.GetInt32() : 0,
                v.TryGetProperty("variablesReference", out var vr) && vr.GetInt32() > 0))
            .ToList();
    }

    public async Task<IReadOnlyList<Variable>> GetScopesAsync(int frameId, CancellationToken cancellationToken = default)
    {
        if (_dapClient is null || _state != DebugState.Paused) return [];

        var response = await _dapClient.GetScopesAsync(frameId, cancellationToken);
        if (!response.TryGetProperty("scopes", out var scopesElement)) return [];

        return scopesElement.EnumerateArray()
            .Select(s => new Variable(
                s.GetProperty("name").GetString() ?? "Unknown",
                "",
                "scope",
                s.GetProperty("variablesReference").GetInt32(),
                true))
            .ToList();
    }

    public async Task<string?> EvaluateExpressionAsync(string expression, int frameId, CancellationToken cancellationToken = default)
    {
        if (_dapClient is null) return null;

        try
        {
            var response = await _dapClient.EvaluateAsync(expression, frameId, "watch", cancellationToken);
            return response.TryGetProperty("result", out var result) ? result.GetString() : null;
        }
        catch (DapException ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    private async Task SetAllBreakpointsAsync(CancellationToken cancellationToken)
    {
        if (_dapClient is null) return;

        var breakpointsByFile = _breakpointService.Breakpoints
            .Where(b => b.IsEnabled)
            .GroupBy(b => b.FilePath);

        _logger.LogInformation("Setting {Count} breakpoint groups", breakpointsByFile.Count());

        foreach (var group in breakpointsByFile)
        {
            var dapBreakpoints = group.Select(b => new DapBreakpoint(b.Line, b.Column, b.Condition)).ToList();
            _logger.LogInformation("Setting {Count} breakpoints in {File}: lines {Lines}",
                dapBreakpoints.Count, group.Key, string.Join(", ", dapBreakpoints.Select(b => b.Line)));
            await _dapClient.SetBreakpointsAsync(group.Key, dapBreakpoints, cancellationToken);
        }
    }

    private void OnDapEvent(object? sender, DapEvent e)
    {
        _logger.LogInformation("DAP event received: {Event}, current state: {State}", e.Event, _state);

        switch (e.Event)
        {
            case "stopped":
                HandleStoppedEvent(e.Body);
                break;
            case "continued":
                SetState(DebugState.Running);
                break;
            case "terminated":
            case "exited":
                _logger.LogInformation("Program terminated/exited");
                _ = StopDebuggingAsync();
                break;
            case "output":
                HandleOutputEvent(e.Body);
                break;
        }
    }

    private void HandleStoppedEvent(JsonElement body)
    {
        var reason = body.TryGetProperty("reason", out var r) ? r.GetString() : "unknown";
        var threadId = body.TryGetProperty("threadId", out var t) ? t.GetInt32() : 0;
        var description = body.TryGetProperty("description", out var d) ? d.GetString() : null;

        _logger.LogInformation("Stopped event: reason={Reason}, threadId={ThreadId}, description={Description}", reason, threadId, description);

        _currentThreadId = threadId;
        SetState(DebugState.Paused);
        _logger.LogInformation("State set to Paused, firing Stopped event");

        var stopReason = reason switch
        {
            "step" => StopReason.Step,
            "breakpoint" => StopReason.Breakpoint,
            "exception" => StopReason.Exception,
            "pause" => StopReason.Pause,
            "entry" => StopReason.Entry,
            _ => StopReason.Step
        };

        Stopped?.Invoke(this, new DebugStoppedEventArgs(stopReason, threadId, description));
    }

    private void HandleOutputEvent(JsonElement body)
    {
        var output = body.TryGetProperty("output", out var o) ? o.GetString() : null;
        if (output is null) return;

        var categoryStr = body.TryGetProperty("category", out var c) ? c.GetString() : "console";
        var category = categoryStr switch
        {
            "stdout" => OutputCategory.Stdout,
            "stderr" => OutputCategory.Stderr,
            "telemetry" => OutputCategory.Telemetry,
            _ => OutputCategory.Console
        };

        Output?.Invoke(this, new DebugOutputEventArgs(output, category));
    }

    private void SetState(DebugState newState)
    {
        var oldState = _state;
        _state = newState;
        StateChanged?.Invoke(this, new DebugStateChangedEventArgs(oldState, newState));
    }

    public void Dispose()
    {
        _dapClient?.Dispose();
    }
}
