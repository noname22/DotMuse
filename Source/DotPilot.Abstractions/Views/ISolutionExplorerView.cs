using DotPilot.Models;

namespace DotPilot.Abstractions.Views;

public interface ISolutionExplorerView : IDockableView
{
    void ExpandNode(SolutionTreeNodeModel node);
    void CollapseNode(SolutionTreeNodeModel node);
    void ExpandAncestors(SolutionTreeNodeModel node);
    void SelectNode(SolutionTreeNodeModel node);
    void FocusNode(SolutionTreeNodeModel node);
    void StartInlineEdit(SolutionTreeNodeModel node, InlineEditMode mode);
    void CancelInlineEdit();

    Task<bool> ConfirmDeleteAsync(string itemDescription, bool isProject = false);
    Task<bool> ConfirmDeleteMultipleAsync(int count, bool areProjects = false);
    Task<OverwriteChoice> ConfirmOverwriteAsync(IReadOnlyList<string> conflictingNames);

    event EventHandler<IReadOnlyList<SolutionTreeNodeModel>>? SelectionChanged;
    event EventHandler<SolutionTreeNodeModel>? NodeDoubleClicked;
    event EventHandler<InlineEditCompletedEventArgs>? InlineEditCompleted;
    event EventHandler<SolutionTreeNodeModel>? InlineEditCancelled;
    event EventHandler<EditingNameChangedEventArgs>? EditingNameChanged;

    event EventHandler? CopyRequested;
    event EventHandler? CutRequested;
    event EventHandler<SolutionTreeNodeModel?>? PasteRequested;
    event EventHandler? DeleteRequested;
    event EventHandler? RenameRequested;

    // Context menu action events
    event EventHandler<SolutionTreeNodeModel>? RevealInFileManagerRequested;
    event EventHandler<SolutionTreeNodeModel>? NewFileRequested;
    event EventHandler<SolutionTreeNodeModel>? NewDirectoryRequested;
    event EventHandler<SolutionTreeNodeModel>? EditProjectFileRequested;
    event EventHandler<SolutionTreeNodeModel>? RemoveFromSolutionRequested;
    event EventHandler<SolutionTreeNodeModel>? DeleteProjectRequested;
    event EventHandler<IReadOnlyList<SolutionTreeNodeModel>>? DeleteProjectsRequested;
    event EventHandler<SolutionTreeNodeModel>? EditSolutionFileRequested;
    event EventHandler? AddExistingProjectRequested;
}
