using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Models;

public class BuildModel : ObservableModel
{
    private bool _isBuilding;
    private string? _currentProject;
    private int _errorCount;
    private int _warningCount;
    private BuildResultStatus? _lastResult;

    public bool IsBuilding
    {
        get => _isBuilding;
        set => SetProperty(ref _isBuilding, value);
    }

    public string? CurrentProject
    {
        get => _currentProject;
        set => SetProperty(ref _currentProject, value);
    }

    public int ErrorCount
    {
        get => _errorCount;
        set => SetProperty(ref _errorCount, value);
    }

    public int WarningCount
    {
        get => _warningCount;
        set => SetProperty(ref _warningCount, value);
    }

    public BuildResultStatus? LastResult
    {
        get => _lastResult;
        set => SetProperty(ref _lastResult, value);
    }

    public void Reset()
    {
        IsBuilding = false;
        CurrentProject = null;
        ErrorCount = 0;
        WarningCount = 0;
    }
}

public enum BuildResultStatus
{
    Success,
    Failed,
    Cancelled
}
