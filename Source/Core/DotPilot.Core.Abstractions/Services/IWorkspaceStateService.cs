namespace DotPilot.Core.Abstractions.Services;

public interface IWorkspaceStateService
{
    string GetWorkspaceDirectory(string solutionPath);
    Task<WorkspaceState> LoadStateAsync(string solutionPath, CancellationToken cancellationToken = default);
    void StartTracking(string solutionPath, Func<IEnumerable<string>> getOpenDocumentPaths);
    Task StopTrackingAsync();
    Task SaveImmediateAsync(string solutionPath, IEnumerable<string> openDocumentPaths, CancellationToken cancellationToken = default);
}

public sealed record WorkspaceState(IReadOnlyList<string> OpenDocuments);
