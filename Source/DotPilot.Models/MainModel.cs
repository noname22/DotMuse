using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class MainModel : ObservableModel
{
    public ObservableCollection<RecentSolutionEntry> RecentSolutions { get; } = [];

    public object? Layout { get; set => SetProperty(ref field, value); }
    public string Title { get; set => SetProperty(ref field, value); } = "DotPilot";
    public string StatusText { get; set => SetProperty(ref field, value); } = "Ready";
    public bool IsDarkTheme { get; set => SetProperty(ref field, value); } = true;
    public bool IsBuildInProgress { get; set => SetProperty(ref field, value); }
    public DebugState DebugState { get; set => SetProperty(ref field, value); } = DebugState.Idle;
    public bool CanStop { get; set => SetProperty(ref field, value); }
    public bool CanStep { get; set => SetProperty(ref field, value); }
    public bool CanBuild { get; set => SetProperty(ref field, value); }
    public bool CanBuildProject { get; set => SetProperty(ref field, value); }
    public int CursorLine { get; set => SetProperty(ref field, value); } = 1;
    public int CursorColumn { get; set => SetProperty(ref field, value); } = 1;
    public bool ShowCursorPosition { get; set => SetProperty(ref field, value); }
    public int ZoomLevel { get; set => SetProperty(ref field, value); } = 100;
    public IReadOnlyList<string> AvailableConfigurations { get; set => SetProperty(ref field, value); } = [];
    public IReadOnlyList<string> AvailablePlatforms { get; set => SetProperty(ref field, value); } = [];
    public string? SelectedConfiguration { get; set => SetProperty(ref field, value); }
    public string? SelectedPlatform { get; set => SetProperty(ref field, value); }
    public string? ChordStatusText { get; set => SetProperty(ref field, value); }
}
