namespace DotPilot.Abstractions.Services;

public interface IRecentSolutionsService
{
    IReadOnlyList<RecentSolutionEntry> RecentSolutions { get; }
    void AddRecent(string filePath);
    void Remove(string filePath);
    void Clear();
}

public sealed record RecentSolutionEntry(string FilePath, DateTime OpenedAt)
{
    public string Name => Path.GetFileNameWithoutExtension(FilePath);
    public string Directory => Path.GetDirectoryName(FilePath) ?? string.Empty;
}
