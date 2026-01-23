using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using Tomlyn;

namespace DotPilot.Core.Services;

public sealed class PreferencesService : IPreferencesService
{
    public Preferences Current { get; private set; } = new();
    public string? LastLoadError { get; private set; }

    public PreferencesLoadResult Load()
    {
        var filePath = Paths.PreferencesFile;

        if (!File.Exists(filePath))
        {
            Current = new Preferences();
            Save();
            return PreferencesLoadResult.Success(Current);
        }

        try
        {
            var tomlContent = File.ReadAllText(filePath);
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
        File.WriteAllText(Paths.PreferencesFile, tomlContent);
    }
}
