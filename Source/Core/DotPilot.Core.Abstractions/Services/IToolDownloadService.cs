namespace DotPilot.Core.Abstractions.Services;

/// <summary>
/// Service for downloading and managing external tool dependencies.
/// </summary>
public interface IToolDownloadService
{
    /// <summary>
    /// Ensures the specified tool is available, downloading it if necessary.
    /// Returns the path to the tool executable.
    /// </summary>
    Task<string> EnsureToolAvailableAsync(string toolName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Event raised to report download progress.
    /// </summary>
    event EventHandler<ToolDownloadProgressEventArgs>? DownloadProgress;
}

public sealed class ToolDownloadProgressEventArgs : EventArgs
{
    public required string ToolName { get; init; }
    public required DownloadPhase Phase { get; init; }
    public int ProgressPercentage { get; init; }
    public string? Message { get; init; }

    public static ToolDownloadProgressEventArgs Checking(string toolName) =>
        new() { ToolName = toolName, Phase = DownloadPhase.Checking, Message = "Checking latest version..." };

    public static ToolDownloadProgressEventArgs Downloading(string toolName, int percentage) =>
        new() { ToolName = toolName, Phase = DownloadPhase.Downloading, ProgressPercentage = percentage, Message = $"Downloading {toolName}... {percentage}%" };

    public static ToolDownloadProgressEventArgs Extracting(string toolName) =>
        new() { ToolName = toolName, Phase = DownloadPhase.Extracting, Message = $"Extracting {toolName}..." };

    public static ToolDownloadProgressEventArgs Complete(string toolName) =>
        new() { ToolName = toolName, Phase = DownloadPhase.Complete, ProgressPercentage = 100, Message = "Ready" };

    public static ToolDownloadProgressEventArgs Failed(string toolName, string error) =>
        new() { ToolName = toolName, Phase = DownloadPhase.Failed, Message = error };
}

public enum DownloadPhase
{
    Checking,
    Downloading,
    Extracting,
    Complete,
    Failed
}
