using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.ViewModels.Tools;
using DotPilot.Views.Dialogs;
using Material.Icons;
using Material.Icons.Avalonia;

namespace DotPilot.Views.Tools;

public partial class SolutionExplorerView : UserControl, ISolutionExplorerView
{
    private ContextMenu? _activeContextMenu;
    private bool _editFocusAcquired;
    private InlineEditMode _currentEditMode;

    private string _title = "Solution Explorer";
    private string _id = "SolutionExplorer";

    public string Title
    {
        get => _title;
        set => _title = value;
    }

    public string Id
    {
        get => _id;
        set => _id = value;
    }

    public bool CanClose => true;
    public bool CanFloat => true;
    public bool CanPin => true;

    public event EventHandler<IReadOnlyList<SolutionTreeNodeModel>>? SelectionChanged;
    public event EventHandler<SolutionTreeNodeModel>? NodeDoubleClicked;
    public event EventHandler<SolutionTreeNodeModel>? NodeRightClicked;
    public event EventHandler<InlineEditCompletedEventArgs>? InlineEditCompleted;
    public event EventHandler<SolutionTreeNodeModel>? InlineEditCancelled;
    public event EventHandler? CopyRequested;
    public event EventHandler? CutRequested;
    public event EventHandler<SolutionTreeNodeModel?>? PasteRequested;
    public event EventHandler? DeleteRequested;
    public event EventHandler? RenameRequested;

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
        SolutionTreeView.SelectionChanged += OnTreeViewSelectionChanged;
    }

    private void OnTreeViewSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var selectedNodes = SolutionTreeView.SelectedItems?
            .OfType<SolutionTreeNodeModel>()
            .ToList() ?? [];
        SelectionChanged?.Invoke(this, selectedNodes);

        // Support MVVM pattern
        if (DataContext is SolutionExplorerToolViewModel vm)
        {
            vm.SelectedNodes = SolutionTreeView.SelectedItems?
                .Cast<SolutionTreeNode>()
                .ToList() ?? [];
        }
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
        {
            vm.RenameRequested += OnRenameRequestedMvvm;
            vm.RenameProjectRequested += OnRenameProjectRequestedMvvm;
            vm.AddFileRequested += OnAddFileRequestedMvvm;
            vm.CreateDirectoryRequested += OnCreateDirectoryRequestedMvvm;
            vm.DeleteRequested += OnDeleteRequestedMvvm;
            vm.RemoveFromSolutionRequested += OnRemoveFromSolutionRequestedMvvm;
            vm.AddExistingProjectRequested += OnAddExistingProjectRequestedMvvm;
            vm.PasteRequested += OnPasteRequestedMvvm;
            vm.DeleteProjectRequested += OnDeleteProjectRequestedMvvm;
            vm.DeleteProjectsRequested += OnDeleteProjectsRequestedMvvm;
        }
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        // Support MVP pattern
        if (DataContext is SolutionExplorerModel &&
            SolutionTreeView.SelectedItem is SolutionTreeNodeModel node)
        {
            NodeDoubleClicked?.Invoke(this, node);
        }
        // Support MVVM pattern
        else if (DataContext is SolutionExplorerToolViewModel viewModel &&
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

        var source = e.Source as Control;
        var treeViewItem = source?.FindAncestorOfType<TreeViewItem>();

        // Support MVP pattern
        if (DataContext is SolutionExplorerModel model &&
            treeViewItem?.DataContext is SolutionTreeNodeModel nodeModel)
        {
            if (model.SelectedNodes.Count > 1 && model.SelectedNodes.Contains(nodeModel))
            {
                _activeContextMenu = CreateMultiSelectContextMenuMvp(model.SelectedNodes);
            }
            else
            {
                _activeContextMenu = CreateContextMenuMvp(nodeModel);
            }
            _activeContextMenu.Open(treeViewItem);
            e.Handled = true;
            NodeRightClicked?.Invoke(this, nodeModel);
        }
        // Support MVVM pattern
        else if (DataContext is SolutionExplorerToolViewModel vm &&
            treeViewItem?.DataContext is SolutionTreeNode node)
        {
            if (vm.SelectedNodes.Count > 1 && vm.SelectedNodes.Contains(node))
            {
                _activeContextMenu = CreateMultiSelectContextMenuMvvm(vm.SelectedNodes, vm);
            }
            else
            {
                _activeContextMenu = CreateContextMenuMvvm(node, vm);
            }
            _activeContextMenu.Open(treeViewItem);
            e.Handled = true;
        }
    }

    #region ISolutionExplorerView Implementation

    public void ExpandNode(SolutionTreeNodeModel node)
    {
        node.IsExpanded = true;
    }

    public void CollapseNode(SolutionTreeNodeModel node)
    {
        node.IsExpanded = false;
    }

    public void ExpandAncestors(SolutionTreeNodeModel node)
    {
        var parent = node.Parent;
        while (parent is not null)
        {
            parent.IsExpanded = true;
            parent = parent.Parent;
        }
    }

    public void SelectNode(SolutionTreeNodeModel node)
    {
        SolutionTreeView.SelectedItem = node;
    }

    public void FocusNode(SolutionTreeNodeModel node)
    {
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

    public void StartInlineEdit(SolutionTreeNodeModel node, InlineEditMode mode)
    {
        _currentEditMode = mode;
        node.EditingName = node.Name;

        if (DataContext is SolutionExplorerModel model)
            model.SelectedNode = node;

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
                if (mode is InlineEditMode.NewDirectory or InlineEditMode.RenameProject)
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

    public void CancelInlineEdit()
    {
        if (SolutionTreeView.SelectedItem is SolutionTreeNodeModel node && node.IsEditing)
        {
            _editFocusAcquired = false;
            node.IsEditing = false;

            if (node.IsNew)
                InlineEditCancelled?.Invoke(this, node);
        }
    }

    public async Task<bool> ConfirmDeleteAsync(string itemDescription, bool isProject = false)
    {
        var dialog = isProject
            ? new ConfirmationDialog
            {
                Title = "Delete Project",
                Message = $"Are you sure you want to delete the project '{itemDescription}'?\n\n" +
                          "This will remove the project from the solution and permanently delete all project files from disk.\n\n" +
                          "This action cannot be undone."
            }
            : new ConfirmationDialog
            {
                Title = "Delete",
                Message = $"Are you sure you want to delete '{itemDescription}'?"
            };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        return dialog.Confirmed;
    }

    public async Task<bool> ConfirmDeleteMultipleAsync(int count, bool areProjects = false)
    {
        var dialog = areProjects
            ? new ConfirmationDialog
            {
                Title = "Delete Projects",
                Message = $"Are you sure you want to delete {count} projects?\n\n" +
                          "This will remove the projects from the solution and permanently delete all project files from disk.\n\n" +
                          "This action cannot be undone."
            }
            : new ConfirmationDialog
            {
                Title = "Delete",
                Message = $"Are you sure you want to delete {count} items?"
            };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window window)
            await dialog.ShowDialog(window);

        return dialog.Confirmed;
    }

    public async Task<OverwriteChoice> ConfirmOverwriteAsync(IReadOnlyList<string> conflictingNames)
    {
        const int maxDisplayed = 10;
        var displayedConflicts = conflictingNames.Take(maxDisplayed).Select(c => $"• {c}");
        var fileList = string.Join("\n", displayedConflicts);

        if (conflictingNames.Count > maxDisplayed)
            fileList += $"\n\n+{conflictingNames.Count - maxDisplayed} more item(s)";

        var dialog = new ConfirmationDialog
        {
            Title = "Confirm Overwrite",
            Message = $"The following items already exist in the destination:\n\n{fileList}\n\nDo you want to overwrite them?"
        };

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is not Window window)
            return OverwriteChoice.Cancel;

        await dialog.ShowDialog(window);

        return dialog.Confirmed ? OverwriteChoice.Overwrite : OverwriteChoice.Cancel;
    }

    #endregion

    #region MVP Context Menus

    private ContextMenu CreateContextMenuMvp(SolutionTreeNodeModel node)
    {
        var menu = new ContextMenu();

        if (node.IsFile || node.IsDirectory)
        {
            var copyItem = CreateMenuItem("Copy", MaterialIconKind.ContentCopy, new KeyGesture(Key.C, KeyModifiers.Control));
            copyItem.Click += (_, _) => CopyRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(copyItem);

            var cutItem = CreateMenuItem("Cut", MaterialIconKind.ContentCut, new KeyGesture(Key.X, KeyModifiers.Control));
            cutItem.Click += (_, _) => CutRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(cutItem);
        }

        if (node.CanAddItems && DataContext is SolutionExplorerModel model)
        {
            var pasteItem = CreateMenuItem("Paste", MaterialIconKind.ContentPaste, new KeyGesture(Key.V, KeyModifiers.Control));
            pasteItem.IsEnabled = model.CanPaste;
            pasteItem.Click += (_, _) => PasteRequested?.Invoke(this, node);
            menu.Items.Add(pasteItem);
        }

        if (menu.Items.Count > 0)
            menu.Items.Add(new Separator());

        var revealItem = CreateMenuItem("Reveal in File Manager", MaterialIconKind.FolderOpen);
        revealItem.Click += (_, _) =>
        {
            if (DataContext is SolutionExplorerModel && GetPresenter() is { } presenter)
                presenter.RevealInFileManager(node);
        };
        menu.Items.Add(revealItem);

        if (node.IsFile)
        {
            var renameItem = CreateMenuItem("Rename", MaterialIconKind.RenameBox);
            renameItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.StartRenameFile(node);
            };
            menu.Items.Add(renameItem);
        }

        if (node.CanAddItems)
        {
            menu.Items.Add(new Separator());

            var addFileItem = CreateMenuItem("New File", MaterialIconKind.FilePlus);
            addFileItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.StartAddFile(node);
            };
            menu.Items.Add(addFileItem);

            var createDirItem = CreateMenuItem("New Directory", MaterialIconKind.FolderPlus);
            createDirItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.StartCreateDirectory(node);
            };
            menu.Items.Add(createDirItem);
        }

        if (node.IsProject)
        {
            menu.Items.Add(new Separator());

            var renameProjectItem = CreateMenuItem("Rename", MaterialIconKind.RenameBox);
            renameProjectItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.StartRenameProject(node);
            };
            menu.Items.Add(renameProjectItem);

            var editProjectItem = CreateMenuItem("Edit Project File", MaterialIconKind.FileEdit);
            editProjectItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.EditProjectFile(node);
            };
            menu.Items.Add(editProjectItem);

            var removeFromSolutionItem = CreateMenuItem("Remove from Solution", MaterialIconKind.PackageVariantRemove);
            removeFromSolutionItem.Click += async (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    await presenter.StartRemoveFromSolutionAsync(node);
            };
            menu.Items.Add(removeFromSolutionItem);

            var deleteProjectItem = CreateMenuItem("Delete", MaterialIconKind.Delete);
            deleteProjectItem.Click += async (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    await presenter.StartDeleteProjectAsync(node);
            };
            menu.Items.Add(deleteProjectItem);
        }

        if (node.CanDelete)
        {
            menu.Items.Add(new Separator());

            var deleteItem = CreateMenuItem("Delete", MaterialIconKind.Delete);
            deleteItem.Click += async (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    await presenter.StartDeleteAsync(node);
            };
            menu.Items.Add(deleteItem);
        }

        if (node.IsSolution)
        {
            menu.Items.Add(new Separator());

            var editSolutionItem = CreateMenuItem("Edit Solution File", MaterialIconKind.FileEdit);
            editSolutionItem.Click += (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    presenter.EditSolutionFile(node);
            };
            menu.Items.Add(editSolutionItem);

            var addProjectItem = CreateMenuItem("Add Existing Project...", MaterialIconKind.PackageVariantPlus);
            addProjectItem.Click += async (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    await presenter.StartAddExistingProjectAsync();
            };
            menu.Items.Add(addProjectItem);
        }

        return menu;
    }

    private ContextMenu CreateMultiSelectContextMenuMvp(IReadOnlyList<SolutionTreeNodeModel> nodes)
    {
        var menu = new ContextMenu();

        var copyableNodes = nodes.Where(n => n.IsFile || n.IsDirectory).ToList();
        if (copyableNodes.Count > 0)
        {
            var copyItem = CreateMenuItem($"Copy ({copyableNodes.Count} items)", MaterialIconKind.ContentCopy);
            copyItem.Click += (_, _) => CopyRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(copyItem);

            var cutItem = CreateMenuItem($"Cut ({copyableNodes.Count} items)", MaterialIconKind.ContentCut);
            cutItem.Click += (_, _) => CutRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(cutItem);

            menu.Items.Add(new Separator());
        }

        var deletableNodes = nodes.Where(n => n.CanDelete).ToList();
        if (deletableNodes.Count > 0)
        {
            var deleteItem = CreateMenuItem($"Delete ({deletableNodes.Count} items)", MaterialIconKind.Delete);
            deleteItem.Click += (_, _) => DeleteRequested?.Invoke(this, EventArgs.Empty);
            menu.Items.Add(deleteItem);
        }

        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count > 0)
        {
            var deleteProjectItem = CreateMenuItem($"Delete ({projectNodes.Count} projects)", MaterialIconKind.Delete);
            deleteProjectItem.Click += async (_, _) =>
            {
                if (GetPresenter() is { } presenter)
                    await presenter.StartDeleteProjectsAsync(projectNodes);
            };
            menu.Items.Add(deleteProjectItem);
        }

        return menu;
    }

    private DotPilot.ViewModels.Presenters.SolutionExplorerPresenter? GetPresenter()
    {
        // This is a workaround - in a proper MVP setup, the presenter would be injected
        // For now, we can't easily access it from the view
        return null;
    }

    #endregion

    #region MVVM Support (for backwards compatibility)

    private Task OnRenameRequestedMvvm(SolutionTreeNode node)
    {
        node.EditingName = node.Name;
        StartInlineEditMvvm(node, selectAll: false);
        return Task.CompletedTask;
    }

    private Task OnRenameProjectRequestedMvvm(SolutionTreeNode node)
    {
        node.EditingName = node.Name;
        StartInlineEditMvvm(node, selectAll: true);
        return Task.CompletedTask;
    }

    private static TreeViewItem? FindTreeViewItemForNode(ItemsControl itemsControl, object node)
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
        // Support MVP pattern
        if (e.Source is TextBox { DataContext: SolutionTreeNodeModel nodeModel } && nodeModel.IsEditing)
        {
            if (e.Key == Key.Enter)
            {
                CommitEditMvp(nodeModel);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                CancelEditMvp(nodeModel);
                e.Handled = true;
            }
            return;
        }

        // Support MVVM pattern
        if (e.Source is TextBox { DataContext: SolutionTreeNode node } && node.IsEditing)
        {
            if (e.Key == Key.Enter)
            {
                CommitEditMvvm(node);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                CancelEditMvvm(node);
                e.Handled = true;
            }
        }
    }

    private void CommitEditMvp(SolutionTreeNodeModel node)
    {
        if (node.HasValidationError)
            return;

        _editFocusAcquired = false;
        node.IsEditing = false;

        if (string.IsNullOrWhiteSpace(node.EditingName))
        {
            if (node.IsNew)
                InlineEditCancelled?.Invoke(this, node);
            return;
        }

        var newName = node.EditingName.Trim();
        InlineEditCompleted?.Invoke(this, new InlineEditCompletedEventArgs(node, newName, _currentEditMode));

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

    private void CancelEditMvp(SolutionTreeNodeModel node)
    {
        _editFocusAcquired = false;
        node.IsEditing = false;

        if (node.IsNew)
            InlineEditCancelled?.Invoke(this, node);
    }

    private void CommitEditMvvm(SolutionTreeNode node)
    {
        if (node.HasValidationError)
            return;

        _editFocusAcquired = false;
        node.IsEditing = false;

        if (string.IsNullOrWhiteSpace(node.EditingName))
        {
            if (node.IsNew)
                RemoveNodeMvvm(node);
            return;
        }

        var newName = node.EditingName.Trim();

        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        if (node.IsNew)
        {
            bool success;
            if (node.Kind == DotPilot.ViewModels.Tools.SolutionNodeKind.Folder)
                success = vm.CreateNewDirectory(node, newName);
            else
                success = vm.CreateNewFile(node, newName);

            if (!success)
            {
                RemoveNodeMvvm(node);
                return;
            }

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

    private void CancelEditMvvm(SolutionTreeNode node)
    {
        _editFocusAcquired = false;
        node.IsEditing = false;

        if (node.IsNew)
            RemoveNodeMvvm(node);
    }

    private void OnTreeViewTextBoxGotFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        // Support MVP pattern
        if (textBox.DataContext is SolutionTreeNodeModel nodeModel && nodeModel.IsEditing)
        {
            _editFocusAcquired = true;
            if (nodeModel.IsFile)
                SelectFileNameWithoutExtension(textBox, nodeModel.EditingName);
            else
                textBox.SelectAll();
            return;
        }

        // Support MVVM pattern
        if (textBox.DataContext is SolutionTreeNode node && node.IsEditing)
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

        // Support MVP pattern
        if (e.Source is TextBox { DataContext: SolutionTreeNodeModel nodeModel } && nodeModel.IsEditing)
        {
            CommitEditMvp(nodeModel);
            return;
        }

        // Support MVVM pattern
        if (e.Source is TextBox { DataContext: SolutionTreeNode node } && node.IsEditing)
        {
            CommitEditMvvm(node);
        }
    }

    private void OnEditTextBoxTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        // Support MVP pattern
        if (textBox.DataContext is SolutionTreeNodeModel nodeModel && nodeModel.IsEditing)
        {
            var parentPath = nodeModel.Parent?.IsProject == true
                ? Path.GetDirectoryName(nodeModel.Parent.FilePath)!
                : nodeModel.Parent?.FilePath ?? string.Empty;
            nodeModel.ValidateEditingName(parentPath, textBox.Text);
            return;
        }

        // Support MVVM pattern
        if (textBox.DataContext is SolutionTreeNode node && node.IsEditing)
        {
            var parentPath = node.Parent?.IsProject == true
                ? Path.GetDirectoryName(node.Parent.FilePath)!
                : node.Parent?.FilePath ?? string.Empty;
            node.ValidateEditingName(parentPath, textBox.Text);
        }
    }

    private void OnEditTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            e.Handled = true;
        }
    }

    private void RemoveNodeMvvm(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.RemoveNode(node);
    }

    private Task OnAddFileRequestedMvvm(SolutionTreeNode node)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return Task.CompletedTask;

        var newNode = vm.CreatePlaceholderNode(node, "NewFile.cs", DotPilot.ViewModels.Tools.SolutionNodeKind.CSharpFile);
        StartInlineEditMvvm(newNode, selectAll: true);
        return Task.CompletedTask;
    }

    private Task OnCreateDirectoryRequestedMvvm(SolutionTreeNode node)
    {
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return Task.CompletedTask;

        var newNode = vm.CreatePlaceholderNode(node, "NewFolder", DotPilot.ViewModels.Tools.SolutionNodeKind.Folder);
        StartInlineEditMvvm(newNode, selectAll: true);
        return Task.CompletedTask;
    }

    private void StartInlineEditMvvm(SolutionTreeNode node, bool selectAll)
    {
        node.EditingName = node.Name;

        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.SelectedNode = node;

        node.IsEditing = true;

        Dispatcher.UIThread.Post(async () =>
        {
            ExpandAncestorsMvvm(node);
            await Task.Delay(50);

            var treeViewItem = FindTreeViewItemForNode(SolutionTreeView, node);
            if (treeViewItem is null)
                return;

            var editTextBox = treeViewItem.FindDescendantOfType<TextBox>();
            if (editTextBox is null)
                return;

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

    private static void ExpandAncestorsMvvm(SolutionTreeNode node)
    {
        var parent = node.Parent;
        while (parent is not null)
        {
            parent.IsExpanded = true;
            parent = parent.Parent;
        }
    }

    private async Task OnDeleteRequestedMvvm(SolutionTreeNode node)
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

    private async Task OnDeleteMultipleRequestedMvvm(IReadOnlyList<SolutionTreeNode> nodes)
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

    private async Task OnRemoveFromSolutionRequestedMvvm(SolutionTreeNode node)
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

    private async Task OnAddExistingProjectRequestedMvvm(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            await vm.AddProjectToSolutionAsync();
    }

    private async Task OnDeleteProjectRequestedMvvm(SolutionTreeNode node)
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

    private async Task OnDeleteProjectsRequestedMvvm(IReadOnlyList<SolutionTreeNode> nodes)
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
        // MVP pattern
        if (DataContext is SolutionExplorerModel model)
        {
            if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
            {
                CopyRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.X && e.KeyModifiers == KeyModifiers.Control)
            {
                CutRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control)
            {
                var pasteTarget = model.SelectedNodes.FirstOrDefault(n => n.CanAddItems)
                                  ?? (model.SelectedNode?.Parent?.CanAddItems == true ? model.SelectedNode.Parent : null);
                if (pasteTarget is not null)
                    PasteRequested?.Invoke(this, pasteTarget);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.F2)
            {
                RenameRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Delete)
            {
                DeleteRequested?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            return;
        }

        // MVVM pattern
        if (DataContext is not SolutionExplorerToolViewModel vm)
            return;

        if (e.Key == Key.C && e.KeyModifiers == KeyModifiers.Control)
        {
            vm.CopyCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.X && e.KeyModifiers == KeyModifiers.Control)
        {
            vm.CutCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.V && e.KeyModifiers == KeyModifiers.Control)
        {
            var pasteTarget = vm.SelectedNodes.FirstOrDefault(n => n.CanAddItems)
                              ?? (vm.SelectedNode?.Parent?.CanAddItems == true ? vm.SelectedNode.Parent : null);
            if (pasteTarget is not null)
                await vm.PasteCommand.ExecuteAsync(pasteTarget);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F2)
        {
            if (vm.SelectedNodes.Count == 1)
            {
                var node = vm.SelectedNodes[0];
                if (node.IsFile)
                {
                    await OnRenameRequestedMvvm(node);
                    e.Handled = true;
                }
                else if (node.IsProject)
                {
                    await OnRenameProjectRequestedMvvm(node);
                    e.Handled = true;
                }
            }
            return;
        }

        if (e.Key == Key.Delete)
        {
            var projectNodes = vm.SelectedNodes.Where(n => n.IsProject).ToList();
            var deletableNodes = vm.SelectedNodes.Where(n => n.CanDelete).ToList();

            if (projectNodes.Count == 0 && deletableNodes.Count == 0)
                return;

            if (projectNodes.Count > 0)
            {
                if (projectNodes.Count == 1)
                    await OnDeleteProjectRequestedMvvm(projectNodes[0]);
                else
                    await OnDeleteProjectsRequestedMvvm(projectNodes);
            }

            if (deletableNodes.Count > 0)
            {
                if (deletableNodes.Count == 1)
                {
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        DeleteNodeWithoutConfirmationMvvm(deletableNodes[0]);
                    else
                        await OnDeleteRequestedMvvm(deletableNodes[0]);
                }
                else
                {
                    if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        DeleteNodesWithoutConfirmationMvvm(deletableNodes);
                    else
                        await OnDeleteMultipleRequestedMvvm(deletableNodes);
                }
            }

            e.Handled = true;
        }
    }

    private void DeleteNodeWithoutConfirmationMvvm(SolutionTreeNode node)
    {
        if (DataContext is SolutionExplorerToolViewModel vm)
            vm.DeleteItem(node);
    }

    private void DeleteNodesWithoutConfirmationMvvm(IReadOnlyList<SolutionTreeNode> nodes)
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

    private async Task OnPasteRequestedMvvm(SolutionTreeNode targetNode, IReadOnlyList<SolutionTreeNode> sourceNodes, DotPilot.ViewModels.Tools.ClipboardOperation operation)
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

    private ContextMenu CreateContextMenuMvvm(SolutionTreeNode node, SolutionExplorerToolViewModel vm)
    {
        var menu = new ContextMenu();

        if (node.IsFile || node.IsDirectory)
        {
            var copyItem = CreateMenuItem("Copy", MaterialIconKind.ContentCopy, new KeyGesture(Key.C, KeyModifiers.Control));
            copyItem.Click += (_, _) => vm.CopyCommand.Execute(null);
            menu.Items.Add(copyItem);

            var cutItem = CreateMenuItem("Cut", MaterialIconKind.ContentCut, new KeyGesture(Key.X, KeyModifiers.Control));
            cutItem.Click += (_, _) => vm.CutCommand.Execute(null);
            menu.Items.Add(cutItem);
        }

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

    private ContextMenu CreateMultiSelectContextMenuMvvm(IReadOnlyList<SolutionTreeNode> nodes, SolutionExplorerToolViewModel vm)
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

        var deletableNodes = nodes.Where(n => n.CanDelete).ToList();
        if (deletableNodes.Count > 0)
        {
            var deleteItem = CreateMenuItem($"Delete ({deletableNodes.Count} items)", MaterialIconKind.Delete);
            deleteItem.Click += async (_, _) => await OnDeleteMultipleRequestedMvvm(deletableNodes);
            menu.Items.Add(deleteItem);
        }

        var projectNodes = nodes.Where(n => n.IsProject).ToList();
        if (projectNodes.Count > 0)
        {
            var deleteProjectItem = CreateMenuItem($"Delete ({projectNodes.Count} projects)", MaterialIconKind.Delete);
            deleteProjectItem.Click += (_, _) => vm.DeleteProjectsCommand.Execute(projectNodes);
            menu.Items.Add(deleteProjectItem);
        }

        return menu;
    }

    #endregion
}
