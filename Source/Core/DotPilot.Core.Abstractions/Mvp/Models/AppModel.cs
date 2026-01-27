namespace DotPilot.Core.Abstractions.Mvp.Models;

public class AppModel : ObservableModel
{
    private WorkspaceModel? _workspace;

    public WorkspaceModel? Workspace
    {
        get => _workspace;
        set => SetProperty(ref _workspace, value);
    }

    public PreferencesModel Preferences { get; } = new();
}
