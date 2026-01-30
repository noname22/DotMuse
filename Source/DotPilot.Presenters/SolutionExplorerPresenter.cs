using System.ComponentModel;
using System.Diagnostics;
using System.IO.Abstractions;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Messaging;
using DotPilot.Models;
using DotPilot.Models.Extensions;
using DotPilot.Abstractions.Views;

namespace DotPilot.Presenters;

public class SolutionExplorerPresenter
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
    private readonly ISolutionExplorerView _view;
    private readonly SolutionExplorerModel _model;

    public SolutionExplorerPresenter(
        ISolutionExplorerView view,
        ISolutionService solutionService,
        IFileDialogService fileDialogService,
        IFileSystem fs,
        IMessenger messenger,
        IProcessRunner processRunner,
        SolutionExplorerModel model)
    {
        _solutionService = solutionService;
        _fileDialogService = fileDialogService;
        _fs = fs;
        _messenger = messenger;
        _processRunner = processRunner;

        _model = model;
        _view = view;
        _view.DataContext = _model;
        _view.Title = "Solution Explorer";
        _view.Id = "SolutionExplorer";

        _view.SelectionChanged += OnViewSelectionChanged;
        _view.NodeDoubleClicked += OnViewNodeDoubleClicked;
        _view.InlineEditCompleted += OnViewInlineEditCompleted;
        _view.InlineEditCancelled += OnViewInlineEditCancelled;
        _view.EditingNameChanged += OnViewEditingNameChanged;
        _view.CopyRequested += OnViewCopyRequested;
        _view.CutRequested += OnViewCutRequested;
        _view.PasteRequested += OnViewPasteRequested;
        _view.DeleteRequested += OnViewDeleteRequested;
        _view.RenameRequested += OnViewRenameRequested;
        _view.RevealInFileManagerRequested += OnViewRevealInFileManagerRequested;
        _view.NewFileRequested += OnViewNewFileRequested;
        _view.NewDirectoryRequested += OnViewNewDirectoryRequested;
        _view.EditProjectFileRequested += OnViewEditProjectFileRequested;
        _view.RemoveFromSolutionRequested += OnViewRemoveFromSolutionRequested;
        _view.DeleteProjectRequested += OnViewDeleteProjectRequested;
        _view.DeleteProjectsRequested += OnViewDeleteProjectsRequested;
        _view.EditSolutionFileRequested += OnViewEditSolutionFileRequested;
        _view.AddExistingProjectRequested += OnViewAddExistingProjectRequested;

        _model.PropertyChanged += OnModelPropertyChanged;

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
        if (e.PropertyName == nameof(SolutionExplorerModel.FilterText))
        {
            foreach (var root in _model.RootNodes)
                root.ApplyFilter(_model.FilterText.Trim());
        }
        else if (e.PropertyName is nameof(SolutionExplorerModel.ClipboardOperation) or nameof(SolutionExplorerModel.ClipboardNodes))
        {
            UpdateCanPaste();
        }
    }

    private void UpdateCanPaste() => _model.CanPaste = _model.ClipboardOperation != ClipboardOperation.None && _model.ClipboardNodes.Count > 0;

    private void OnSolutionLoading(SolutionLoadingMessage msg) => _model.IsLoading = true;

    private void OnSolutionOpened(SolutionLoadedMessage msg)
    {
        _model.IsLoading = false;
        BuildTree(msg.Solution);
    }

    private void OnSolutionClosed(SolutionClosedMessage msg)
    {
        _model.IsLoading = false;
        _model.FilterText = string.Empty;
        _model.RootNodes.Clear();
    }

    private void BuildTree(SolutionInfo solution)
    {
        _model.RootNodes.Clear();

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
        _model.RootNodes.Add(solutionNode);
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

    private static bool IsExcludedFolder(IReadOnlyList<string> folders) => folders.Any(ExcludedFolders.Contains);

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

    private static SolutionNodeKind GetNodeKindFromDocKind(DocumentKind kind) => kind switch
    {
        DocumentKind.CSharp => SolutionNodeKind.CSharpFile,
        DocumentKind.Razor => SolutionNodeKind.RazorFile,
        DocumentKind.Xaml => SolutionNodeKind.XamlFile,
        DocumentKind.Json => SolutionNodeKind.JsonFile,
        DocumentKind.Xml => SolutionNodeKind.XmlFile,
        _ => SolutionNodeKind.File
    };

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
        _model.SelectedNodes = selectedNodes;
        _model.SelectedNode = selectedNodes.Count > 0 ? selectedNodes[0] : null;
    }

    private void OnViewNodeDoubleClicked(object? sender, SolutionTreeNodeModel node)
    {
        if (string.IsNullOrEmpty(node.FilePath)) return;
        if (node.IsFile)
            _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    private void OnViewCopyRequested(object? sender, EventArgs e)
    {
        if (_model.SelectedNodes.Count == 0) return;
        ClearCutState();
        _model.ClipboardNodes = _model.SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        _model.ClipboardOperation = ClipboardOperation.Copy;
    }

    private void OnViewCutRequested(object? sender, EventArgs e)
    {
        if (_model.SelectedNodes.Count == 0) return;
        ClearCutState();
        _model.ClipboardNodes = _model.SelectedNodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        _model.ClipboardOperation = ClipboardOperation.Cut;
        foreach (var node in _model.ClipboardNodes)
            node.IsCut = true;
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
        if (_model.SelectedNodes.Count != 1) return;

        var node = _model.SelectedNodes[0];
        if (node.IsFile)
            _view.StartInlineEdit(node, InlineEditMode.RenameFile);
        else if (node.IsProject)
            _view.StartInlineEdit(node, InlineEditMode.RenameProject);
    }

    private void OnViewRevealInFileManagerRequested(object? sender, SolutionTreeNodeModel node)
    {
        var path = node.IsFile || node.IsDirectory
            ? node.FilePath
            : Path.GetDirectoryName(node.FilePath);

        if (!string.IsNullOrEmpty(path))
            _processRunner.RevealInFileManager(path);
    }

    private void OnViewNewFileRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (!node.CanAddItems) return;
        var parentPath = node.IsProject ? Path.GetDirectoryName(node.FilePath)! : node.FilePath;
        var newNode = node.AddPlaceholder("NewFile.cs", parentPath, SolutionNodeKind.CSharpFile);
        _view.StartInlineEdit(newNode, InlineEditMode.NewFile);
    }

    private void OnViewNewDirectoryRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (!node.CanAddItems) return;
        var parentPath = node.IsProject ? Path.GetDirectoryName(node.FilePath)! : node.FilePath;
        var newNode = node.AddPlaceholder("NewFolder", parentPath, SolutionNodeKind.Folder);
        _view.StartInlineEdit(newNode, InlineEditMode.NewDirectory);
    }

    private void OnViewEditProjectFileRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (node.Kind != SolutionNodeKind.Project || string.IsNullOrEmpty(node.FilePath)) return;
        _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    private async void OnViewRemoveFromSolutionRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (!node.IsProject || node.ProjectId is null) return;
        var confirmed = await _view.ConfirmDeleteAsync(node.Name, isProject: false);
        if (!confirmed) return;

        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);
        node.Remove();
    }

    private async void OnViewDeleteProjectRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (!node.IsProject) return;
        var confirmed = await _view.ConfirmDeleteAsync(node.Name, isProject: true);
        if (confirmed)
            await DeleteProjectAsync(node);
    }

    private async void OnViewDeleteProjectsRequested(object? sender, IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count == 0) return;
        var confirmed = await _view.ConfirmDeleteMultipleAsync(projectNodes.Count, areProjects: true);
        if (confirmed)
            await DeleteProjectsAsync(projectNodes);
    }

    private void OnViewEditSolutionFileRequested(object? sender, SolutionTreeNodeModel node)
    {
        if (string.IsNullOrEmpty(node.FilePath)) return;
        _messenger.Send(new DocumentOpenedMessage(node.FilePath));
    }

    private async void OnViewAddExistingProjectRequested(object? sender, EventArgs e)
    {
        var projectPath = await _fileDialogService.OpenProjectFileAsync();
        if (string.IsNullOrEmpty(projectPath)) return;
        await _solutionService.AddProjectToSolutionAsync(projectPath);
    }

    private async Task PerformPasteAsync(SolutionTreeNodeModel targetNode)
    {
        if (!targetNode.CanAddItems) return;
        if (!_model.CanPaste) return;

        var validNodes = GetValidPasteSources(targetNode, _model.ClipboardNodes);
        if (validNodes.Count == 0)
        {
            ClearClipboard();
            return;
        }

        var conflicts = GetPasteConflicts(targetNode, validNodes);
        if (conflicts.Count > 0)
        {
            var conflictNames = conflicts.Select(c => c.Name).ToList();
            var choice = await _view.ConfirmOverwriteAsync(conflictNames);
            if (choice == OverwriteChoice.Cancel)
                return;
        }

        PasteItems(targetNode, validNodes, _model.ClipboardOperation);
    }

    private void ClearClipboard()
    {
        ClearCutState();
        _model.ClipboardNodes = [];
        _model.ClipboardOperation = ClipboardOperation.None;
    }

    private void ClearCutState()
    {
        foreach (var node in _model.ClipboardNodes)
            node.IsCut = false;
    }

    private IReadOnlyList<SolutionTreeNodeModel> GetPasteConflicts(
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

    private IReadOnlyList<SolutionTreeNodeModel> GetValidPasteSources(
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

    private void PasteItems(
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
                existingNode?.Remove();

                if (sourceNode.IsFile)
                {
                    if (_fs.File.Exists(destPath))
                        _fs.File.Delete(destPath);

                    if (operation == ClipboardOperation.Cut)
                    {
                        _fs.File.Move(sourceNode.FilePath, destPath);
                        sourceNode.Remove();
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
                        sourceNode.Remove();
                    }
                    else
                    {
                        CopyDirectory(sourceNode.FilePath, destPath);
                    }
                }

                var kind = sourceNode.IsDirectory
                    ? SolutionNodeKind.Folder
                    : GetNodeKindFromExtension(destPath);
                var newNode = targetNode.AddChild(destName, destPath, kind);
                newNode.RepositionAlphabetically();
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
        var projectNodes = _model.SelectedNodes.Where(n => n.IsProject).ToList();
        var deletableNodes = _model.SelectedNodes.Where(n => n.CanDelete).ToList();

        if (projectNodes.Count == 0 && deletableNodes.Count == 0)
            return;

        if (projectNodes.Count > 0)
        {
            var confirmed = projectNodes.Count == 1
                ? await _view.ConfirmDeleteAsync(projectNodes[0].Name, isProject: true)
                : await _view.ConfirmDeleteMultipleAsync(projectNodes.Count, areProjects: true);

            if (confirmed)
            {
                await DeleteProjectsAsync(projectNodes);
            }
        }

        if (deletableNodes.Count > 0)
        {
            var confirmed = deletableNodes.Count == 1
                ? await _view.ConfirmDeleteAsync(deletableNodes[0].Name)
                : await _view.ConfirmDeleteMultipleAsync(deletableNodes.Count);

            if (confirmed)
            {
                DeleteItems(deletableNodes);
            }
        }
    }

    private async void OnViewInlineEditCompleted(object? sender, InlineEditCompletedEventArgs e)
    {
        var node = e.Node;
        var name = e.NewName;

        switch (e.Mode)
        {
            case InlineEditMode.NewFile:
            {
                var parentPath = Path.GetDirectoryName(node.FilePath)!;
                var newPath = Path.Combine(parentPath, name);
                if (_fs.File.Exists(newPath) || _fs.Directory.Exists(newPath)) return;

                await _fs.File.WriteAllTextAsync(newPath, string.Empty);
                node.IsNew = false;
                node.Rename(name, newPath, GetNodeKindFromExtension);
                node.RepositionAlphabetically();
                _model.SelectedNode = node;
                _view.SelectNode(node);
                _view.FocusNode(node);
                break;
            }
            case InlineEditMode.NewDirectory:
            {
                var parentPath = Path.GetDirectoryName(node.FilePath)!;
                var newPath = Path.Combine(parentPath, name);
                if (_fs.File.Exists(newPath) || _fs.Directory.Exists(newPath)) return;

                _fs.Directory.CreateDirectory(newPath);
                node.IsNew = false;
                node.Rename(name, newPath, GetNodeKindFromExtension);
                node.RepositionAlphabetically();
                _model.SelectedNode = node;
                _view.SelectNode(node);
                _view.FocusNode(node);
                break;
            }
            case InlineEditMode.RenameFile:
            {
                if (name == node.Name) return;
                var directory = Path.GetDirectoryName(node.FilePath);
                var newPath = Path.Combine(directory!, name);
                if (_fs.File.Exists(newPath)) return;

                _fs.File.Move(node.FilePath, newPath);
                node.Rename(name, newPath, GetNodeKindFromExtension);
                break;
            }
            case InlineEditMode.RenameProject:
            {
                if (!node.IsProject || node.ProjectId is null) return;
                if (name == node.Name) return;
                await _solutionService.RenameProjectAsync(node.ProjectId.Value, name);
                break;
            }
        }
    }

    private void OnViewInlineEditCancelled(object? sender, SolutionTreeNodeModel node)
    {
        if (node.IsNew)
            node.Remove();
    }

    private void OnViewEditingNameChanged(object? sender, EditingNameChangedEventArgs e)
    {
        var node = e.Node;
        node.HasValidationError = false;
        node.ValidationMessage = null;

        var name = e.CurrentText.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            node.HasValidationError = true;
            node.ValidationMessage = "Name cannot be empty";
            return;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        if (name.IndexOfAny(invalidChars) >= 0)
        {
            node.HasValidationError = true;
            node.ValidationMessage = "Name contains invalid characters";
            return;
        }

        if (node.IsNew || name != node.Name)
        {
            if (node.IsProject)
            {
                var projectDir = Path.GetDirectoryName(node.FilePath)!;
                var projectParentDir = Path.GetDirectoryName(projectDir)!;
                var newProjectDir = Path.Combine(projectParentDir, name);
                if (_fs.Directory.Exists(newProjectDir))
                {
                    node.HasValidationError = true;
                    node.ValidationMessage = "A project with this name already exists";
                }
            }
            else
            {
                var parentPath = node.Parent?.IsProject == true
                    ? Path.GetDirectoryName(node.Parent.FilePath)!
                    : node.Parent?.FilePath ?? string.Empty;
                var newPath = Path.Combine(parentPath, name);
                if (_fs.File.Exists(newPath) || _fs.Directory.Exists(newPath))
                {
                    node.HasValidationError = true;
                    node.ValidationMessage = node.IsDirectory ? "A folder with this name already exists" : "A file with this name already exists";
                }
            }
        }
    }

    private async Task DeleteProjectAsync(SolutionTreeNodeModel node)
    {
        if (!node.IsProject || node.ProjectId is null) return;

        await _solutionService.RemoveProjectFromSolutionAsync(node.ProjectId.Value);

        var projectDir = Path.GetDirectoryName(node.FilePath);
        if (!string.IsNullOrEmpty(projectDir) && _fs.Directory.Exists(projectDir))
            _fs.Directory.Delete(projectDir, recursive: true);

        node.Remove();
    }

    private async Task DeleteProjectsAsync(IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        foreach (var node in nodes.Where(n => n.IsProject && n.ProjectId.HasValue))
            await DeleteProjectAsync(node);
    }

    private void DeleteItems(IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        foreach (var node in nodes.OrderByDescending(n => n.GetDepth()))
        {
            if (node.IsFile && _fs.File.Exists(node.FilePath))
                _fs.File.Delete(node.FilePath);
            else if (node.IsDirectory && _fs.Directory.Exists(node.FilePath))
                _fs.Directory.Delete(node.FilePath, recursive: true);

            node.Remove();
        }
    }

    private void CopyDirectory(string source, string destination)
    {
        _fs.Directory.CreateDirectory(destination);

        foreach (var file in _fs.Directory.GetFiles(source))
            _fs.File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));

        foreach (var dir in _fs.Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }
}
