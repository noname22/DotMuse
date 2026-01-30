using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Services.Debugging;
using Microsoft.Extensions.Logging;

namespace DotPilot.Services;

public sealed class ToolDownloadService : IToolDownloadService, IDisposable
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly IMessenger _messenger;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _downloadSemaphore = new(1, 1);

    public ToolDownloadService(ILoggerFactory loggerFactory, IMessenger messenger)
    {
        _loggerFactory = loggerFactory;
        _messenger = messenger;
        _httpClient = new HttpClient();
    }

    public async Task<string> EnsureToolAvailableAsync(string toolName, CancellationToken cancellationToken = default)
    {
        return toolName.ToLowerInvariant() switch
        {
            "netcoredbg" => await EnsureNetCoreDbgAvailableAsync(cancellationToken),
            _ => throw new ArgumentException($"Unknown tool: {toolName}", nameof(toolName))
        };
    }

    private async Task<string> EnsureNetCoreDbgAvailableAsync(CancellationToken cancellationToken)
    {
        var toolsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Tools");
        var executablePath = Path.Combine(toolsPath, "netcoredbg", PlatformInfo.GetExecutableName());

        // Check if already available
        if (File.Exists(executablePath))
        {
            return executablePath;
        }

        // Check PATH as fallback
        var pathExecutable = FindInPath(PlatformInfo.GetExecutableName());
        if (pathExecutable is not null)
        {
            return pathExecutable;
        }

        // Need to download - acquire semaphore to prevent concurrent downloads
        await _downloadSemaphore.WaitAsync(cancellationToken);
        try
        {
            // Double-check after acquiring semaphore
            if (File.Exists(executablePath))
            {
                return executablePath;
            }

            var downloader = new NetCoreDbgDownloader(_httpClient, _loggerFactory.CreateLogger<NetCoreDbgDownloader>());
            downloader.DownloadProgress += OnDownloadProgress;

            try
            {
                return await downloader.DownloadAndExtractAsync(toolsPath, cancellationToken);
            }
            finally
            {
                downloader.DownloadProgress -= OnDownloadProgress;
            }
        }
        finally
        {
            _downloadSemaphore.Release();
        }
    }

    private void OnDownloadProgress(object? sender, ToolDownloadProgressEventArgs e)
    {
        _messenger.Send(new ToolDownloadProgressMessage(e.ToolName, e.Phase, e.ProgressPercentage, e.Message));
    }

    private static string? FindInPath(string executableName)
    {
        var envPath = Environment.GetEnvironmentVariable("PATH");
        if (envPath is null)
        {
            return null;
        }

        foreach (var path in envPath.Split(Path.PathSeparator))
        {
            var fullPath = Path.Combine(path, executableName);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return null;
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _downloadSemaphore.Dispose();
    }
}
