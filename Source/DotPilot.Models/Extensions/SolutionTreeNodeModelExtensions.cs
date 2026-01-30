namespace DotPilot.Models.Extensions;

public static class SolutionTreeNodeModelExtensions
{
    extension(SolutionTreeNodeModel node)
    {
        public bool IsFile => node.Kind is SolutionNodeKind.CSharpFile or SolutionNodeKind.RazorFile
            or SolutionNodeKind.XamlFile or SolutionNodeKind.JsonFile
            or SolutionNodeKind.XmlFile or SolutionNodeKind.File;

        public bool IsDirectory => node.Kind == SolutionNodeKind.Folder;
        public bool IsProject => node.Kind == SolutionNodeKind.Project;
        public bool IsSolution => node.Kind == SolutionNodeKind.Solution;
        public bool CanAddItems => node.IsDirectory || node.IsProject;
        public bool CanDelete => node.IsFile || node.IsDirectory;
    }

    public static void Remove(this SolutionTreeNodeModel node) =>
        node.Parent?.Children.Remove(node);

    public static void RepositionAlphabetically(this SolutionTreeNodeModel node)
    {
        if (node.Parent is not { } parent) return;
        parent.Children.Remove(node);
        var index = parent.Children
            .TakeWhile(c => string.Compare(c.Name, node.Name, StringComparison.OrdinalIgnoreCase) < 0)
            .Count();
        parent.Children.Insert(index, node);
    }

    public static SolutionTreeNodeModel AddChild(
        this SolutionTreeNodeModel parent,
        string name,
        string filePath,
        SolutionNodeKind kind)
    {
        var node = new SolutionTreeNodeModel(name, filePath, kind, parent);
        parent.Children.Add(node);
        parent.IsExpanded = true;
        return node;
    }

    public static SolutionTreeNodeModel AddPlaceholder(
        this SolutionTreeNodeModel parent,
        string defaultName,
        string parentPath,
        SolutionNodeKind kind)
    {
        var filePath = Path.Combine(parentPath, defaultName);
        var node = new SolutionTreeNodeModel(defaultName, filePath, kind, parent) { IsNew = true };
        parent.Children.Insert(0, node);
        parent.IsExpanded = true;
        return node;
    }

    public static void Rename(
        this SolutionTreeNodeModel node,
        string newName,
        string newFilePath,
        Func<string, SolutionNodeKind> getKindFromExtension)
    {
        node.Name = newName;
        node.FilePath = newFilePath;
        if (node.IsFile)
            node.Kind = getKindFromExtension(newFilePath);
    }

    public static int GetDepth(this SolutionTreeNodeModel node)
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

    public static bool ApplyFilter(this SolutionTreeNodeModel node, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            node.IsVisible = true;
            foreach (var child in node.Children)
                child.ApplyFilter(filter);
            return true;
        }

        var isMatch = node.Name.Contains(filter, StringComparison.OrdinalIgnoreCase);

        var hasVisibleChild = false;
        foreach (var child in node.Children)
        {
            if (child.ApplyFilter(filter))
                hasVisibleChild = true;
        }

        node.IsVisible = isMatch || hasVisibleChild;

        if (hasVisibleChild)
            node.IsExpanded = true;

        return node.IsVisible;
    }
}
