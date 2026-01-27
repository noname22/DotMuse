using System.Collections.ObjectModel;

namespace DotPilot.Core.Abstractions.Mvp.Models;

public class SolutionTreeNodeModel : ObservableModel
{
    private string _name;
    private string _editingName = string.Empty;
    private bool _isExpanded;
    private bool _isVisible = true;
    private bool _isNew;
    private bool _isEditing;
    private bool _hasValidationError;
    private string? _validationMessage;
    private SolutionNodeKind _kind;
    private bool _isCut;

    public string FilePath { get; set; }
    public SolutionTreeNodeModel? Parent { get; }
    public Guid? ProjectId { get; }
    public ObservableCollection<SolutionTreeNodeModel> Children { get; } = [];

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string EditingName
    {
        get => _editingName;
        set => SetProperty(ref _editingName, value);
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

    public bool IsNew
    {
        get => _isNew;
        set => SetProperty(ref _isNew, value);
    }

    public bool IsEditing
    {
        get => _isEditing;
        set => SetProperty(ref _isEditing, value);
    }

    public bool HasValidationError
    {
        get => _hasValidationError;
        set => SetProperty(ref _hasValidationError, value);
    }

    public string? ValidationMessage
    {
        get => _validationMessage;
        set => SetProperty(ref _validationMessage, value);
    }

    public SolutionNodeKind Kind
    {
        get => _kind;
        set => SetProperty(ref _kind, value);
    }

    public bool IsCut
    {
        get => _isCut;
        set => SetProperty(ref _isCut, value);
    }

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
        _name = name;
        FilePath = filePath;
        _kind = kind;
        Parent = parent;
        ProjectId = projectId;
    }

    public void ValidateEditingName(string parentPath, string? currentText = null)
    {
        HasValidationError = false;
        ValidationMessage = null;

        var name = (currentText ?? EditingName)?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            HasValidationError = true;
            ValidationMessage = "Name cannot be empty";
            return;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        if (name.IndexOfAny(invalidChars) >= 0)
        {
            HasValidationError = true;
            ValidationMessage = "Name contains invalid characters";
            return;
        }

        if (IsNew || name != Name)
        {
            if (IsProject)
            {
                var projectDir = Path.GetDirectoryName(FilePath)!;
                var projectParentDir = Path.GetDirectoryName(projectDir)!;
                var newProjectDir = Path.Combine(projectParentDir, name);
                if (Directory.Exists(newProjectDir))
                {
                    HasValidationError = true;
                    ValidationMessage = "A project with this name already exists";
                }
            }
            else
            {
                var newPath = Path.Combine(parentPath, name);
                if (File.Exists(newPath) || Directory.Exists(newPath))
                {
                    HasValidationError = true;
                    ValidationMessage = IsDirectory ? "A folder with this name already exists" : "A file with this name already exists";
                }
            }
        }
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
