using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class WorkspaceModel : ObservableModel
{
    public SolutionModel? Solution { get; set => SetProperty(ref field, value); }
    public DocumentModel? ActiveDocument { get; set => SetProperty(ref field, value); }

    public ObservableCollection<DocumentModel> OpenDocuments { get; } = [];
    public BuildModel Build { get; } = new();
    public DebugModel Debug { get; } = new();
}
