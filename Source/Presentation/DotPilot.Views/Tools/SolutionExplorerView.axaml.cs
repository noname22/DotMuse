using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DotPilot.ViewModels.Tools;
using DotPilot.Views.Dialogs;

namespace DotPilot.Views.Tools;

public partial class SolutionExplorerView : UserControl
{
    private ContextMenu? _activeContextMenu;

    public SolutionExplorerView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
        DataContextChanged += OnDataContextChanged;
        SolutionTreeView.AddHandler(PointerPressedEvent, OnTreeViewPointerPressed, handledEventsToo: true);
        SolutionTreeView.AddHandler(TextBox.GotFocusEvent, OnTreeViewTextBoxGotFocus, RoutingStrategies.Bubble);
        SolutionTreeView.AddHandler(TextBox.LostFocusEvent, OnTreeViewTextBoxLostFocus, RoutingStrategies.Bubble);
        SolutionTreeView.AddHandler(KeyDownEvent, OnTreeViewKeyDownForEdit, RoutingStrategies.Tunnel);
        SolutionTreeView.KeyDown += OnTreeViewKeyDown;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
        {
            vm.RenameRequested += OnRenameRequested;
            vm.AddFileRequested += OnAddFileRequested;
            vm.CreateDirectoryRequested += OnCreateDirectoryRequested;
            vm.DeleteRequested += OnDeleteRequested;
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is SolutionExplorerToolViewModel viewModel &&
            viewModel.SelectedNode is not null)
        {
            viewModel.OpenFileCommand.Execute(viewModel.SelectedNode);
        }
    }

    private void OnTreeViewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            return;

        // Close any existing context menu
        _activeContextMenu?.Close();
        _activeContextMenu = null;

        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        // Find the TreeViewItem that was clicked
        var source = e.Source as Control;
        var treeViewItem = source?.FindAncestorOfType<TreeViewItem>();

        if (treeViewItem?.DataContext is SolutionTreeNode node)
        {
            _activeContextMenu = CreateContextMenu(node, vm);
            _activeContextMenu.Open(treeViewItem);
            e.Handled = true;
        }
    }

    private ContextMenu CreateContextMenu(SolutionTreeNode node, SolutionExplorerToolViewModel vm)
    {
        var menu = new ContextMenu();

        // Open in File Explorer - always available
        var openExplorerItem = new MenuItem { Header = "Open in File Explorer" };
        openExplorerItem.Click += (_, _) => vm.OpenInFileExplorerCommand.Execute(node);
        menu.Items.Add(openExplorerItem);

        // Rename - only for files
        if (node.IsFile)
        {
            var renameItem = new MenuItem { Header = "Rename" };
            renameItem.Click += (_, _) => vm.RenameFileCommand.Execute(node);
            menu.Items.Add(renameItem);
        }

        // New File / New Directory - for directories and projects
        if (node.CanAddItems)
        {
            menu.Items.Add(new Separator());

            var addFileItem = new MenuItem { Header = "New File" };
            addFileItem.Click += (_, _) => vm.AddFileCommand.Execute(node);
            menu.Items.Add(addFileItem);

            var createDirItem = new MenuItem { Header = "New Directory" };
            createDirItem.Click += (_, _) => vm.CreateDirectoryCommand.Execute(node);
            menu.Items.Add(createDirItem);
        }

        // Edit Project File - only for projects
        if (node.IsProject)
        {
            menu.Items.Add(new Separator());

            var editProjectItem = new MenuItem { Header = "Edit Project File" };
            editProjectItem.Click += (_, _) => vm.EditProjectFileCommand.Execute(node);
            menu.Items.Add(editProjectItem);
        }

        // Delete - for files and directories
        if (node.CanDelete)
        {
            menu.Items.Add(new Separator());

            var deleteItem = new MenuItem { Header = "Delete" };
            deleteItem.Click += (_, _) => vm.DeleteCommand.Execute(node);
            menu.Items.Add(deleteItem);
        }

        return menu;
    }

    private Task OnRenameRequested(SolutionTreeNode node)
    {
        node.EditingName = node.Name;

        // Find the TreeViewItem for the node and trigger edit mode
        var treeViewItem = FindTreeViewItemForNode(SolutionTreeView, node);
        if (treeViewItem is not null)
        {
            var editTextBox = treeViewItem.FindDescendantOfType<TextBox>();
            var displayPanel = treeViewItem.FindDescendantOfType<StackPanel>();

            if (editTextBox is not null && displayPanel is not null)
            {
                displayPanel.IsVisible = false;
                editTextBox.IsVisible = true;
                editTextBox.Focus();
                SelectFileNameWithoutExtension(editTextBox, node.Name);
            }
        }

        return Task.CompletedTask;
    }

    private static TreeViewItem? FindTreeViewItemForNode(ItemsControl itemsControl, SolutionTreeNode node)
    {
        foreach (var item in itemsControl.Items)
        {
            if (item is null)
                continue;

            if (itemsControl.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (container.DataContext == node)
                return container;

            var result = FindTreeViewItemForNode(container, node);
            if (result is not null)
                return result;
        }

        return null;
    }

    private void OnTreeViewKeyDownForEdit(object? sender, KeyEventArgs e)
    {
        // Prevent Enter/Escape from affecting TreeView when editing
        if (e.Source is not TextBox textBox || (e.Key != Key.Enter && e.Key != Key.Escape))
            return;

        // Only intercept if TextBox is visible (in edit mode)
        if (!textBox.IsVisible)
            return;

        // Find the display panel sibling
        var parent = textBox.Parent as Control;
        var displayPanel = parent?.FindDescendantOfType<StackPanel>();

        if (displayPanel is null)
            return;

        // End edit mode manually
        textBox.IsVisible = false;
        displayPanel.IsVisible = true;

        e.Handled = true;
    }

    private void OnTreeViewTextBoxGotFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is not SolutionTreeNode node)
            return;

        // Initialize EditingName when edit mode starts
        if (string.IsNullOrEmpty(node.EditingName) || node.EditingName != node.Name)
        {
            node.EditingName = node.Name;
            SelectFileNameWithoutExtension(textBox, node.Name);
        }
    }

    private void OnTreeViewTextBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is not SolutionTreeNode node)
            return;

        if (!node.IsFile || string.IsNullOrWhiteSpace(node.EditingName))
            return;

        var newName = node.EditingName.Trim();
        if (newName == node.Name)
            return;

        var directory = Path.GetDirectoryName(node.FilePath);
        var newPath = Path.Combine(directory!, newName);

        if (File.Exists(newPath))
            return;

        File.Move(node.FilePath, newPath);

        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.RenameNode(node, newName, newPath);
    }

    private async Task OnAddFileRequested(SolutionTreeNode node)
    {
        var dialog = new InputDialog
        {
            Title = "New File",
            Prompt = "Enter file name:",
            InputText = "NewFile.cs"
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed && !string.IsNullOrWhiteSpace(dialog.InputText))
        {
            var directoryPath = node.IsProject
                ? Path.GetDirectoryName(node.FilePath)!
                : node.FilePath;
            var filePath = Path.Combine(directoryPath, dialog.InputText);
            await File.WriteAllTextAsync(filePath, string.Empty);

            if (DataContext is SolutionExplorerToolViewModel vm)
            {
                var kind = GetKindFromExtension(dialog.InputText);
                vm.AddChildNode(node, dialog.InputText, filePath, kind);
            }
        }
    }

    private async Task OnCreateDirectoryRequested(SolutionTreeNode node)
    {
        var dialog = new InputDialog
        {
            Title = "New Directory",
            Prompt = "Enter directory name:",
            InputText = "NewFolder"
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed && !string.IsNullOrWhiteSpace(dialog.InputText))
        {
            var parentPath = node.IsProject
                ? Path.GetDirectoryName(node.FilePath)!
                : node.FilePath;
            var directoryPath = Path.Combine(parentPath, dialog.InputText);
            Directory.CreateDirectory(directoryPath);

            if (DataContext is SolutionExplorerToolViewModel vm)
                vm.AddChildNode(node, dialog.InputText, directoryPath, SolutionNodeKind.Folder);
        }
    }

    private async Task OnDeleteRequested(SolutionTreeNode node)
    {
        var itemType = node.IsFile ? "file" : "directory";
        var dialog = new ConfirmationDialog
        {
            Title = "Delete",
            Message = $"Are you sure you want to delete the {itemType} '{node.Name}'?"
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed)
        {
            if (node.IsFile)
            {
                File.Delete(node.FilePath);
            }
            else if (node.IsDirectory)
            {
                Directory.Delete(node.FilePath, recursive: true);
            }

            if (DataContext is SolutionExplorerToolViewModel vm)
                vm.RemoveNode(node);
        }
    }

    private async void OnTreeViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete)
            return;

        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        var node = vm.SelectedNode;
        if (node is null || !node.CanDelete)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            await DeleteNodeWithoutConfirmation(node);
        }
        else
        {
            await OnDeleteRequested(node);
        }

        e.Handled = true;
    }

    private async Task DeleteNodeWithoutConfirmation(SolutionTreeNode node)
    {
        if (node.IsFile)
        {
            File.Delete(node.FilePath);
        }
        else if (node.IsDirectory)
        {
            Directory.Delete(node.FilePath, recursive: true);
        }

        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.RemoveNode(node);
    }

    private static SolutionNodeKind GetKindFromExtension(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".cs" => SolutionNodeKind.CSharpFile,
            ".razor" => SolutionNodeKind.RazorFile,
            ".axaml" or ".xaml" => SolutionNodeKind.XamlFile,
            ".json" => SolutionNodeKind.JsonFile,
            ".xml" or ".csproj" or ".props" or ".targets" => SolutionNodeKind.XmlFile,
            _ => SolutionNodeKind.File
        };
    }

    private static void SelectFileNameWithoutExtension(TextBox textBox, string fileName)
    {
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
        Dispatcher.UIThread.Post(() =>
        {
            textBox.SelectionStart = 0;
            textBox.SelectionEnd = nameWithoutExtension.Length;
        });
    }
}
