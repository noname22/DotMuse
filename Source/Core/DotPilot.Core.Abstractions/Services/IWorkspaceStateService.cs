namespace DotPilot.Core.Abstractions.Services;

public interface IWorkspaceStateService
{
    string GetWorkspaceDirectory(string solutionPath);
    Task<WorkspaceState> LoadStateAsync(string solutionPath, CancellationToken cancellationToken = default);
    void StartTracking(
        string solutionPath,
        Func<IEnumerable<DocumentState>> getDocumentStates,
        Func<IEnumerable<string>> getOpenWindows);
    Task StopTrackingAsync();
    Task SaveImmediateAsync(
        string solutionPath,
        IEnumerable<DocumentState> documentStates,
        IEnumerable<string> openWindows,
        CancellationToken cancellationToken = default);
}

public sealed record DocumentState(
    string FilePath,
    int CaretLine,
    int CaretColumn,
    double ScrollVerticalOffset,
    double ScrollHorizontalOffset);

public sealed record WorkspaceState(
    IReadOnlyList<DocumentState> OpenDocuments,
    IReadOnlyList<string> OpenWindows);
