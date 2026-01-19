using System.Collections.ObjectModel;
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
    private readonly IMessenger _messenger;

    [ObservableProperty]
    private ObservableCollection<SolutionTreeNode> _rootNodes = [];

    [ObservableProperty]
    private SolutionTreeNode? _selectedNode;

    [ObservableProperty]
    private string _filterText = string.Empty;

    public SolutionExplorerToolViewModel(ISolutionService solutionService, IMessenger messenger)
    {
        _solutionService = solutionService;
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

        foreach (var folder in solution.Folders)
        {
            var folderNode = BuildFolderNode(folder, solutionNode);
            solutionNode.Children.Add(folderNode);
        }

        foreach (var project in solution.Projects)
        {
            var projectNode = BuildProjectNode(project, solutionNode);
            solutionNode.Children.Add(projectNode);
        }

        RootNodes.Add(solutionNode);
    }

    private SolutionTreeNode BuildFolderNode(SolutionFolder folder, SolutionTreeNode parent)
    {
        var folderNode = new SolutionTreeNode(
            folder.Name,
            string.Empty,
            SolutionNodeKind.Folder,
            parent);

        foreach (var subFolder in folder.SubFolders)
        {
            var subFolderNode = BuildFolderNode(subFolder, folderNode);
            folderNode.Children.Add(subFolderNode);
        }

        foreach (var project in folder.Projects)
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
            parent);

        var documentsByFolder = project.Documents
            .Where(d => !IsExcludedFolder(d.Folders))
            .GroupBy(d => d.Folders.Count > 0 ? d.Folders[0] : string.Empty)
            .OrderBy(g => g.Key);

        foreach (var group in documentsByFolder)
        {
            SolutionTreeNode parentForDocs = projectNode;

            if (!string.IsNullOrEmpty(group.Key))
            {
                var folderNode = new SolutionTreeNode(
                    group.Key,
                    string.Empty,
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
}

public partial class SolutionTreeNode : ObservableObject
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isVisible = true;

    public string FilePath { get; }
    public SolutionNodeKind Kind { get; }
    public SolutionTreeNode? Parent { get; }
    public ObservableCollection<SolutionTreeNode> Children { get; } = [];

    public SolutionTreeNode(string name, string filePath, SolutionNodeKind kind, SolutionTreeNode? parent)
    {
        _name = name;
        FilePath = filePath;
        Kind = kind;
        Parent = parent;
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
