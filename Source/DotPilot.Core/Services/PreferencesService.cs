using System.IO.Abstractions;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using Tomlyn;

namespace DotPilot.Core.Services;

public sealed class PreferencesService : IPreferencesService
{
    private readonly IFileSystem _fs;
    private readonly IPaths _paths;

    public Preferences Current { get; private set; } = new();
    public string? LastLoadError { get; private set; }

    public PreferencesService(IFileSystem fs, IPaths paths)
    {
        _fs = fs;
        _paths = paths;
    }

    public PreferencesLoadResult Load()
    {
        var filePath = _paths.PreferencesFile;

        if (!_fs.File.Exists(filePath))
        {
            Current = new Preferences();
            Save();
            return PreferencesLoadResult.Success(Current);
        }

        try
        {
            var tomlContent = _fs.File.ReadAllText(filePath);
            var preferences = Toml.ToModel<Preferences>(tomlContent);
            Current = preferences;
            return PreferencesLoadResult.Success(preferences);
        }
        catch (TomlException ex)
        {
            LastLoadError = $"Failed to parse preferences file '{filePath}': {ex.Message}";
            return PreferencesLoadResult.Failure(LastLoadError);
        }
    }

    public void Save()
    {
        var tomlContent = Toml.FromModel(Current);
        _fs.File.WriteAllText(_paths.PreferencesFile, tomlContent);
    }
}
