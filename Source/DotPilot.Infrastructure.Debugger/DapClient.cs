using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace DotPilot.Infrastructure.Debugger;

public sealed class DapClient : IDisposable
{
    private readonly ILogger<DapClient> _logger;
    private Process? _debuggerProcess;
    private StreamWriter? _writer;
    private StreamReader? _reader;
    private int _sequenceNumber;
    private readonly Dictionary<int, TaskCompletionSource<JsonElement>> _pendingRequests = [];
    private readonly object _lock = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private CancellationTokenSource? _readCts;
    private Task? _readTask;

    public event EventHandler<DapEvent>? EventReceived;

    public DapClient(ILogger<DapClient> logger)
    {
        _logger = logger;
    }

    public async Task StartAsync(string debuggerPath, CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = debuggerPath,
            Arguments = "--interpreter=vscode",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        _debuggerProcess = new Process { StartInfo = startInfo };
        _debuggerProcess.Start();

        _writer = _debuggerProcess.StandardInput;
        _reader = _debuggerProcess.StandardOutput;

        _readCts = new CancellationTokenSource();
        _readTask = ReadMessagesAsync(_readCts.Token);

        await InitializeAsync(cancellationToken);
    }

    public async Task StopAsync()
    {
        if (_readCts is not null)
            await _readCts.CancelAsync();

        if (_readTask is not null)
        {
            try
            {
                await _readTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        _debuggerProcess?.Kill();
        _debuggerProcess?.Dispose();
        _debuggerProcess = null;
    }

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await SendRequestAsync("initialize", new
        {
            clientID = "dotpilot",
            clientName = "DotPilot",
            adapterID = "netcoredbg",
            locale = "en-US",
            linesStartAt1 = true,
            columnsStartAt1 = true,
            pathFormat = "path",
            supportsVariableType = true,
            supportsVariablePaging = false,
            supportsRunInTerminalRequest = false
        }, cancellationToken);

        _logger.LogInformation("DAP initialized");
    }

    public async Task<JsonElement> LaunchAsync(
        string program,
        string workingDirectory,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string> environment,
        bool stopAtEntry = false,
        CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("launch", new
        {
            program,
            cwd = workingDirectory,
            args = arguments.ToArray(),
            env = environment,
            stopAtEntry,
            console = "internalConsole"
        }, cancellationToken);
    }

    public async Task<JsonElement> SetBreakpointsAsync(
        string filePath,
        IEnumerable<DapBreakpoint> breakpoints,
        CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("setBreakpoints", new
        {
            source = new { path = filePath },
            breakpoints = breakpoints.Select(b => new
            {
                line = b.Line,
                column = b.Column,
                condition = b.Condition
            }).ToArray()
        }, cancellationToken);
    }

    public async Task ConfigurationDoneAsync(CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("configurationDone", new { }, cancellationToken);
    }

    public async Task ContinueAsync(int threadId, CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("continue", new { threadId }, cancellationToken);
    }

    public async Task PauseAsync(int threadId, CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("pause", new { threadId }, cancellationToken);
    }

    public async Task NextAsync(int threadId, CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("next", new { threadId }, cancellationToken);
    }

    public async Task StepInAsync(int threadId, CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("stepIn", new { threadId }, cancellationToken);
    }

    public async Task StepOutAsync(int threadId, CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("stepOut", new { threadId }, cancellationToken);
    }

    public async Task<JsonElement> GetThreadsAsync(CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("threads", new { }, cancellationToken);
    }

    public async Task<JsonElement> GetStackTraceAsync(int threadId, CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("stackTrace", new { threadId }, cancellationToken);
    }

    public async Task<JsonElement> GetScopesAsync(int frameId, CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("scopes", new { frameId }, cancellationToken);
    }

    public async Task<JsonElement> GetVariablesAsync(int variablesReference, CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("variables", new { variablesReference }, cancellationToken);
    }

    public async Task<JsonElement> EvaluateAsync(
        string expression,
        int frameId,
        string context = "watch",
        CancellationToken cancellationToken = default)
    {
        return await SendRequestAsync("evaluate", new
        {
            expression,
            frameId,
            context
        }, cancellationToken);
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await SendRequestAsync("disconnect", new { terminateDebuggee = true }, cancellationToken);
    }

    private async Task<JsonElement> SendRequestAsync(string command, object arguments, CancellationToken cancellationToken)
    {
        var seq = Interlocked.Increment(ref _sequenceNumber);

        var message = new
        {
            seq,
            type = "request",
            command,
            arguments
        };

        var tcs = new TaskCompletionSource<JsonElement>();

        lock (_lock)
        {
            _pendingRequests[seq] = tcs;
        }

        var json = JsonSerializer.Serialize(message, JsonOptions.Default);
        var header = $"Content-Length: {Encoding.UTF8.GetByteCount(json)}\r\n\r\n";

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await _writer!.WriteAsync(header);
            await _writer.WriteAsync(json);
            await _writer.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(30));

        using var registration = cts.Token.Register(() => tcs.TrySetCanceled());

        return await tcs.Task;
    }

