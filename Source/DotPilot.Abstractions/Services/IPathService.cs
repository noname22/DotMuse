namespace DotPilot.Abstractions.Services;

public interface IPathService
{
    string Home { get; }
    string PreferencesFile { get; }
    string RecentSolutionsFile { get; }
    string WorkspacesDirectory { get; }
    void EnsureHomeExists();
}
