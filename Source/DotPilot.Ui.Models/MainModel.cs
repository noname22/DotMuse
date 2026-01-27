using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;
using DotPilot.Abstractions.Services;

namespace DotPilot.Ui.Models;

public class MainModel : ObservableModel
{
    private string _title = "DotPilot";
    private string _statusText = "Ready";
    private bool _isDarkTheme = true;
    private bool _isBuildInProgress;
    private DebugState _debugState = DebugState.Idle;
    private bool _canStop;
    private bool _canStep;
    private bool _canBuild;
    private bool _canBuildProject;
    private int _cursorLine = 1;
    private int _cursorColumn = 1;
    private bool _showCursorPosition;
    private int _zoomLevel = 100;
    private IReadOnlyList<string> _availableConfigurations = [];
    private IReadOnlyList<string> _availablePlatforms = [];
    private string? _selectedConfiguration;
    private string? _selectedPlatform;
    private string? _chordStatusText;
    private object? _layout;

    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];

    public object? Layout
    {
        get => _layout;
        set => SetProperty(ref _layout, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set => SetProperty(ref _isDarkTheme, value);
    }

    public bool IsBuildInProgress
    {
        get => _isBuildInProgress;
        set => SetProperty(ref _isBuildInProgress, value);
    }

    public DebugState DebugState
    {
        get => _debugState;
        set => SetProperty(ref _debugState, value);
    }

    public bool CanStop
    {
        get => _canStop;
        set => SetProperty(ref _canStop, value);
    }

    public bool CanStep
    {
        get => _canStep;
        set => SetProperty(ref _canStep, value);
    }

    public bool CanBuild
    {
        get => _canBuild;
        set
        {
            if (SetProperty(ref _canBuild, value))
                OnPropertyChanged(nameof(CanBuildProject));
        }
    }

    public bool CanBuildProject
    {
        get => _canBuildProject && CanBuild;
        set => SetProperty(ref _canBuildProject, value);
    }

    public int CursorLine
    {
        get => _cursorLine;
        set => SetProperty(ref _cursorLine, value);
    }

    public int CursorColumn
    {
        get => _cursorColumn;
        set => SetProperty(ref _cursorColumn, value);
    }

    public bool ShowCursorPosition
    {
        get => _showCursorPosition;
        set => SetProperty(ref _showCursorPosition, value);
    }

    public int ZoomLevel
    {
        get => _zoomLevel;
        set => SetProperty(ref _zoomLevel, value);
    }

    public IReadOnlyList<string> AvailableConfigurations
    {
        get => _availableConfigurations;
        set => SetProperty(ref _availableConfigurations, value);
    }

    public IReadOnlyList<string> AvailablePlatforms
    {
        get => _availablePlatforms;
        set => SetProperty(ref _availablePlatforms, value);
    }

    public string? SelectedConfiguration
    {
        get => _selectedConfiguration;
        set => SetProperty(ref _selectedConfiguration, value);
    }

    public string? SelectedPlatform
    {
        get => _selectedPlatform;
        set => SetProperty(ref _selectedPlatform, value);
    }

    public string? ChordStatusText
    {
        get => _chordStatusText;
        set => SetProperty(ref _chordStatusText, value);
    }
}
