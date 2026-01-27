using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using System.Collections.ObjectModel;

namespace DotPilot.Ui.Models;

public class SolutionExplorerModel : ObservableModel
{
    private SolutionTreeNodeModel? _selectedNode;
    private IReadOnlyList<SolutionTreeNodeModel> _selectedNodes = [];
    private string _filterText = string.Empty;
    private bool _isLoading;
    private ClipboardOperation _clipboardOperation = ClipboardOperation.None;
    private IReadOnlyList<SolutionTreeNodeModel> _clipboardNodes = [];

    public ObservableCollection<SolutionTreeNodeModel> RootNodes { get; } = [];

    public SolutionTreeNodeModel? SelectedNode
    {
        get => _selectedNode;
        set => SetProperty(ref _selectedNode, value);
    }

    public IReadOnlyList<SolutionTreeNodeModel> SelectedNodes
    {
        get => _selectedNodes;
        set => SetProperty(ref _selectedNodes, value);
    }

    public string FilterText
    {
        get => _filterText;
        set => SetProperty(ref _filterText, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public ClipboardOperation ClipboardOperation
    {
        get => _clipboardOperation;
        set
        {
            if (SetProperty(ref _clipboardOperation, value))
                OnPropertyChanged(nameof(CanPaste));
        }
    }

    public IReadOnlyList<SolutionTreeNodeModel> ClipboardNodes
    {
        get => _clipboardNodes;
        set
        {
            if (SetProperty(ref _clipboardNodes, value))
                OnPropertyChanged(nameof(CanPaste));
        }
    }

    public bool CanPaste => ClipboardOperation != ClipboardOperation.None && ClipboardNodes.Count > 0;
}
