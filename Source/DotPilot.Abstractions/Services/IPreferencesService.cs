using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

public interface IPreferencesService
{
    Preferences Current { get; }
    string? LastLoadError { get; }
    PreferencesLoadResult Load();
    void Save();
}
