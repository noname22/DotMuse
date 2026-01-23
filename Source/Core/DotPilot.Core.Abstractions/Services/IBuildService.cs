using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IBuildService
{
    bool IsBuilding { get; }

    Task<BuildResult> BuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> BuildProjectAsync(string projectPath, string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> RebuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> CleanSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    void CancelBuild();

    event EventHandler<BuildStartedEventArgs>? BuildStarted;
    event EventHandler<BuildCompletedEventArgs>? BuildCompleted;
    event EventHandler<BuildOutputEventArgs>? BuildOutput;
    event EventHandler<DiagnosticReceivedEventArgs>? DiagnosticReceived;
}

public sealed class BuildStartedEventArgs(string targetPath) : EventArgs
{
    public string TargetPath { get; } = targetPath;
}

public sealed class BuildCompletedEventArgs(BuildResult result) : EventArgs
{
    public BuildResult Result { get; } = result;
}

public sealed class BuildOutputEventArgs(string message, bool isError = false) : EventArgs
{
    public string Message { get; } = message;
    public bool IsError { get; } = isError;
}

public sealed class DiagnosticReceivedEventArgs(DiagnosticInfo diagnostic) : EventArgs
{
    public DiagnosticInfo Diagnostic { get; } = diagnostic;
}
