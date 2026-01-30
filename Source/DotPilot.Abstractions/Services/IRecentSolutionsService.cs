using DotPilot.Models;

namespace DotPilot.Abstractions.Services;

public interface IRecentSolutionsService
{
    IReadOnlyList<RecentSolutionEntry> RecentSolutions { get; }
    void AddRecent(string filePath);
    void Remove(string filePath);
    void Clear();
}
