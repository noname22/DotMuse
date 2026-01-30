using System.IO.Abstractions;
using System.Text.Json;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;

namespace DotPilot.Services;

public sealed class RecentSolutionsService : IRecentSolutionsService
{
    private const int MaxRecentSolutions = 11;
    private readonly IFileSystem _fs;
    private readonly IPathService _paths;
    private readonly IMessenger _messenger;
    private readonly List<RecentSolutionEntry> _recentSolutions = [];
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public IReadOnlyList<RecentSolutionEntry> RecentSolutions => _recentSolutions.AsReadOnly();

    public RecentSolutionsService(IFileSystem fs, IPathService paths, IMessenger messenger)
    {
        _fs = fs;
        _paths = paths;
        _messenger = messenger;
        Load();
    }

    public void AddRecent(string filePath)
    {
        var normalizedPath = Path.GetFullPath(filePath);
        _recentSolutions.RemoveAll(e =>
            string.Equals(e.FilePath, normalizedPath, StringComparison.OrdinalIgnoreCase));

        _recentSolutions.Insert(0, new RecentSolutionEntry(normalizedPath, DateTime.UtcNow));

        if (_recentSolutions.Count > MaxRecentSolutions)
        {
            _recentSolutions.RemoveRange(MaxRecentSolutions, _recentSolutions.Count - MaxRecentSolutions);
        }

        Save();
        OnRecentSolutionsChanged();
    }

    public void Remove(string filePath)
    {
        var normalizedPath = Path.GetFullPath(filePath);
        var removed = _recentSolutions.RemoveAll(e =>
            string.Equals(e.FilePath, normalizedPath, StringComparison.OrdinalIgnoreCase));

        if (removed > 0)
        {
            Save();
            OnRecentSolutionsChanged();
        }
    }

    public void Clear()
    {
        if (_recentSolutions.Count == 0)
            return;

        _recentSolutions.Clear();
        Save();
        OnRecentSolutionsChanged();
    }

    private void Load()
    {
        var filePath = _paths.RecentSolutionsFile;
        if (!_fs.File.Exists(filePath))
            return;

        try
        {
            var json = _fs.File.ReadAllText(filePath);
            var data = JsonSerializer.Deserialize<RecentSolutionsData>(json, JsonOptions);
            if (data?.Solutions is not null)
            {
                _recentSolutions.AddRange(data.Solutions);
            }
        }
        catch (JsonException)
        {
            // Ignore corrupted file, start fresh
        }
    }

    private void Save()
    {
        _paths.EnsureHomeExists();
        var data = new RecentSolutionsData { Solutions = _recentSolutions };
        var json = JsonSerializer.Serialize(data, JsonOptions);
        _fs.File.WriteAllText(_paths.RecentSolutionsFile, json);
    }

    private void OnRecentSolutionsChanged()
    {
        _messenger.Send(new RecentSolutionsChangedMessage());
    }

    private sealed class RecentSolutionsData
    {
        public List<RecentSolutionEntry> Solutions { get; set; } = [];
    }
}
