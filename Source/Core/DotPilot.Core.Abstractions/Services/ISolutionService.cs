using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface ISolutionService
{
    SolutionInfo? CurrentSolution { get; }

    Task<SolutionInfo> OpenSolutionAsync(string filePath, CancellationToken cancellationToken = default);
    Task CloseSolutionAsync(CancellationToken cancellationToken = default);
    Task<ProjectInfo?> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<DocumentInfo?> GetDocumentAsync(string filePath, CancellationToken cancellationToken = default);
    Task RemoveProjectFromSolutionAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task AddProjectToSolutionAsync(string projectPath, CancellationToken cancellationToken = default);
    Task RenameProjectAsync(Guid projectId, string newName, CancellationToken cancellationToken = default);

    event EventHandler? SolutionLoading;
    event EventHandler<SolutionOpenedEventArgs>? SolutionOpened;
    event EventHandler<EventArgs>? SolutionClosed;
    event EventHandler<ProjectChangedEventArgs>? ProjectChanged;
}

public sealed class SolutionOpenedEventArgs(SolutionInfo solution) : EventArgs
{
    public SolutionInfo Solution { get; } = solution;
}

public sealed class ProjectChangedEventArgs(ProjectInfo project, ProjectChangeKind changeKind) : EventArgs
{
    public ProjectInfo Project { get; } = project;
    public ProjectChangeKind ChangeKind { get; } = changeKind;
}

public enum ProjectChangeKind
{
    Added,
    Removed,
    Modified
}
