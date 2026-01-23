using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IPreferencesService
{
    Preferences Current { get; }
    PreferencesLoadResult Load();
    void Save();
}
