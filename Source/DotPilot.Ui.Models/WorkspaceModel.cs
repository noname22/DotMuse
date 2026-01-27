using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class WorkspaceModel : ObservableModel
{
    private SolutionModel? _solution;
    private DocumentModel? _activeDocument;

    public SolutionModel? Solution
    {
        get => _solution;
        set => SetProperty(ref _solution, value);
    }

    public ObservableCollection<DocumentModel> OpenDocuments { get; } = [];

    public DocumentModel? ActiveDocument
    {
        get => _activeDocument;
        set => SetProperty(ref _activeDocument, value);
    }

    public BuildModel Build { get; } = new();
    public DebugModel Debug { get; } = new();
}
