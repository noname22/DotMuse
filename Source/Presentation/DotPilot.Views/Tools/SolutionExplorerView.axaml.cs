using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DotPilot.ViewModels.Tools;
using DotPilot.Views.Dialogs;
using Material.Icons;
using Material.Icons.Avalonia;

namespace DotPilot.Views.Tools;

public partial class SolutionExplorerView : UserControl
{
    private ContextMenu? _activeContextMenu;
    private bool _editFocusAcquired;

    private static MenuItem CreateMenuItem(string header, MaterialIconKind iconKind, KeyGesture? gesture = null)
    {
        var item = new MenuItem { Header = header, InputGesture = gesture };
        item.Icon = new MaterialIcon { Kind = iconKind, Width = 16, Height = 16 };
        return item;
    }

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
            vm.RenameProjectRequested += OnRenameProjectRequested;
            vm.AddFileRequested += OnAddFileRequested;
            vm.CreateDirectoryRequested += OnCreateDirectoryRequested;
            vm.DeleteRequested += OnDeleteRequested;
            vm.RemoveFromSolutionRequested += OnRemoveFromSolutionRequested;
            vm.AddExistingProjectRequested += OnAddExistingProjectRequested;
            vm.PasteRequested += OnPasteRequested;
            vm.DeleteProjectRequested += OnDeleteProjectRequested;
            vm.DeleteProjectsRequested += OnDeleteProjectsRequested;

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

        // Copy/Cut for files and directories
        if (node.IsFile || node.IsDirectory)
        {
            var copyItem = CreateMenuItem("Copy", MaterialIconKind.ContentCopy, new KeyGesture(Key.C, KeyModifiers.Control));
            copyItem.Click += (_, _) => vm.CopyCommand.Execute(null);
            menu.Items.Add(copyItem);

            var cutItem = CreateMenuItem("Cut", MaterialIconKind.ContentCut, new KeyGesture(Key.X, KeyModifiers.Control));
            cutItem.Click += (_, _) => vm.CutCommand.Execute(null);
            menu.Items.Add(cutItem);
        }

        // Paste for directories and projects
        if (node.CanAddItems)
        {
            var pasteItem = CreateMenuItem("Paste", MaterialIconKind.ContentPaste, new KeyGesture(Key.V, KeyModifiers.Control));
            pasteItem.IsEnabled = vm.CanPaste;
            pasteItem.Click += (_, _) => vm.PasteCommand.Execute(node);
            menu.Items.Add(pasteItem);
        }

        if (menu.Items.Count > 0)
            menu.Items.Add(new Separator());

        var revealItem = CreateMenuItem("Reveal in File Manager", MaterialIconKind.FolderOpen);
        revealItem.Click += (_, _) => vm.RevealInFileManagerCommand.Execute(node);
        menu.Items.Add(revealItem);

        if (node.IsFile)
        {
            var renameItem = CreateMenuItem("Rename", MaterialIconKind.RenameBox);
            renameItem.Click += (_, _) => vm.RenameFileCommand.Execute(node);
            menu.Items.Add(renameItem);
        }

        if (node.CanAddItems)
        {
            menu.Items.Add(new Separator());

            var addFileItem = CreateMenuItem("New File", MaterialIconKind.FilePlus);
            addFileItem.Click += (_, _) => vm.AddFileCommand.Execute(node);
            menu.Items.Add(addFileItem);

            var createDirItem = CreateMenuItem("New Directory", MaterialIconKind.FolderPlus);
            createDirItem.Click += (_, _) => vm.CreateDirectoryCommand.Execute(node);
            menu.Items.Add(createDirItem);
        }

        if (node.IsProject)
        {
            menu.Items.Add(new Separator());

            var renameProjectItem = CreateMenuItem("Rename", MaterialIconKind.RenameBox);
            renameProjectItem.Click += (_, _) => vm.RenameProjectCommand.Execute(node);
            menu.Items.Add(renameProjectItem);

            var editProjectItem = CreateMenuItem("Edit Project File", MaterialIconKind.FileEdit);
            editProjectItem.Click += (_, _) => vm.EditProjectFileCommand.Execute(node);
            menu.Items.Add(editProjectItem);

            var removeFromSolutionItem = CreateMenuItem("Remove from Solution", MaterialIconKind.PackageVariantRemove);
            removeFromSolutionItem.Click += (_, _) => vm.RemoveFromSolutionCommand.Execute(node);
            menu.Items.Add(removeFromSolutionItem);

            var deleteProjectItem = CreateMenuItem("Delete", MaterialIconKind.Delete);
            deleteProjectItem.Click += (_, _) => vm.DeleteProjectCommand.Execute(node);
            menu.Items.Add(deleteProjectItem);
        }

