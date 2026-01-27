using DotPilot.Core.Abstractions.Mvp.Models;

namespace DotPilot.Core.Abstractions.Mvp.Views;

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
    event EventHandler<SolutionTreeNodeModel>? NodeRightClicked;
    event EventHandler<InlineEditCompletedEventArgs>? InlineEditCompleted;
    event EventHandler<SolutionTreeNodeModel>? InlineEditCancelled;

    event EventHandler? CopyRequested;
    event EventHandler? CutRequested;
    event EventHandler<SolutionTreeNodeModel?>? PasteRequested;
    event EventHandler? DeleteRequested;
    event EventHandler? RenameRequested;
}
