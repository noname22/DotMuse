using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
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
    private readonly IFileSystemService _fileSystemService;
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

    [ObservableProperty]
    private bool _isLoading;

    public bool CanPaste => ClipboardOperation != ClipboardOperation.None && ClipboardNodes.Count > 0;

    public SolutionExplorerToolViewModel(
        ISolutionService solutionService,
        IFileDialogService fileDialogService,
        IFileSystemService fileSystemService,
        IMessenger messenger)
    {
        _solutionService = solutionService;
        _fileDialogService = fileDialogService;
        _fileSystemService = fileSystemService;
        _messenger = messenger;

        _solutionService.SolutionLoading += OnSolutionLoading;
        _solutionService.SolutionOpened += OnSolutionOpened;
        _solutionService.SolutionClosed += OnSolutionClosed;

        if (_solutionService.CurrentSolution is not null)
        {
            BuildTree(_solutionService.CurrentSolution);
        }
    }

    private void OnSolutionLoading(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() => IsLoading = true);
    }

    private void OnSolutionOpened(object? sender, SolutionOpenedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsLoading = false;
            BuildTree(e.Solution);
        });
    }

    private void OnSolutionClosed(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsLoading = false;
            FilterText = string.Empty;
            RootNodes.Clear();
        });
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
    public event Func<SolutionTreeNode, Task>? RenameProjectRequested;
    public event Func<SolutionTreeNode, Task>? AddFileRequested;
    public event Func<SolutionTreeNode, Task>? CreateDirectoryRequested;
    public event Func<SolutionTreeNode, Task>? DeleteRequested;
    public event Func<SolutionTreeNode, Task>? RemoveFromSolutionRequested;
    public event Func<SolutionTreeNode, Task>? AddExistingProjectRequested;
    public event Func<SolutionTreeNode, IReadOnlyList<SolutionTreeNode>, ClipboardOperation, Task>? PasteRequested;
    public event Func<SolutionTreeNode, Task>? DeleteProjectRequested;
    public event Func<IReadOnlyList<SolutionTreeNode>, Task>? DeleteProjectsRequested;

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
    private void EditSolutionFile(SolutionTreeNode? node)
    {
        if (node is null) return;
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
    private async Task RenameProject(SolutionTreeNode? node)
    {
        if (node is null || !node.IsProject) return;
        if (RenameProjectRequested is not null)
            await RenameProjectRequested(node);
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
    private async Task DeleteProject(SolutionTreeNode? node)
    {
        if (node is null || !node.IsProject) return;
        if (DeleteProjectRequested is not null)
            await DeleteProjectRequested(node);
    }

    [RelayCommand]
    private async Task DeleteProjects(IReadOnlyList<SolutionTreeNode>? nodes)
    {
        if (nodes is null || nodes.Count == 0) return;
        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count == 0) return;
        if (DeleteProjectsRequested is not null)
            await DeleteProjectsRequested(projectNodes);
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

    public async Task DeleteProjectAsync(SolutionTreeNode node)
    {
        if (!node.IsProject || node.ProjectId is null) return;

        // Remove from solution file
        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);

        // Delete project directory from disk
        var projectDir = Path.GetDirectoryName(node.FilePath);
        if (!string.IsNullOrEmpty(projectDir) && _fileSystemService.DirectoryExists(projectDir))
            _fileSystemService.DeleteDirectory(projectDir, recursive: true);

        RemoveNode(node);
    }

    public async Task DeleteProjectsAsync(IReadOnlyList<SolutionTreeNode> nodes)
    {
        foreach (var node in nodes.Where(n => n.IsProject && n.ProjectId.HasValue))
            await DeleteProjectAsync(node);
    }

    public async Task AddProjectToSolutionAsync()
    {
        var projectPath = await _fileDialogService.OpenProjectFileAsync();
        if (string.IsNullOrEmpty(projectPath))
            return;

        await _solutionService.AddProjectToSolutionAsync(projectPath);
    }

    /// <summary>
    /// Creates a new file on disk and updates the tree. Called after inline edit is completed.
    /// Returns true if successful.
    /// </summary>
    public bool CreateNewFile(SolutionTreeNode node, string name)
    {
        var parentPath = Path.GetDirectoryName(node.FilePath)!;
        var newPath = Path.Combine(parentPath, name);

        if (_fileSystemService.FileExists(newPath) || _fileSystemService.DirectoryExists(newPath))
            return false;

        _fileSystemService.CreateEmptyFile(newPath);
        node.IsNew = false;
        RenameNode(node, name, newPath);
        RepositionNodeAlphabetically(node);
        SelectedNode = node;
        return true;
    }

    /// <summary>
    /// Creates a new directory on disk and updates the tree. Called after inline edit is completed.
    /// Returns true if successful.
    /// </summary>
    public bool CreateNewDirectory(SolutionTreeNode node, string name)
    {
        var parentPath = Path.GetDirectoryName(node.FilePath)!;
        var newPath = Path.Combine(parentPath, name);

        if (_fileSystemService.FileExists(newPath) || _fileSystemService.DirectoryExists(newPath))
            return false;

        _fileSystemService.CreateDirectory(newPath);
        node.IsNew = false;
        RenameNode(node, name, newPath);
        RepositionNodeAlphabetically(node);
        SelectedNode = node;
        return true;
    }

    /// <summary>
    /// Renames a file on disk and updates the tree.
    /// Returns true if successful.
    /// </summary>
    public bool RenameFile(SolutionTreeNode node, string newName)
    {
        if (newName == node.Name)
            return true;

        var directory = Path.GetDirectoryName(node.FilePath);
        var newPath = Path.Combine(directory!, newName);

        if (_fileSystemService.FileExists(newPath))
            return false;

        _fileSystemService.MoveFile(node.FilePath, newPath);
        RenameNode(node, newName, newPath);
        return true;
    }

    /// <summary>
    /// Renames a project using the solution service.
    /// The tree will be rebuilt when the solution reloads.
    /// </summary>
    public async Task<bool> RenameProjectAsync(SolutionTreeNode node, string newName)
    {
        if (!node.IsProject || node.ProjectId is null)
            return false;

        if (newName == node.Name)
            return true;

        await _solutionService.RenameProjectAsync(node.ProjectId.Value, newName);
        return true;
    }

    /// <summary>
    /// Deletes a single item from disk and removes it from the tree.
    /// Skips files/directories that no longer exist (e.g., already deleted with parent project).
    /// </summary>
    public void DeleteItem(SolutionTreeNode node)
    {
        if (node.IsFile && _fileSystemService.FileExists(node.FilePath))
            _fileSystemService.DeleteFile(node.FilePath);
        else if (node.IsDirectory && _fileSystemService.DirectoryExists(node.FilePath))
            _fileSystemService.DeleteDirectory(node.FilePath, recursive: true);

        RemoveNode(node);
    }

    /// <summary>
    /// Deletes multiple items from disk and removes them from the tree.
    /// Items are sorted by depth (deepest first) to avoid deleting parent before child.
    /// Skips files/directories that no longer exist (e.g., already deleted with parent project).
    /// </summary>
    public void DeleteItems(IReadOnlyList<SolutionTreeNode> nodes)
    {
        var sortedNodes = nodes.OrderByDescending(GetNodeDepth).ToList();

        foreach (var node in sortedNodes)
        {
            if (node.IsFile && _fileSystemService.FileExists(node.FilePath))
                _fileSystemService.DeleteFile(node.FilePath);
            else if (node.IsDirectory && _fileSystemService.DirectoryExists(node.FilePath))
                _fileSystemService.DeleteDirectory(node.FilePath, recursive: true);

            RemoveNode(node);
        }
    }

    private static int GetNodeDepth(SolutionTreeNode node)
    {
        var depth = 0;
        var current = node.Parent;
        while (current is not null)
        {
            depth++;
            current = current.Parent;
        }
        return depth;
    }

    /// <summary>
    /// Checks for conflicts when pasting items to a target directory.
    /// Returns a list of source nodes that would conflict with existing items.
    /// </summary>
    public IReadOnlyList<SolutionTreeNode> GetPasteConflicts(
        SolutionTreeNode targetNode,
        IReadOnlyList<SolutionTreeNode> sourceNodes)
    {
        var targetPath = targetNode.IsProject
            ? Path.GetDirectoryName(targetNode.FilePath)!
            : targetNode.FilePath;

        return sourceNodes
            .Where(n => IsValidPasteSource(n, targetPath))
            .Where(n =>
            {
                var destPath = Path.Combine(targetPath, n.Name);
                return _fileSystemService.FileExists(destPath) || _fileSystemService.DirectoryExists(destPath);
            })
            .ToList();
    }

    /// <summary>
    /// Filters source nodes to only those valid for pasting (exist on disk and not pasting directory into itself).
    /// </summary>
    public IReadOnlyList<SolutionTreeNode> GetValidPasteSources(
        SolutionTreeNode targetNode,
        IReadOnlyList<SolutionTreeNode> sourceNodes)
    {
        var targetPath = targetNode.IsProject
            ? Path.GetDirectoryName(targetNode.FilePath)!
            : targetNode.FilePath;

        return sourceNodes
            .Where(n => IsValidPasteSource(n, targetPath))
            .ToList();
    }

    private bool IsValidPasteSource(SolutionTreeNode node, string targetPath)
    {
        // Check if source exists on disk
        var sourceExists = node.IsFile
            ? _fileSystemService.FileExists(node.FilePath)
            : _fileSystemService.DirectoryExists(node.FilePath);

        if (!sourceExists)
            return false;

        // Prevent pasting directory into itself or its descendants
        if (node.IsDirectory && targetPath.StartsWith(node.FilePath, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    /// <summary>
    /// Performs the paste operation for valid source nodes.
    /// Called after conflict resolution (if any).
    /// </summary>
    public void PasteItems(
        SolutionTreeNode targetNode,
        IReadOnlyList<SolutionTreeNode> sourceNodes,
        ClipboardOperation operation)
    {
        var targetPath = targetNode.IsProject
            ? Path.GetDirectoryName(targetNode.FilePath)!
            : targetNode.FilePath;

        foreach (var sourceNode in sourceNodes)
        {
            var destName = sourceNode.Name;
            var destPath = Path.Combine(targetPath, destName);

            try
            {
                // Remove existing node from tree if overwriting
                var existingNode = targetNode.Children.FirstOrDefault(c =>
                    c.Name.Equals(destName, StringComparison.OrdinalIgnoreCase));
                if (existingNode is not null)
                    RemoveNode(existingNode);

                if (sourceNode.IsFile)
                {
                    if (_fileSystemService.FileExists(destPath))
                        _fileSystemService.DeleteFile(destPath);

                    if (operation == ClipboardOperation.Cut)
                    {
                        _fileSystemService.MoveFile(sourceNode.FilePath, destPath);
                        RemoveNode(sourceNode);
                    }
                    else
                    {
                        _fileSystemService.CopyFile(sourceNode.FilePath, destPath, overwrite: false);
                    }
                }
                else if (sourceNode.IsDirectory)
                {
                    if (_fileSystemService.DirectoryExists(destPath))
                        _fileSystemService.DeleteDirectory(destPath, recursive: true);

                    if (operation == ClipboardOperation.Cut)
                    {
                        _fileSystemService.MoveDirectory(sourceNode.FilePath, destPath);
                        RemoveNode(sourceNode);
                    }
                    else
                    {
                        _fileSystemService.CopyDirectory(sourceNode.FilePath, destPath);
                    }
                }

                var kind = sourceNode.IsDirectory
                    ? SolutionNodeKind.Folder
                    : GetNodeKindFromExtension(destPath);
                AddChildNode(targetNode, destName, destPath, kind);
                RepositionNodeAlphabetically(targetNode.Children[^1]);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Paste error: {ex.Message}");
            }
        }

        if (operation == ClipboardOperation.Cut)
            ClearClipboard();
    }

    /// <summary>
    /// Checks if a file or directory already exists at the given path.
    /// </summary>
    public bool ItemExists(string path) =>
        _fileSystemService.FileExists(path) || _fileSystemService.DirectoryExists(path);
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
    private string? _validationMessage;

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
                // For projects, check if a directory with that name already exists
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

public enum ClipboardOperation { None, Copy, Cut }
