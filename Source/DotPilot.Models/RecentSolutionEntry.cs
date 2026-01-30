namespace DotPilot.Models;

public sealed record RecentSolutionEntry(string FilePath, DateTime OpenedAt)
{
    public string Name => Path.GetFileNameWithoutExtension(FilePath);
    public string Directory => Path.GetDirectoryName(FilePath) ?? string.Empty;
}
