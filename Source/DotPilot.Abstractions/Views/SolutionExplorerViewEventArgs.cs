using DotPilot.Models;

namespace DotPilot.Abstractions.Views;

public enum InlineEditMode
{
    NewFile,
    NewDirectory,
    RenameFile,
    RenameProject
}

public enum OverwriteChoice
{
    Cancel,
    Overwrite,
    Skip
}

public sealed class InlineEditCompletedEventArgs(
    SolutionTreeNodeModel node,
    string newName,
    InlineEditMode mode) : EventArgs
{
    public SolutionTreeNodeModel Node { get; } = node;
    public string NewName { get; } = newName;
    public InlineEditMode Mode { get; } = mode;
}

public sealed class PasteConflictEventArgs(IReadOnlyList<string> conflictingNames) : EventArgs
{
    public IReadOnlyList<string> ConflictingNames { get; } = conflictingNames;
    public OverwriteChoice Choice { get; set; } = OverwriteChoice.Cancel;
}

public sealed class EditingNameChangedEventArgs(SolutionTreeNodeModel node, string currentText) : EventArgs
{
    public SolutionTreeNodeModel Node { get; } = node;
    public string CurrentText { get; } = currentText;
}