    private async Task ReadMessagesAsync(CancellationToken cancellationToken)
    {
        var headerBuffer = new StringBuilder();

        try
        {
            while (!cancellationToken.IsCancellationRequested && _reader is not null)
            {
                headerBuffer.Clear();

                while (true)
                {
                    var line = await _reader.ReadLineAsync(cancellationToken);
                    if (line is null) return;
                    if (line.Length == 0) break;
                    headerBuffer.AppendLine(line);
                }

                var headers = headerBuffer.ToString();
                var contentLengthMatch = System.Text.RegularExpressions.Regex.Match(headers, @"Content-Length:\s*(\d+)");
                if (!contentLengthMatch.Success) continue;

                var contentLength = int.Parse(contentLengthMatch.Groups[1].Value, CultureInfo.InvariantCulture);
                var buffer = new char[contentLength];
                var read = 0;

                while (read < contentLength)
                {
                    var chunk = await _reader.ReadAsync(buffer.AsMemory(read, contentLength - read), cancellationToken);
                    if (chunk == 0) break;
                    read += chunk;
                }

                var json = new string(buffer, 0, read);
                ProcessMessage(json);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading DAP messages");
        }
    }

    private void ProcessMessage(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var type = root.GetProperty("type").GetString();

            switch (type)
            {
                case "response":
                    HandleResponse(root);
                    break;
                case "event":
                    HandleEvent(root);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing DAP message: {Json}", json);
        }
    }

    private void HandleResponse(JsonElement response)
    {
        var requestSeq = response.GetProperty("request_seq").GetInt32();

        TaskCompletionSource<JsonElement>? tcs;
        lock (_lock)
        {
            _pendingRequests.Remove(requestSeq, out tcs);
        }

        if (tcs is null) return;

        var success = response.GetProperty("success").GetBoolean();
        if (success)
        {
            if (response.TryGetProperty("body", out var body))
            {
                tcs.SetResult(body.Clone());
            }
            else
            {
                tcs.SetResult(default);
            }
        }
        else
        {
            var message = response.TryGetProperty("message", out var msg)
                ? msg.GetString()
                : "Unknown error";
            tcs.SetException(new DapException(message ?? "Unknown error"));
        }
    }

    private void HandleEvent(JsonElement eventElement)
    {
        var eventName = eventElement.GetProperty("event").GetString();
        eventElement.TryGetProperty("body", out var body);

        var dapEvent = new DapEvent(eventName ?? "unknown", body.Clone());
        EventReceived?.Invoke(this, dapEvent);
    }

    public void Dispose()
    {
        _readCts?.Cancel();
        _readCts?.Dispose();
        _writeLock.Dispose();
        _writer?.Dispose();
        _reader?.Dispose();
        _debuggerProcess?.Dispose();
    }
}

public sealed record DapEvent(string Event, JsonElement Body);

public sealed record DapBreakpoint(int Line, int? Column = null, string? Condition = null);

public sealed class DapException : Exception
{
    public DapException() { }
    public DapException(string message) : base(message) { }
    public DapException(string message, Exception innerException) : base(message, innerException) { }
}

internal static class JsonOptions
{
    public static JsonSerializerOptions Default { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
