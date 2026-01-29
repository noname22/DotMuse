using Microsoft.CodeAnalysis;

namespace DotPilot.Abstractions.Services;

public interface IWorkspaceManager
{
    Task<Solution> OpenSolutionAsync(string solutionPath, CancellationToken cancellationToken = default);
    Task CloseSolutionAsync(CancellationToken cancellationToken = default);
}
