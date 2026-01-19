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
    private bool _editFocusAcquired;

    public SolutionExplorerView()
    {
        InitializeComponent();
        DoubleTapped += OnDoubleTapped;
        DataContextChanged += OnDataContextChanged;
        SolutionTreeView.AddHandler(PointerPressedEvent, OnTreeViewPointerPressed, handledEventsToo: true);
        SolutionTreeView.AddHandler(TextBox.GotFocusEvent, OnTreeViewTextBoxGotFocus, RoutingStrategies.Bubble);
        SolutionTreeView.AddHandler(TextBox.LostFocusEvent, OnTreeViewTextBoxLostFocus, RoutingStrategies.Bubble);
        SolutionTreeView.AddHandler(TextBox.TextChangedEvent, OnEditTextBoxTextChanged, RoutingStrategies.Bubble);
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
            vm.RemoveFromSolutionRequested += OnRemoveFromSolutionRequested;
            vm.AddExistingProjectRequested += OnAddExistingProjectRequested;

            SolutionTreeView.SelectionChanged += (_, _) =>
            {
                vm.SelectedNodes = SolutionTreeView.SelectedItems?
                    .Cast<SolutionTreeNode>()
                    .ToList() ?? [];
            };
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

        _activeContextMenu?.Close();
        _activeContextMenu = null;

        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        var source = e.Source as Control;
        var treeViewItem = source?.FindAncestorOfType<TreeViewItem>();

        if (treeViewItem?.DataContext is SolutionTreeNode node)
        {
            // If the right-clicked node is part of a multi-selection, show multi-select menu
            if (vm.SelectedNodes.Count > 1 && vm.SelectedNodes.Contains(node))
            {
                _activeContextMenu = CreateMultiSelectContextMenu(vm.SelectedNodes, vm);
            }
            else
            {
                _activeContextMenu = CreateContextMenu(node, vm);
            }
            _activeContextMenu.Open(treeViewItem);
            e.Handled = true;
        }
    }

    private ContextMenu CreateContextMenu(SolutionTreeNode node, SolutionExplorerToolViewModel vm)
    {
        var menu = new ContextMenu();

        var revealItem = new MenuItem { Header = "Reveal in File Manager" };
        revealItem.Click += (_, _) => vm.RevealInFileManagerCommand.Execute(node);
        menu.Items.Add(revealItem);

        if (node.IsFile)
        {
            var renameItem = new MenuItem { Header = "Rename" };
            renameItem.Click += (_, _) => vm.RenameFileCommand.Execute(node);
            menu.Items.Add(renameItem);
        }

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

        if (node.IsProject)
        {
            menu.Items.Add(new Separator());

            var editProjectItem = new MenuItem { Header = "Edit Project File" };
            editProjectItem.Click += (_, _) => vm.EditProjectFileCommand.Execute(node);
            menu.Items.Add(editProjectItem);

            var removeFromSolutionItem = new MenuItem { Header = "Remove from Solution" };
            removeFromSolutionItem.Click += (_, _) => vm.RemoveFromSolutionCommand.Execute(node);
            menu.Items.Add(removeFromSolutionItem);
        }

        if (node.CanDelete)
        {
            menu.Items.Add(new Separator());

            var deleteItem = new MenuItem { Header = "Delete" };
            deleteItem.Click += (_, _) => vm.DeleteCommand.Execute(node);
            menu.Items.Add(deleteItem);
        }

        if (node.IsSolution)
        {
            menu.Items.Add(new Separator());

            var addProjectItem = new MenuItem { Header = "Add Existing Project..." };
            addProjectItem.Click += (_, _) => vm.AddExistingProjectCommand.Execute(node);
            menu.Items.Add(addProjectItem);
        }

        return menu;
    }

    private ContextMenu CreateMultiSelectContextMenu(IReadOnlyList<SolutionTreeNode> nodes, SolutionExplorerToolViewModel vm)
    {
        var menu = new ContextMenu();

        // Only show Delete if all selected nodes can be deleted
        var deletableNodes = nodes.Where(n => n.CanDelete).ToList();
        if (deletableNodes.Count > 0)
        {
            var deleteItem = new MenuItem { Header = $"Delete ({deletableNodes.Count} items)" };
            deleteItem.Click += async (_, _) => await OnDeleteMultipleRequested(deletableNodes);
            menu.Items.Add(deleteItem);
        }

        return menu;
    }

    private Task OnRenameRequested(SolutionTreeNode node)
    {
        node.EditingName = node.Name;
        StartInlineEdit(node, selectAll: false);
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
        if (e.Source is not TextBox || (e.Key != Key.Enter && e.Key != Key.Escape))
            return;

        if (e.Source is not TextBox { DataContext: SolutionTreeNode node })
            return;

        if (!node.IsEditing)
            return;

        if (e.Key == Key.Enter)
            CommitEdit(node);
        else if (e.Key == Key.Escape)
            CancelEdit(node);

        e.Handled = true;
    }

    private void CommitEdit(SolutionTreeNode node)
    {
        if (node.HasValidationError)
            return;

        _editFocusAcquired = false;
        node.IsEditing = false;

        if (string.IsNullOrWhiteSpace(node.EditingName))
        {
            if (node.IsNew)
                RemoveNode(node);
            return;
        }

        var newName = node.EditingName.Trim();

        if (node.IsNew)
        {
            var parentPath = Path.GetDirectoryName(node.FilePath)!;
            var newPath = Path.Combine(parentPath, newName);

            if (File.Exists(newPath) || Directory.Exists(newPath))
            {
                RemoveNode(node);
                return;
            }

            if (node.Kind == SolutionNodeKind.Folder)
                Directory.CreateDirectory(newPath);
            else
                File.WriteAllText(newPath, string.Empty);

            node.IsNew = false;
            if (DataContext is SolutionExplorerToolViewModel vm)
            {
                vm.RenameNode(node, newName, newPath);
                vm.RepositionNodeAlphabetically(node);
                vm.SelectedNode = node;

                // Select and focus the TreeViewItem so keyboard commands work
                Dispatcher.UIThread.Post(() =>
                {
                    var treeViewItem = FindTreeViewItemForNode(SolutionTreeView, node);
                    if (treeViewItem is not null)
                    {
                        treeViewItem.IsSelected = true;
                        treeViewItem.Focus();
                    }
                });
            }
        }
        else if (node.IsFile)
        {
            if (newName == node.Name)
                return;

            var directory = Path.GetDirectoryName(node.FilePath);
            var newPath = Path.Combine(directory!, newName);

            if (File.Exists(newPath))
                return;

            File.Move(node.FilePath, newPath);

            if (DataContext is SolutionExplorerToolViewModel vm)
            {
                vm.RenameNode(node, newName, newPath);

                // Select and focus the TreeViewItem so keyboard commands work
                Dispatcher.UIThread.Post(() =>
                {
                    var treeViewItem = FindTreeViewItemForNode(SolutionTreeView, node);
                    if (treeViewItem is not null)
                    {
                        treeViewItem.IsSelected = true;
                        treeViewItem.Focus();
                    }
                });
            }
        }
    }

    private void CancelEdit(SolutionTreeNode node)
    {
        _editFocusAcquired = false;
        node.IsEditing = false;

        if (node.IsNew)
            RemoveNode(node);
    }

    private void OnTreeViewTextBoxGotFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is not SolutionTreeNode node)
            return;

        if (node.IsEditing)
        {
            _editFocusAcquired = true;
            SelectFileNameWithoutExtension(textBox, node.EditingName);
        }
    }

    private void OnTreeViewTextBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!_editFocusAcquired)
            return;

        if (e.Source is not TextBox { DataContext: SolutionTreeNode node })
            return;

        if (!node.IsEditing)
            return;

        CommitEdit(node);
    }

    private void OnEditTextBoxTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is not SolutionTreeNode node)
            return;

        if (!node.IsEditing)
            return;

        var parentPath = node.Parent?.IsProject == true
            ? Path.GetDirectoryName(node.Parent.FilePath)!
            : node.Parent?.FilePath ?? string.Empty;
        node.ValidateEditingName(parentPath, textBox.Text);
    }

    private void RemoveNode(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.RemoveNode(node);
    }

    private Task OnAddFileRequested(SolutionTreeNode node)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return Task.CompletedTask;

        var newNode = vm.CreatePlaceholderNode(node, "NewFile.cs", SolutionNodeKind.CSharpFile);
        StartInlineEdit(newNode, selectAll: true);
        return Task.CompletedTask;
    }

    private Task OnCreateDirectoryRequested(SolutionTreeNode node)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return Task.CompletedTask;

        var newNode = vm.CreatePlaceholderNode(node, "NewFolder", SolutionNodeKind.Folder);
        StartInlineEdit(newNode, selectAll: true);
        return Task.CompletedTask;
    }

    private void StartInlineEdit(SolutionTreeNode node, bool selectAll)
    {
        node.EditingName = node.Name;

        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.SelectedNode = node;

        node.IsEditing = true;

        Dispatcher.UIThread.Post(async () =>
        {
            ExpandAncestors(node);
            await Task.Delay(50);

            var treeViewItem = FindTreeViewItemForNode(SolutionTreeView, node);
            if (treeViewItem is null)
                return;

            var editTextBox = treeViewItem.FindDescendantOfType<TextBox>();
            if (editTextBox is null)
                return;

            await Task.Delay(100);

            editTextBox.Focus();

            if (!editTextBox.IsFocused)
            {
                await Task.Delay(100);
                editTextBox.Focus();
            }

            if (editTextBox.IsFocused)
            {
                if (selectAll)
                    editTextBox.SelectAll();
                else
                    SelectFileNameWithoutExtension(editTextBox, node.Name);
            }

            var parentPath = node.Parent?.IsProject == true
                ? Path.GetDirectoryName(node.Parent.FilePath)!
                : node.Parent?.FilePath ?? string.Empty;
            node.ValidateEditingName(parentPath, editTextBox.Text);
        }, DispatcherPriority.Background);
    }

    private static void ExpandAncestors(SolutionTreeNode node)
    {
        var parent = node.Parent;
        while (parent is not null)
        {
            parent.IsExpanded = true;
            parent = parent.Parent;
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
                File.Delete(node.FilePath);
            else if (node.IsDirectory)
                Directory.Delete(node.FilePath, recursive: true);

            if (DataContext is SolutionExplorerToolViewModel vm)
                vm.RemoveNode(node);
        }
    }

    private async Task OnDeleteMultipleRequested(IReadOnlyList<SolutionTreeNode> nodes)
    {
        var dialog = new ConfirmationDialog
        {
            Title = "Delete",
            Message = $"Are you sure you want to delete {nodes.Count} items?"
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed)
        {
            // Sort by depth (deepest first) to avoid deleting parent before child
            var sortedNodes = nodes.OrderByDescending(n => GetNodeDepth(n)).ToList();

            foreach (var node in sortedNodes)
            {
                if (node.IsFile)
                    File.Delete(node.FilePath);
                else if (node.IsDirectory)
                    Directory.Delete(node.FilePath, recursive: true);

                if (DataContext is SolutionExplorerToolViewModel vm)
                    vm.RemoveNode(node);
            }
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

    private async Task OnRemoveFromSolutionRequested(SolutionTreeNode node)
    {
        var dialog = new ConfirmationDialog
        {
            Title = "Remove from Solution",
            Message = $"Are you sure you want to remove '{node.Name}' from the solution?\n\nThe project files will not be deleted from disk."
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed)
        {
            if (DataContext is SolutionExplorerToolViewModel vm)
                await vm.RemoveProjectFromSolutionAsync(node);
        }
    }

    private async Task OnAddExistingProjectRequested(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            await vm.AddProjectToSolutionAsync();
    }

    private async void OnTreeViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        // F2 (Rename) only works when exactly 1 file is selected
        if (e.Key == Key.F2)
        {
            if (vm.SelectedNodes.Count == 1 && vm.SelectedNodes[0].IsFile)
            {
                await OnRenameRequested(vm.SelectedNodes[0]);
                e.Handled = true;
            }
            return;
        }

        // Delete works with multiple selections
        if (e.Key == Key.Delete)
        {
            var deletableNodes = vm.SelectedNodes.Where(n => n.CanDelete).ToList();
            if (deletableNodes.Count == 0)
                return;

            if (deletableNodes.Count == 1)
            {
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    await DeleteNodeWithoutConfirmation(deletableNodes[0]);
                else
                    await OnDeleteRequested(deletableNodes[0]);
            }
            else
            {
                if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                    await DeleteNodesWithoutConfirmation(deletableNodes);
                else
                    await OnDeleteMultipleRequested(deletableNodes);
            }

            e.Handled = true;
        }
    }

    private async Task DeleteNodeWithoutConfirmation(SolutionTreeNode node)
    {
        if (node.IsFile)
            File.Delete(node.FilePath);
        else if (node.IsDirectory)
            Directory.Delete(node.FilePath, recursive: true);

        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.RemoveNode(node);
    }

    private async Task DeleteNodesWithoutConfirmation(IReadOnlyList<SolutionTreeNode> nodes)
    {
        // Sort by depth (deepest first) to avoid deleting parent before child
        var sortedNodes = nodes.OrderByDescending(n => GetNodeDepth(n)).ToList();

        foreach (var node in sortedNodes)
        {
            if (node.IsFile)
                File.Delete(node.FilePath);
            else if (node.IsDirectory)
                Directory.Delete(node.FilePath, recursive: true);

            if (DataContext is SolutionExplorerToolViewModel vm)
                vm.RemoveNode(node);
        }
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
