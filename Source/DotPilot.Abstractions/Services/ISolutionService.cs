using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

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
}
