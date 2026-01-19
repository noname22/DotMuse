using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.ViewModels.Dock;

namespace DotPilot.ViewModels.Tools;

public partial class SolutionExplorerToolViewModel : ToolViewModelBase
{
    private static readonly HashSet<string> ExcludedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "obj",
        "bin",
        ".git",
        ".vs",
        ".idea",
        "node_modules",
        "packages"
    };

    private readonly ISolutionService _solutionService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IMessenger _messenger;

    [ObservableProperty]
    private ObservableCollection<SolutionTreeNode> _rootNodes = [];

    [ObservableProperty]
    private SolutionTreeNode? _selectedNode;

    [ObservableProperty]
    private IReadOnlyList<SolutionTreeNode> _selectedNodes = [];

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private ClipboardOperation _clipboardOperation = ClipboardOperation.None;

    [ObservableProperty]
    private IReadOnlyList<SolutionTreeNode> _clipboardNodes = [];

    public bool CanPaste => ClipboardOperation != ClipboardOperation.None && ClipboardNodes.Count > 0;

    public SolutionExplorerToolViewModel(ISolutionService solutionService, IFileDialogService fileDialogService, IMessenger messenger)
    {
        _solutionService = solutionService;
        _fileDialogService = fileDialogService;
        _messenger = messenger;

        _solutionService.SolutionOpened += OnSolutionOpened;
        _solutionService.SolutionClosed += OnSolutionClosed;

        if (_solutionService.CurrentSolution is not null)
        {
            BuildTree(_solutionService.CurrentSolution);
        }
    }

    private void OnSolutionOpened(object? sender, SolutionOpenedEventArgs e)
    {
        BuildTree(e.Solution);
    }

    private void OnSolutionClosed(object? sender, EventArgs e)
    {
        FilterText = string.Empty;
        RootNodes.Clear();
    }

    private void BuildTree(SolutionInfo solution)
    {
        RootNodes.Clear();

        var solutionNode = new SolutionTreeNode(
            solution.Name,
            solution.FilePath,
            SolutionNodeKind.Solution,
            null);

        foreach (var folder in solution.Folders.OrderBy(f => f.Name))
        {
            var folderNode = BuildFolderNode(folder, solutionNode);
            solutionNode.Children.Add(folderNode);
        }

        foreach (var project in solution.Projects.OrderBy(p => p.Name))
        {
            var projectNode = BuildProjectNode(project, solutionNode);
            solutionNode.Children.Add(projectNode);
        }

        solutionNode.IsExpanded = true;
        RootNodes.Add(solutionNode);
    }

    private SolutionTreeNode BuildFolderNode(SolutionFolder folder, SolutionTreeNode parent)
    {
        var folderNode = new SolutionTreeNode(
            folder.Name,
            string.Empty,
            SolutionNodeKind.Folder,
            parent);

        foreach (var subFolder in folder.SubFolders.OrderBy(f => f.Name))
        {
            var subFolderNode = BuildFolderNode(subFolder, folderNode);
            folderNode.Children.Add(subFolderNode);
        }

        foreach (var project in folder.Projects.OrderBy(p => p.Name))
        {
            var projectNode = BuildProjectNode(project, folderNode);
            folderNode.Children.Add(projectNode);
        }

        return folderNode;
    }

    private static bool IsExcludedFolder(IReadOnlyList<string> folders)
    {
        return folders.Any(f => ExcludedFolders.Contains(f));
    }

    private SolutionTreeNode BuildProjectNode(ProjectInfo project, SolutionTreeNode parent)
    {
        var projectNode = new SolutionTreeNode(
            project.Name,
            project.FilePath,
            SolutionNodeKind.Project,
            parent,
            project.Id);

        var projectDir = Path.GetDirectoryName(project.FilePath)!;
        var documentsByFolder = project.Documents
            .Where(d => !IsExcludedFolder(d.Folders))
            .GroupBy(d => d.Folders.Count > 0 ? d.Folders[0] : string.Empty)
            .OrderBy(g => g.Key);

        foreach (var group in documentsByFolder)
        {
            SolutionTreeNode parentForDocs = projectNode;

            if (!string.IsNullOrEmpty(group.Key))
            {
                var folderPath = Path.Combine(projectDir, group.Key);
                var folderNode = new SolutionTreeNode(
                    group.Key,
                    folderPath,
                    SolutionNodeKind.Folder,
                    projectNode);
                projectNode.Children.Add(folderNode);
                parentForDocs = folderNode;
            }

            foreach (var doc in group.OrderBy(d => d.Name))
            {
                var docNode = new SolutionTreeNode(
                    doc.Name,
                    doc.FilePath,
                    GetNodeKindFromDocKind(doc.Kind),
                    parentForDocs);
                parentForDocs.Children.Add(docNode);
            }
        }

        return projectNode;
    }

    private static SolutionNodeKind GetNodeKindFromDocKind(DocumentKind kind)
    {
        return kind switch
        {
            DocumentKind.CSharp => SolutionNodeKind.CSharpFile,
            DocumentKind.Razor => SolutionNodeKind.RazorFile,
            DocumentKind.Xaml => SolutionNodeKind.XamlFile,
            DocumentKind.Json => SolutionNodeKind.JsonFile,
            DocumentKind.Xml => SolutionNodeKind.XmlFile,
            _ => SolutionNodeKind.File
        };
    }

    [RelayCommand]
    private void OpenFile(SolutionTreeNode? node)
    {
        if (node is null || string.IsNullOrEmpty(node.FilePath)) return;

        if (node.Kind is SolutionNodeKind.CSharpFile or SolutionNodeKind.RazorFile
            or SolutionNodeKind.XamlFile or SolutionNodeKind.JsonFile
            or SolutionNodeKind.XmlFile or SolutionNodeKind.File)
        {
            _messenger.Send(new DocumentOpenedMessage(node.FilePath));
        }
    }

    partial void OnFilterTextChanged(string value)
    {
        ApplyFilter(value);
    }

    private void ApplyFilter(string filterText)
    {
        var hasFilter = !string.IsNullOrWhiteSpace(filterText);
        var filter = filterText.Trim();

        foreach (var root in RootNodes)
        {
            ApplyFilterToNode(root, filter, hasFilter);
        }
    }

    private bool ApplyFilterToNode(SolutionTreeNode node, string filter, bool hasFilter)
    {
        if (!hasFilter)
        {
            node.IsVisible = true;
            foreach (var child in node.Children)
                ApplyFilterToNode(child, filter, hasFilter);
            return true;
        }

        var isMatch = node.Name.Contains(filter, StringComparison.OrdinalIgnoreCase);

        var hasVisibleChild = false;
        foreach (var child in node.Children)
        {
            if (ApplyFilterToNode(child, filter, hasFilter))
                hasVisibleChild = true;
        }

        node.IsVisible = isMatch || hasVisibleChild;

        // Auto-expand to show matching descendants
        if (hasVisibleChild)
            node.IsExpanded = true;

        return node.IsVisible;
    }

    [RelayCommand]
    private void ClearFilter()
    {
        FilterText = string.Empty;
    }

    public event Func<SolutionTreeNode, Task>? RenameRequested;
    public event Func<SolutionTreeNode, Task>? AddFileRequested;
    public event Func<SolutionTreeNode, Task>? CreateDirectoryRequested;
    public event Func<SolutionTreeNode, Task>? DeleteRequested;
    public event Func<SolutionTreeNode, Task>? RemoveFromSolutionRequested;
    public event Func<SolutionTreeNode, Task>? AddExistingProjectRequested;
    public event Func<SolutionTreeNode, IReadOnlyList<SolutionTreeNode>, ClipboardOperation, Task>? PasteRequested;

    [RelayCommand]
    private void Copy()
    {
        if (SelectedNodes.Count == 0) return;
        ClearCutState();
        ClipboardNodes = SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        ClipboardOperation = ClipboardOperation.Copy;
    }

    [RelayCommand]
    private void Cut()
    {
        if (SelectedNodes.Count == 0) return;
        ClearCutState();
        ClipboardNodes = SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        ClipboardOperation = ClipboardOperation.Cut;
        foreach (var node in ClipboardNodes)
            node.IsCut = true;
    }

    [RelayCommand]
    private async Task Paste(SolutionTreeNode? targetNode)
    {
        if (targetNode is null || !targetNode.CanAddItems) return;
        if (!CanPaste) return;
        if (PasteRequested is not null)
            await PasteRequested(targetNode, ClipboardNodes, ClipboardOperation);
    }

    public void ClearClipboard()
    {
        ClearCutState();
        ClipboardNodes = [];
        ClipboardOperation = ClipboardOperation.None;
    }

    private void ClearCutState()
    {
        foreach (var node in ClipboardNodes)
            node.IsCut = false;
    }

    [RelayCommand]
    private void RevealInFileManager(SolutionTreeNode? node)
    {
        if (node is null) return;

        // For files, highlight them in the file manager; for directories, just open them
        if (node.IsFile && !string.IsNullOrEmpty(node.FilePath))
        {
            RevealFileInFileManager(node.FilePath);
            return;
        }

        // For directories, use the path directly; for projects/solutions, get parent directory
        var path = node.IsDirectory
            ? node.FilePath
            : Path.GetDirectoryName(node.FilePath);

        if (string.IsNullOrEmpty(path)) return;

        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }

    private static void RevealFileInFileManager(string filePath)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start("explorer.exe", $"/select,\"{filePath}\"");
        }
        else if (OperatingSystem.IsMacOS())
        {
            Process.Start("open", $"-R \"{filePath}\"");
        }
        else if (OperatingSystem.IsLinux())
        {
            // Use freedesktop.org FileManager1 D-Bus interface
            var uri = new Uri(filePath).AbsoluteUri;
            Process.Start(new ProcessStartInfo
            {
                FileName = "dbus-send",
                Arguments = $"--session --dest=org.freedesktop.FileManager1 --type=method_call " +
                            $"/org/freedesktop/FileManager1 org.freedesktop.FileManager1.ShowItems " +
                            $"array:string:\"{uri}\" string:\"\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
    }

    [RelayCommand]
    private void EditProjectFile(SolutionTreeNode? node)
    {
        if (node?.Kind != SolutionNodeKind.Project || string.IsNullOrEmpty(node.FilePath)) return;
        _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    [RelayCommand]
    private async Task RenameFile(SolutionTreeNode? node)
    {
        if (node is null || !node.IsFile) return;
        if (RenameRequested is not null)
            await RenameRequested(node);
    }

    [RelayCommand]
    private async Task AddFile(SolutionTreeNode? node)
    {
        if (node is null || !node.CanAddItems) return;
        if (AddFileRequested is not null)
            await AddFileRequested(node);
    }

    [RelayCommand]
    private async Task CreateDirectory(SolutionTreeNode? node)
    {
        if (node is null || !node.CanAddItems) return;
        if (CreateDirectoryRequested is not null)
            await CreateDirectoryRequested(node);
    }

    [RelayCommand]
    private async Task Delete(SolutionTreeNode? node)
    {
        if (node is null || !node.CanDelete) return;
        if (DeleteRequested is not null)
            await DeleteRequested(node);
    }

    [RelayCommand]
    private async Task RemoveFromSolution(SolutionTreeNode? node)
    {
        if (node is null || !node.IsProject) return;
        if (RemoveFromSolutionRequested is not null)
            await RemoveFromSolutionRequested(node);
    }

    [RelayCommand]
    private async Task AddExistingProject(SolutionTreeNode? node)
    {
        if (node is null || !node.IsSolution) return;
        if (AddExistingProjectRequested is not null)
            await AddExistingProjectRequested(node);
    }

    public void RenameNode(SolutionTreeNode node, string newName, string newFilePath)
    {
        node.Name = newName;
        node.FilePath = newFilePath;
        if (node.IsFile)
            node.Kind = GetNodeKindFromExtension(newFilePath);
    }

    public static SolutionNodeKind GetNodeKindFromExtension(string filePath)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".cs" => SolutionNodeKind.CSharpFile,
            ".razor" or ".cshtml" => SolutionNodeKind.RazorFile,
            ".xaml" or ".axaml" => SolutionNodeKind.XamlFile,
            ".json" => SolutionNodeKind.JsonFile,
            ".xml" or ".csproj" or ".props" or ".targets" => SolutionNodeKind.XmlFile,
            _ => SolutionNodeKind.File
        };
    }

    public void RepositionNodeAlphabetically(SolutionTreeNode node)
    {
        if (node.Parent is not { } parent)
            return;

        parent.Children.Remove(node);
        var insertIndex = parent.Children
            .TakeWhile(c => string.Compare(c.Name, node.Name, StringComparison.OrdinalIgnoreCase) < 0)
            .Count();
        parent.Children.Insert(insertIndex, node);
    }

    public void AddChildNode(SolutionTreeNode parent, string name, string filePath, SolutionNodeKind kind)
    {
        var newNode = new SolutionTreeNode(name, filePath, kind, parent);
        parent.Children.Add(newNode);
        parent.IsExpanded = true;
    }

    public SolutionTreeNode CreatePlaceholderNode(SolutionTreeNode parent, string defaultName, SolutionNodeKind kind)
    {
        var parentPath = parent.IsProject
            ? Path.GetDirectoryName(parent.FilePath)!
            : parent.FilePath;
        var filePath = Path.Combine(parentPath, defaultName);

        var newNode = new SolutionTreeNode(defaultName, filePath, kind, parent) { IsNew = true };
        parent.Children.Insert(0, newNode);
        parent.IsExpanded = true;
        return newNode;
    }

    public void RemoveNode(SolutionTreeNode node)
    {
        node.Parent?.Children.Remove(node);
    }

    public async Task RemoveProjectFromSolutionAsync(SolutionTreeNode node)
    {
        if (!node.IsProject || node.ProjectId is null) return;

        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);
        RemoveNode(node);
    }

    public async Task AddProjectToSolutionAsync()
    {
        var projectPath = await _fileDialogService.OpenProjectFileAsync();
        if (string.IsNullOrEmpty(projectPath))
            return;

        await _solutionService.AddProjectToSolutionAsync(projectPath);
    }
}

