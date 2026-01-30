using System.ComponentModel;
using System.Diagnostics;
using System.IO.Abstractions;
using Avalonia.Threading;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Abstractions;
using DotPilot.Ui.Abstractions.Views;
using DotPilot.Ui.Models;

namespace DotPilot.Ui.Presenters;

public class SolutionExplorerPresenter : IPresenter<ISolutionExplorerView, SolutionExplorerModel>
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
    private readonly IFileSystem _fs;
    private readonly IMessenger _messenger;
    private readonly IProcessRunner _processRunner;

    public ISolutionExplorerView View { get; }
    public SolutionExplorerModel Model { get; }
    IView IPresenter.View => View;

    public SolutionExplorerPresenter(
        IViewFactory viewFactory,
        ISolutionService solutionService,
        IFileDialogService fileDialogService,
        IFileSystem fs,
        IMessenger messenger,
        IProcessRunner processRunner)
    {
        _solutionService = solutionService;
        _fileDialogService = fileDialogService;
        _fs = fs;
        _messenger = messenger;
        _processRunner = processRunner;

        Model = new SolutionExplorerModel();
        View = viewFactory.Create<ISolutionExplorerView>();
        View.DataContext = Model;
        View.Title = "Solution Explorer";
        View.Id = "SolutionExplorer";

        View.SelectionChanged += OnViewSelectionChanged;
        View.NodeDoubleClicked += OnViewNodeDoubleClicked;
        View.InlineEditCompleted += OnViewInlineEditCompleted;
        View.InlineEditCancelled += OnViewInlineEditCancelled;
        View.CopyRequested += OnViewCopyRequested;
        View.CutRequested += OnViewCutRequested;
        View.PasteRequested += OnViewPasteRequested;
        View.DeleteRequested += OnViewDeleteRequested;
        View.RenameRequested += OnViewRenameRequested;
        View.RevealInFileManagerRequested += OnViewRevealInFileManagerRequested;
        View.NewFileRequested += OnViewNewFileRequested;
        View.NewDirectoryRequested += OnViewNewDirectoryRequested;
        View.EditProjectFileRequested += OnViewEditProjectFileRequested;
        View.RemoveFromSolutionRequested += OnViewRemoveFromSolutionRequested;
        View.DeleteProjectRequested += OnViewDeleteProjectRequested;
        View.DeleteProjectsRequested += OnViewDeleteProjectsRequested;
        View.EditSolutionFileRequested += OnViewEditSolutionFileRequested;
        View.AddExistingProjectRequested += OnViewAddExistingProjectRequested;

        Model.PropertyChanged += OnModelPropertyChanged;

        messenger.Register<SolutionLoadingMessage>(this, OnSolutionLoading, ThreadOption.UIThread);
        messenger.Register<SolutionLoadedMessage>(this, OnSolutionOpened, ThreadOption.UIThread);
        messenger.Register<SolutionClosedMessage>(this, OnSolutionClosed, ThreadOption.UIThread);

        if (_solutionService.CurrentSolution is not null)
        {
            BuildTree(_solutionService.CurrentSolution);
        }
    }

    private void OnModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Model.FilterText))
        {
            ApplyFilter(Model.FilterText);
        }
    }

    private void OnSolutionLoading(SolutionLoadingMessage msg)
    {
        Model.IsLoading = true;
    }

    private void OnSolutionOpened(SolutionLoadedMessage msg)
    {
        Model.IsLoading = false;
        BuildTree(msg.Solution);
    }

    private void OnSolutionClosed(SolutionClosedMessage msg)
    {
        Model.IsLoading = false;
        Model.FilterText = string.Empty;
        Model.RootNodes.Clear();
    }

    private void BuildTree(SolutionInfo solution)
    {
        Model.RootNodes.Clear();

        var solutionNode = new SolutionTreeNodeModel(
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
        Model.RootNodes.Add(solutionNode);
    }

    private static SolutionTreeNodeModel BuildFolderNode(SolutionFolder folder, SolutionTreeNodeModel parent)
    {
        var folderNode = new SolutionTreeNodeModel(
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

    private static SolutionTreeNodeModel BuildProjectNode(ProjectInfo project, SolutionTreeNodeModel parent)
    {
        var projectNode = new SolutionTreeNodeModel(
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
            SolutionTreeNodeModel parentForDocs = projectNode;

            if (!string.IsNullOrEmpty(group.Key))
            {
                var folderPath = Path.Combine(projectDir, group.Key);
                var folderNode = new SolutionTreeNodeModel(
                    group.Key,
                    folderPath,
                    SolutionNodeKind.Folder,
                    projectNode);
                projectNode.Children.Add(folderNode);
                parentForDocs = folderNode;
            }

            foreach (var doc in group.OrderBy(d => d.Name))
            {
                var docNode = new SolutionTreeNodeModel(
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

    private void OnViewSelectionChanged(object? sender, IReadOnlyList<SolutionTreeNodeModel> selectedNodes)
    {
        Model.SelectedNodes = selectedNodes;
        Model.SelectedNode = selectedNodes.Count > 0 ? selectedNodes[0] : null;
    }

    private void OnViewNodeDoubleClicked(object? sender, SolutionTreeNodeModel node)
    {
        OpenFile(node);
    }

    private void OpenFile(SolutionTreeNodeModel node)
    {
        if (string.IsNullOrEmpty(node.FilePath)) return;

        if (node.IsFile)
        {
            _messenger.Send(new DocumentOpenedMessage(node.FilePath));
        }
    }

    private void ApplyFilter(string filterText)
    {
        var hasFilter = !string.IsNullOrWhiteSpace(filterText);
        var filter = filterText.Trim();

        foreach (var root in Model.RootNodes)
        {
            ApplyFilterToNode(root, filter, hasFilter);
        }
    }

    private static bool ApplyFilterToNode(SolutionTreeNodeModel node, string filter, bool hasFilter)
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

        if (hasVisibleChild)
            node.IsExpanded = true;

        return node.IsVisible;
    }

    private void OnViewCopyRequested(object? sender, EventArgs e)
    {
        PerformCopy();
    }

    private void OnViewCutRequested(object? sender, EventArgs e)
    {
        PerformCut();
    }

    private async void OnViewPasteRequested(object? sender, SolutionTreeNodeModel? targetNode)
    {
        if (targetNode is not null)
            await PerformPasteAsync(targetNode);
    }

    private async void OnViewDeleteRequested(object? sender, EventArgs e)
    {
        await PerformDeleteAsync();
    }

    private void OnViewRenameRequested(object? sender, EventArgs e)
    {
        PerformRename();
    }

    private void OnViewRevealInFileManagerRequested(object? sender, SolutionTreeNodeModel node)
        => RevealInFileManager(node);

    private void OnViewNewFileRequested(object? sender, SolutionTreeNodeModel node)
        => StartAddFile(node);

    private void OnViewNewDirectoryRequested(object? sender, SolutionTreeNodeModel node)
        => StartCreateDirectory(node);

    private void OnViewEditProjectFileRequested(object? sender, SolutionTreeNodeModel node)
        => EditProjectFile(node);

    private async void OnViewRemoveFromSolutionRequested(object? sender, SolutionTreeNodeModel node)
        => await StartRemoveFromSolutionAsync(node);

    private async void OnViewDeleteProjectRequested(object? sender, SolutionTreeNodeModel node)
        => await StartDeleteProjectAsync(node);

    private async void OnViewDeleteProjectsRequested(object? sender, IReadOnlyList<SolutionTreeNodeModel> nodes)
        => await StartDeleteProjectsAsync(nodes);

    private void OnViewEditSolutionFileRequested(object? sender, SolutionTreeNodeModel node)
        => EditSolutionFile(node);

    private async void OnViewAddExistingProjectRequested(object? sender, EventArgs e)
        => await StartAddExistingProjectAsync();

    public void PerformCopy()
    {
        if (Model.SelectedNodes.Count == 0) return;
        ClearCutState();
        Model.ClipboardNodes = Model.SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        Model.ClipboardOperation = ClipboardOperation.Copy;
    }

    public void PerformCut()
    {
        if (Model.SelectedNodes.Count == 0) return;
        ClearCutState();
        Model.ClipboardNodes = Model.SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        Model.ClipboardOperation = ClipboardOperation.Cut;
        foreach (var node in Model.ClipboardNodes)
            node.IsCut = true;
    }

    public async Task PerformPasteAsync(SolutionTreeNodeModel targetNode)
    {
        if (!targetNode.CanAddItems) return;
        if (!Model.CanPaste) return;

        var validNodes = GetValidPasteSources(targetNode, Model.ClipboardNodes);
        if (validNodes.Count == 0)
        {
            ClearClipboard();
            return;
        }

        var conflicts = GetPasteConflicts(targetNode, validNodes);
        if (conflicts.Count > 0)
        {
            var conflictNames = conflicts.Select(c => c.Name).ToList();
            var choice = await View.ConfirmOverwriteAsync(conflictNames);
            if (choice == OverwriteChoice.Cancel)
                return;
        }

        PasteItems(targetNode, validNodes, Model.ClipboardOperation);
    }

    public void ClearClipboard()
    {
        ClearCutState();
        Model.ClipboardNodes = [];
        Model.ClipboardOperation = ClipboardOperation.None;
    }

    private void ClearCutState()
    {
        foreach (var node in Model.ClipboardNodes)
            node.IsCut = false;
    }

    public IReadOnlyList<SolutionTreeNodeModel> GetPasteConflicts(
        SolutionTreeNodeModel targetNode,
        IReadOnlyList<SolutionTreeNodeModel> sourceNodes)
    {
        var targetPath = targetNode.IsProject
            ? Path.GetDirectoryName(targetNode.FilePath)!
            : targetNode.FilePath;

        return sourceNodes
            .Where(n => IsValidPasteSource(n, targetPath))
            .Where(n =>
            {
                var destPath = Path.Combine(targetPath, n.Name);
                return _fs.File.Exists(destPath) || _fs.Directory.Exists(destPath);
            })
            .ToList();
    }

    public IReadOnlyList<SolutionTreeNodeModel> GetValidPasteSources(
        SolutionTreeNodeModel targetNode,
        IReadOnlyList<SolutionTreeNodeModel> sourceNodes)
    {
        var targetPath = targetNode.IsProject
            ? Path.GetDirectoryName(targetNode.FilePath)!
            : targetNode.FilePath;

        return sourceNodes
            .Where(n => IsValidPasteSource(n, targetPath))
            .ToList();
    }

    private bool IsValidPasteSource(SolutionTreeNodeModel node, string targetPath)
    {
        var sourceExists = node.IsFile
            ? _fs.File.Exists(node.FilePath)
            : _fs.Directory.Exists(node.FilePath);

        if (!sourceExists)
            return false;

        if (node.IsDirectory && targetPath.StartsWith(node.FilePath, StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }

    public void PasteItems(
        SolutionTreeNodeModel targetNode,
        IReadOnlyList<SolutionTreeNodeModel> sourceNodes,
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
                var existingNode = targetNode.Children.FirstOrDefault(c =>
                    c.Name.Equals(destName, StringComparison.OrdinalIgnoreCase));
                if (existingNode is not null)
                    RemoveNode(existingNode);

                if (sourceNode.IsFile)
                {
                    if (_fs.File.Exists(destPath))
                        _fs.File.Delete(destPath);

                    if (operation == ClipboardOperation.Cut)
                    {
                        _fs.File.Move(sourceNode.FilePath, destPath);
                        RemoveNode(sourceNode);
                    }
                    else
                    {
                        _fs.File.Copy(sourceNode.FilePath, destPath, overwrite: false);
                    }
                }
                else if (sourceNode.IsDirectory)
                {
                    if (_fs.Directory.Exists(destPath))
                        _fs.Directory.Delete(destPath, recursive: true);

                    if (operation == ClipboardOperation.Cut)
                    {
                        _fs.Directory.Move(sourceNode.FilePath, destPath);
                        RemoveNode(sourceNode);
                    }
                    else
                    {
                        CopyDirectory(sourceNode.FilePath, destPath);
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
                Debug.WriteLine($"Paste error: {ex.Message}");
            }
        }

        if (operation == ClipboardOperation.Cut)
            ClearClipboard();
    }

    private async Task PerformDeleteAsync()
    {
        var projectNodes = Model.SelectedNodes.Where(n => n.IsProject).ToList();
        var deletableNodes = Model.SelectedNodes.Where(n => n.CanDelete).ToList();

        if (projectNodes.Count == 0 && deletableNodes.Count == 0)
            return;

        if (projectNodes.Count > 0)
        {
            var confirmed = projectNodes.Count == 1
                ? await View.ConfirmDeleteAsync(projectNodes[0].Name, isProject: true)
                : await View.ConfirmDeleteMultipleAsync(projectNodes.Count, areProjects: true);

            if (confirmed)
            {
                await DeleteProjectsAsync(projectNodes);
            }
        }

        if (deletableNodes.Count > 0)
        {
            var confirmed = deletableNodes.Count == 1
                ? await View.ConfirmDeleteAsync(deletableNodes[0].Name)
                : await View.ConfirmDeleteMultipleAsync(deletableNodes.Count);

            if (confirmed)
            {
                DeleteItems(deletableNodes);
            }
        }
    }

    private void PerformRename()
    {
        if (Model.SelectedNodes.Count != 1) return;

        var node = Model.SelectedNodes[0];
        if (node.IsFile)
        {
            View.StartInlineEdit(node, InlineEditMode.RenameFile);
        }
        else if (node.IsProject)
        {
            View.StartInlineEdit(node, InlineEditMode.RenameProject);
        }
    }

    public void RevealInFileManager(SolutionTreeNodeModel node)
    {
        var path = node.IsFile || node.IsDirectory
            ? node.FilePath
            : Path.GetDirectoryName(node.FilePath);

        if (!string.IsNullOrEmpty(path))
            _processRunner.RevealInFileManager(path);
    }

    public void EditProjectFile(SolutionTreeNodeModel node)
    {
        if (node.Kind != SolutionNodeKind.Project || string.IsNullOrEmpty(node.FilePath)) return;
        _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    public void EditSolutionFile(SolutionTreeNodeModel node)
    {
        if (string.IsNullOrEmpty(node.FilePath)) return;
        _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    public void StartAddFile(SolutionTreeNodeModel node)
    {
        if (!node.CanAddItems) return;
        var newNode = CreatePlaceholderNode(node, "NewFile.cs", SolutionNodeKind.CSharpFile);
        View.StartInlineEdit(newNode, InlineEditMode.NewFile);
    }

    public void StartCreateDirectory(SolutionTreeNodeModel node)
    {
        if (!node.CanAddItems) return;
        var newNode = CreatePlaceholderNode(node, "NewFolder", SolutionNodeKind.Folder);
        View.StartInlineEdit(newNode, InlineEditMode.NewDirectory);
    }

    public async Task StartDeleteAsync(SolutionTreeNodeModel node)
    {
        if (!node.CanDelete) return;
        var confirmed = await View.ConfirmDeleteAsync(node.Name);
        if (confirmed)
            DeleteItem(node);
    }

    public async Task StartRemoveFromSolutionAsync(SolutionTreeNodeModel node)
    {
        if (!node.IsProject) return;
        var confirmed = await View.ConfirmDeleteAsync(node.Name, isProject: false);
        if (confirmed)
            await RemoveProjectFromSolutionAsync(node);
    }

    public async Task StartDeleteProjectAsync(SolutionTreeNodeModel node)
    {
        if (!node.IsProject) return;
        var confirmed = await View.ConfirmDeleteAsync(node.Name, isProject: true);
        if (confirmed)
            await DeleteProjectAsync(node);
    }

    public async Task StartDeleteProjectsAsync(IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count == 0) return;
        var confirmed = await View.ConfirmDeleteMultipleAsync(projectNodes.Count, areProjects: true);
        if (confirmed)
            await DeleteProjectsAsync(projectNodes);
    }

    public async Task StartAddExistingProjectAsync()
    {
        await AddProjectToSolutionAsync();
    }

    private void OnViewInlineEditCompleted(object? sender, InlineEditCompletedEventArgs e)
    {
        switch (e.Mode)
        {
            case InlineEditMode.NewFile:
                CreateNewFile(e.Node, e.NewName);
                break;
            case InlineEditMode.NewDirectory:
                CreateNewDirectory(e.Node, e.NewName);
                break;
            case InlineEditMode.RenameFile:
                RenameFile(e.Node, e.NewName);
                break;
            case InlineEditMode.RenameProject:
                _ = RenameProjectAsync(e.Node, e.NewName);
                break;
        }
    }

    private void OnViewInlineEditCancelled(object? sender, SolutionTreeNodeModel node)
    {
        if (node.IsNew)
            RemoveNode(node);
    }

    public void RenameNode(SolutionTreeNodeModel node, string newName, string newFilePath)
    {
        node.Name = newName;
        node.FilePath = newFilePath;
        if (node.IsFile)
            node.Kind = GetNodeKindFromExtension(newFilePath);
    }

    public void RepositionNodeAlphabetically(SolutionTreeNodeModel node)
    {
        if (node.Parent is not { } parent)
            return;

        parent.Children.Remove(node);
        var insertIndex = parent.Children
            .TakeWhile(c => string.Compare(c.Name, node.Name, StringComparison.OrdinalIgnoreCase) < 0)
            .Count();
        parent.Children.Insert(insertIndex, node);
    }

    public void AddChildNode(SolutionTreeNodeModel parent, string name, string filePath, SolutionNodeKind kind)
    {
        var newNode = new SolutionTreeNodeModel(name, filePath, kind, parent);
        parent.Children.Add(newNode);
        parent.IsExpanded = true;
    }

    public SolutionTreeNodeModel CreatePlaceholderNode(SolutionTreeNodeModel parent, string defaultName, SolutionNodeKind kind)
    {
        var parentPath = parent.IsProject
            ? Path.GetDirectoryName(parent.FilePath)!
            : parent.FilePath;
        var filePath = Path.Combine(parentPath, defaultName);

        var newNode = new SolutionTreeNodeModel(defaultName, filePath, kind, parent) { IsNew = true };
        parent.Children.Insert(0, newNode);
        parent.IsExpanded = true;
        return newNode;
    }

    public void RemoveNode(SolutionTreeNodeModel node)
    {
        node.Parent?.Children.Remove(node);
    }

    public async Task RemoveProjectFromSolutionAsync(SolutionTreeNodeModel node)
    {
        if (!node.IsProject || node.ProjectId is null) return;

        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);
        RemoveNode(node);
    }

    public async Task DeleteProjectAsync(SolutionTreeNodeModel node)
    {
        if (!node.IsProject || node.ProjectId is null) return;

        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);

        var projectDir = Path.GetDirectoryName(node.FilePath);
        if (!string.IsNullOrEmpty(projectDir) && _fs.Directory.Exists(projectDir))
            _fs.Directory.Delete(projectDir, recursive: true);

        RemoveNode(node);
    }

    public async Task DeleteProjectsAsync(IReadOnlyList<SolutionTreeNodeModel> nodes)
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

    public bool CreateNewFile(SolutionTreeNodeModel node, string name)
    {
        var parentPath = Path.GetDirectoryName(node.FilePath)!;
        var newPath = Path.Combine(parentPath, name);

        if (_fs.File.Exists(newPath) || _fs.Directory.Exists(newPath))
            return false;

        _fs.File.WriteAllText(newPath, string.Empty);
        node.IsNew = false;
        RenameNode(node, name, newPath);
        RepositionNodeAlphabetically(node);
        Model.SelectedNode = node;
        View.SelectNode(node);
        View.FocusNode(node);
        return true;
    }

    public bool CreateNewDirectory(SolutionTreeNodeModel node, string name)
    {
        var parentPath = Path.GetDirectoryName(node.FilePath)!;
        var newPath = Path.Combine(parentPath, name);

        if (_fs.File.Exists(newPath) || _fs.Directory.Exists(newPath))
            return false;

        _fs.Directory.CreateDirectory(newPath);
        node.IsNew = false;
        RenameNode(node, name, newPath);
        RepositionNodeAlphabetically(node);
        Model.SelectedNode = node;
        View.SelectNode(node);
        View.FocusNode(node);
        return true;
    }

    public bool RenameFile(SolutionTreeNodeModel node, string newName)
    {
        if (newName == node.Name)
            return true;

        var directory = Path.GetDirectoryName(node.FilePath);
        var newPath = Path.Combine(directory!, newName);

        if (_fs.File.Exists(newPath))
            return false;

        _fs.File.Move(node.FilePath, newPath);
        RenameNode(node, newName, newPath);
        return true;
    }

    public async Task<bool> RenameProjectAsync(SolutionTreeNodeModel node, string newName)
    {
        if (!node.IsProject || node.ProjectId is null)
            return false;

        if (newName == node.Name)
            return true;

        await _solutionService.RenameProjectAsync(node.ProjectId.Value, newName);
        return true;
    }

    public void DeleteItem(SolutionTreeNodeModel node)
    {
        if (node.IsFile && _fs.File.Exists(node.FilePath))
            _fs.File.Delete(node.FilePath);
        else if (node.IsDirectory && _fs.Directory.Exists(node.FilePath))
            _fs.Directory.Delete(node.FilePath, recursive: true);

        RemoveNode(node);
    }

    public void DeleteItems(IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        var sortedNodes = nodes.OrderByDescending(GetNodeDepth).ToList();

        foreach (var node in sortedNodes)
        {
            if (node.IsFile && _fs.File.Exists(node.FilePath))
                _fs.File.Delete(node.FilePath);
            else if (node.IsDirectory && _fs.Directory.Exists(node.FilePath))
                _fs.Directory.Delete(node.FilePath, recursive: true);

            RemoveNode(node);
        }
    }

    private static int GetNodeDepth(SolutionTreeNodeModel node)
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

    public bool ItemExists(string path) =>
        _fs.File.Exists(path) || _fs.Directory.Exists(path);

    private void CopyDirectory(string source, string destination)
    {
        _fs.Directory.CreateDirectory(destination);

        foreach (var file in _fs.Directory.GetFiles(source))
            _fs.File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));

        foreach (var dir in _fs.Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }
}
