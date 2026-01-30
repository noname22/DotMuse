using System.IO.Abstractions;
using DotPilot.Abstractions.Services;

namespace DotPilot.Services;

public sealed class PathService : IPathService
{
    private readonly IFileSystem _fs;

    public string Home { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DotPilot");

    public string PreferencesFile => Path.Combine(Home, "preferences.toml");

    public string RecentSolutionsFile => Path.Combine(Home, "recent-solutions.json");

    public string WorkspacesDirectory => Path.Combine(Home, "workspaces");

    public PathService(IFileSystem fs)
    {
        _fs = fs;
    }

    public void EnsureHomeExists()
    {
        if (!_fs.Directory.Exists(Home))
            _fs.Directory.CreateDirectory(Home);
    }
}
