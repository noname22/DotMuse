using System.Collections.ObjectModel;

namespace DotPilot.Models;

public class SolutionTreeNodeModel : ObservableModel
{
    public SolutionTreeNodeModel? Parent { get; }
    public Guid? ProjectId { get; }
    public ObservableCollection<SolutionTreeNodeModel> Children { get; } = [];

    public string Name { get; set => SetProperty(ref field, value); } = string.Empty;
    public string FilePath { get; set => SetProperty(ref field, value); } = string.Empty;
    public string EditingName { get; set => SetProperty(ref field, value); } = string.Empty;
    public bool IsExpanded { get; set => SetProperty(ref field, value); }
    public bool IsVisible { get; set => SetProperty(ref field, value); } = true;
    public bool IsNew { get; set => SetProperty(ref field, value); }
    public bool IsEditing { get; set => SetProperty(ref field, value); }
    public bool HasValidationError { get; set => SetProperty(ref field, value); }
    public string? ValidationMessage { get; set => SetProperty(ref field, value); }
    public SolutionNodeKind Kind { get; set => SetProperty(ref field, value); }
    public bool IsCut { get; set => SetProperty(ref field, value); }

    public bool IsFile => Kind is SolutionNodeKind.CSharpFile or SolutionNodeKind.RazorFile
        or SolutionNodeKind.XamlFile or SolutionNodeKind.JsonFile
        or SolutionNodeKind.XmlFile or SolutionNodeKind.File;

    public bool IsDirectory => Kind == SolutionNodeKind.Folder;
    public bool IsProject => Kind == SolutionNodeKind.Project;
    public bool IsSolution => Kind == SolutionNodeKind.Solution;
    public bool CanAddItems => IsDirectory || IsProject;
    public bool CanDelete => IsFile || IsDirectory;

    public SolutionTreeNodeModel(string name, string filePath, SolutionNodeKind kind, SolutionTreeNodeModel? parent, Guid? projectId = null)
    {
        Name = name;
        FilePath = filePath;
        Kind = kind;
        Parent = parent;
        ProjectId = projectId;
    }
}

public enum SolutionNodeKind
{
    Solution,
    Folder,
    Project,
    CSharpFile,
    RazorFile,
    XamlFile,
    JsonFile,
    XmlFile,
    File
}

public enum ClipboardOperation
{
    None,
    Copy,
    Cut
}