public partial class SolutionTreeNode : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _editingName = string.Empty;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isVisible = true;

    [ObservableProperty]
    private bool _isNew;

    [ObservableProperty]
    private bool _isEditing;

    [ObservableProperty]
    private bool _hasValidationError;

    [ObservableProperty]
    private string _validationMessage = string.Empty;

    [ObservableProperty]
    private SolutionNodeKind _kind;

    [ObservableProperty]
    private bool _isCut;

    public string FilePath { get; set; }
    public SolutionTreeNode? Parent { get; }
    public Guid? ProjectId { get; }
    public ObservableCollection<SolutionTreeNode> Children { get; } = [];

    public bool IsFile => Kind is SolutionNodeKind.CSharpFile or SolutionNodeKind.RazorFile
        or SolutionNodeKind.XamlFile or SolutionNodeKind.JsonFile
        or SolutionNodeKind.XmlFile or SolutionNodeKind.File;

    public bool IsDirectory => Kind == SolutionNodeKind.Folder;

    public bool IsProject => Kind == SolutionNodeKind.Project;

    public bool IsSolution => Kind == SolutionNodeKind.Solution;

    public bool CanAddItems => IsDirectory || IsProject;

    public bool CanDelete => IsFile || IsDirectory;

    public SolutionTreeNode(string name, string filePath, SolutionNodeKind kind, SolutionTreeNode? parent, Guid? projectId = null)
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
        ValidationMessage = string.Empty;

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

        var newPath = Path.Combine(parentPath, name);

        if (IsNew || name != Name)
        {
            if (File.Exists(newPath) || Directory.Exists(newPath))
            {
                HasValidationError = true;
                ValidationMessage = IsDirectory ? "A folder with this name already exists" : "A file with this name already exists";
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

public enum ClipboardOperation { None, Copy, Cut }
