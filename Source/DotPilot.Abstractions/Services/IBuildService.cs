using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

public interface IBuildService
{
    bool IsBuilding { get; }

    Task<BuildResult> BuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> BuildProjectAsync(string projectPath, string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> RebuildSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> CleanSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    Task<BuildResult> PublishSolutionAsync(string? configuration = null, string? platform = null, CancellationToken cancellationToken = default);
    void CancelBuild();
}
