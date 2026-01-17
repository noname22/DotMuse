using System.Text.Json;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Microsoft.Extensions.Logging;

namespace DotPilot.Debugger;

public sealed class DebugService : IDebugService, IDisposable
{
    private readonly IBreakpointService _breakpointService;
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

    public DebugService(IBreakpointService breakpointService, ILoggerFactory loggerFactory)
    {
        _breakpointService = breakpointService;
        _loggerFactory = loggerFactory;
        _logger = loggerFactory.CreateLogger<DebugService>();
    }

    public async Task StartDebuggingAsync(DebugConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (_state != DebugState.Idle)
        {
            throw new InvalidOperationException("Debug session already in progress");
        }

        SetState(DebugState.Starting);

        try
        {
            var debuggerPath = FindDebuggerPath();
            _dapClient = new DapClient(_loggerFactory.CreateLogger<DapClient>());
            _dapClient.EventReceived += OnDapEvent;

            await _dapClient.StartAsync(debuggerPath, cancellationToken);

            await _dapClient.LaunchAsync(
                configuration.Program,
                configuration.WorkingDirectory,
                configuration.Arguments,
                configuration.EnvironmentVariables,
                configuration.StopAtEntry,
                cancellationToken);

            await SetAllBreakpointsAsync(cancellationToken);
            await _dapClient.ConfigurationDoneAsync(cancellationToken);

            SetState(DebugState.Running);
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
                await _dapClient.DisconnectAsync(cancellationToken);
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
        if (_dapClient is null) return [];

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
        if (_dapClient is null) return [];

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
        if (_dapClient is null) return [];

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

        foreach (var group in breakpointsByFile)
        {
            var dapBreakpoints = group.Select(b => new DapBreakpoint(b.Line, b.Column, b.Condition));
            await _dapClient.SetBreakpointsAsync(group.Key, dapBreakpoints, cancellationToken);
        }
    }

    private void OnDapEvent(object? sender, DapEvent e)
    {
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

        _currentThreadId = threadId;
        SetState(DebugState.Paused);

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

    private static string FindDebuggerPath()
    {
        var toolsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools", "netcoredbg");
        var executableName = OperatingSystem.IsWindows() ? "netcoredbg.exe" : "netcoredbg";
        var debuggerPath = Path.Combine(toolsPath, executableName);

        if (File.Exists(debuggerPath))
        {
            return debuggerPath;
        }

        var envPath = Environment.GetEnvironmentVariable("PATH");
        if (envPath is not null)
        {
            foreach (var path in envPath.Split(Path.PathSeparator))
            {
                var fullPath = Path.Combine(path, executableName);
                if (File.Exists(fullPath))
                {
                    return fullPath;
                }
            }
        }

        throw new FileNotFoundException($"netcoredbg not found. Please install it or place it in {toolsPath}");
    }

    public void Dispose()
    {
        _dapClient?.Dispose();
    }
}