        if (node.CanDelete)
        {
            menu.Items.Add(new Separator());

            var deleteItem = CreateMenuItem("Delete", MaterialIconKind.Delete);
            deleteItem.Click += (_, _) => vm.DeleteCommand.Execute(node);
            menu.Items.Add(deleteItem);
        }

        if (node.IsSolution)
        {
            menu.Items.Add(new Separator());

            var editSolutionItem = CreateMenuItem("Edit Solution File", MaterialIconKind.FileEdit);
            editSolutionItem.Click += (_, _) => vm.EditSolutionFileCommand.Execute(node);
            menu.Items.Add(editSolutionItem);

            var addProjectItem = CreateMenuItem("Add Existing Project...", MaterialIconKind.PackageVariantPlus);
            addProjectItem.Click += (_, _) => vm.AddExistingProjectCommand.Execute(node);
            menu.Items.Add(addProjectItem);
        }

        return menu;
    }

    private ContextMenu CreateMultiSelectContextMenu(IReadOnlyList<SolutionTreeNode> nodes, SolutionExplorerToolViewModel vm)
    {
        var menu = new ContextMenu();

        var copyableNodes = nodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        if (copyableNodes.Count > 0)
        {
            var copyItem = CreateMenuItem($"Copy ({copyableNodes.Count} items)", MaterialIconKind.ContentCopy);
            copyItem.Click += (_, _) => vm.CopyCommand.Execute(null);
            menu.Items.Add(copyItem);

            var cutItem = CreateMenuItem($"Cut ({copyableNodes.Count} items)", MaterialIconKind.ContentCut);
            cutItem.Click += (_, _) => vm.CutCommand.Execute(null);
            menu.Items.Add(cutItem);

            menu.Items.Add(new Separator());
        }

        // Show Delete for files/directories
        var deletableNodes = nodes.Where(n => n.CanDelete).ToList();
        if (deletableNodes.Count > 0)
        {
            var deleteItem = CreateMenuItem($"Delete ({deletableNodes.Count} items)", MaterialIconKind.Delete);
            deleteItem.Click += async (_, _) => await OnDeleteMultipleRequested(deletableNodes);
            menu.Items.Add(deleteItem);
        }

        // Show Delete for projects
        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count > 0)
        {
            var deleteProjectItem = CreateMenuItem($"Delete ({projectNodes.Count} projects)", MaterialIconKind.Delete);
            deleteProjectItem.Click += (_, _) => vm.DeleteProjectsCommand.Execute(projectNodes);
            menu.Items.Add(deleteProjectItem);
        }

        return menu;
    }

    private Task OnRenameRequested(SolutionTreeNode node)
    {
        node.EditingName = node.Name;
        StartInlineEdit(node, selectAll: false);
        return Task.CompletedTask;
    }

    private Task OnRenameProjectRequested(SolutionTreeNode node)
    {
        node.EditingName = node.Name;
        StartInlineEdit(node, selectAll: true);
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
        if (e.Source is not TextBox { DataContext: SolutionTreeNode node })
            return;

        if (!node.IsEditing)
            return;

        if (e.Key == Key.Enter)
        {
            CommitEdit(node);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelEdit(node);
            e.Handled = true;
        }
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

        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        if (node.IsNew)
        {
            bool success;
            if (node.Kind == SolutionNodeKind.Folder)
                success = vm.CreateNewDirectory(node, newName);
            else
                success = vm.CreateNewFile(node, newName);

            if (!success)
            {
                RemoveNode(node);
                return;
            }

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
        else if (node.IsFile)
        {
            if (!vm.RenameFile(node, newName))
                return;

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
        else if (node.IsProject)
        {
            _ = vm.RenameProjectAsync(node, newName);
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
            if (node.IsFile)
                SelectFileNameWithoutExtension(textBox, node.EditingName);
            else
                textBox.SelectAll();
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

    private void OnEditTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        // Mark navigation keys as handled to prevent TreeViewItem from processing them
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            e.Handled = true;
        }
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

            // Prevent TreeView from handling navigation keys while editing
            editTextBox.KeyDown += OnEditTextBoxKeyDown;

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

        if (dialog.Confirmed && DataContext is SolutionExplorerToolViewModel vm)
            vm.DeleteItem(node);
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

        if (dialog.Confirmed && DataContext is SolutionExplorerToolViewModel vm)
            vm.DeleteItems(nodes);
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

    private async Task OnDeleteProjectRequested(SolutionTreeNode node)
    {
        var dialog = new ConfirmationDialog
        {
            Title = "Delete Project",
            Message = $"Are you sure you want to delete the project '{node.Name}'?\n\n" +
                      "This will remove the project from the solution and permanently delete all project files from disk.\n\n" +
                      "This action cannot be undone."
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed && DataContext is SolutionExplorerToolViewModel vm)
            await vm.DeleteProjectAsync(node);
    }

    private async Task OnDeleteProjectsRequested(IReadOnlyList<SolutionTreeNode> nodes)
    {
        var dialog = new ConfirmationDialog
        {
            Title = "Delete Projects",
            Message = $"Are you sure you want to delete {nodes.Count} projects?\n\n" +
                      "This will remove the projects from the solution and permanently delete all project files from disk.\n\n" +
                      "This action cannot be undone."
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        if (dialog.Confirmed && DataContext is SolutionExplorerToolViewModel vm)
            await vm.DeleteProjectsAsync(nodes);
    }

    private async void OnTreeViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        // Ctrl+C (Copy)
        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
        {
            vm.CopyCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Ctrl+X (Cut)
        if (e.Key == Key.X && e.KeyModifiers == KeyModifiers.Control)
        {
            vm.CutCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Ctrl+V (Paste)
        if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control)
        {
            var pasteTarget = vm.SelectedNodes.FirstOrDefault(n => n.CanAddItems)
                              ?? (vm.SelectedNode?.Parent?.CanAddItems == true ? vm.SelectedNode.Parent : null);
            if (pasteTarget is not null)
                await vm.PasteCommand.ExecuteAsync(pasteTarget);
            e.Handled = true;
            return;
        }

        // F2 (Rename) works for files and projects
        if (e.Key == Key.F2)
        {
            if (vm.SelectedNodes.Count == 1)
            {
                var node = vm.SelectedNodes[0];
                if (node.IsFile)
                {
                    await OnRenameRequested(node);
                    e.Handled = true;
                }
                else if (node.IsProject)
                {
                    await OnRenameProjectRequested(node);
                    e.Handled = true;
                }
            }
            return;
        }

        // Delete works with multiple selections
        if (e.Key == Key.Delete)
        {
            var projectNodes = vm.SelectedNodes.Where(n => n.IsProject).ToList();
            var deletableNodes = vm.SelectedNodes.Where(n => n.CanDelete).ToList();

            if (projectNodes.Count == 0 && deletableNodes.Count == 0)
                return;

            // Handle project deletions (always require confirmation due to severity)
            if (projectNodes.Count > 0)
            {
                if (projectNodes.Count == 1)
                    await OnDeleteProjectRequested(projectNodes[0]);
                else
                    await OnDeleteProjectsRequested(projectNodes);
            }

            // Handle file/directory deletions
            if (deletableNodes.Count > 0)
            {
                if (deletableNodes.Count == 1)
                {
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        DeleteNodeWithoutConfirmation(deletableNodes[0]);
                    else
                        await OnDeleteRequested(deletableNodes[0]);
                }
                else
                {
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        DeleteNodesWithoutConfirmation(deletableNodes);
                    else
                        await OnDeleteMultipleRequested(deletableNodes);
                }
            }

            e.Handled = true;
        }
    }

    private void DeleteNodeWithoutConfirmation(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.DeleteItem(node);
    }

    private void DeleteNodesWithoutConfirmation(IReadOnlyList<SolutionTreeNode> nodes)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.DeleteItems(nodes);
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

    private async Task OnPasteRequested(SolutionTreeNode targetNode, IReadOnlyList<SolutionTreeNode> sourceNodes, ClipboardOperation operation)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        var validNodes = vm.GetValidPasteSources(targetNode, sourceNodes);
        if (validNodes.Count == 0)
        {
            vm.ClearClipboard();
            return;
        }

        var conflicts = vm.GetPasteConflicts(targetNode, validNodes);
        if (conflicts.Count > 0)
        {
            const int maxDisplayed = 10;
            var displayedConflicts = conflicts.Take(maxDisplayed).Select(c => $"• {c.Name}");
            var fileList = string.Join("\n", displayedConflicts);

            if (conflicts.Count > maxDisplayed)
                fileList += $"\n\n+{conflicts.Count - maxDisplayed} more item(s)";

            var dialog = new ConfirmationDialog
            {
                Title = "Confirm Overwrite",
                Message = $"The following items already exist in the destination:\n\n{fileList}\n\nDo you want to overwrite them?"
            };

            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel is not Window window)
                return;

            await dialog.ShowDialog(window);

            if (!dialog.Confirmed)
                return;
        }

        vm.PasteItems(targetNode, validNodes, operation);
    }
}
