namespace DotPilot.Models;

public class AppModel : ObservableModel
{
    public WorkspaceModel? Workspace { get; set => SetProperty(ref field, value); }

    public PreferencesModel Preferences { get; } = new();
}
