using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Models;

public class DebugModel : ObservableModel
{
    private DebugState _state = DebugState.Idle;
    private int? _activeThreadId;
    private string? _currentConfiguration;

    public DebugState State
    {
        get => _state;
        set => SetProperty(ref _state, value);
    }

    public int? ActiveThreadId
    {
        get => _activeThreadId;
        set => SetProperty(ref _activeThreadId, value);
    }

    public string? CurrentConfiguration
    {
        get => _currentConfiguration;
        set => SetProperty(ref _currentConfiguration, value);
    }

    public bool IsDebugging => State != DebugState.Idle;
    public bool IsPaused => State == DebugState.Paused;
    public bool IsRunning => State == DebugState.Running;

    public void Reset()
    {
        State = DebugState.Idle;
        ActiveThreadId = null;
    }
}
