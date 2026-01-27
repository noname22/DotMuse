using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Models;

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
