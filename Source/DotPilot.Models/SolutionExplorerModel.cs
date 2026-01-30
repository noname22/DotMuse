using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class SolutionExplorerModel : ObservableModel
{
    public ObservableCollection<SolutionTreeNodeModel> RootNodes { get; } = [];

    public SolutionTreeNodeModel? SelectedNode { get; set => SetProperty(ref field, value); }
    public IReadOnlyList<SolutionTreeNodeModel> SelectedNodes { get; set => SetProperty(ref field, value); } = [];
    public string FilterText { get; set => SetProperty(ref field, value); } = string.Empty;
    public bool IsLoading { get; set => SetProperty(ref field, value); }
    public ClipboardOperation ClipboardOperation { get; set => SetProperty(ref field, value); } = ClipboardOperation.None;
    public IReadOnlyList<SolutionTreeNodeModel> ClipboardNodes { get; set => SetProperty(ref field, value); } = [];
    public bool CanPaste { get; set => SetProperty(ref field, value); }
}
