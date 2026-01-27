using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DotPilot.Abstractions.Models;
using DotPilot.Ui.Models;
using DotPilot.Abstractions.Views;
using DotPilot.Ui.Views.Dialogs;
using Material.Icons;
using Material.Icons.Avalonia;

using SolutionTreeNode = DotPilot.Abstractions.Models.SolutionTreeNodeModel;

namespace DotPilot.Ui.Views.Tools;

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
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        // MVP pattern: presenter subscribes to view events, no MVVM subscriptions needed
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (SolutionTreeView.SelectedItem is SolutionTreeNodeModel node)
        {
            NodeDoubleClicked?.Invoke(this, node);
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

    private DotPilot.Ui.Presenters.Presenters.SolutionExplorerPresenter? GetPresenter()
    {
        // This is a workaround - in a proper MVP setup, the presenter would be injected
        // For now, we can't easily access it from the view
        return null;
    }

    #endregion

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

    private void OnTreeViewTextBoxGotFocus(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is SolutionTreeNodeModel nodeModel && nodeModel.IsEditing)
        {
            _editFocusAcquired = true;
            if (nodeModel.IsFile)
                SelectFileNameWithoutExtension(textBox, nodeModel.EditingName);
            else
                textBox.SelectAll();
        }
    }

    private void OnTreeViewTextBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!_editFocusAcquired)
            return;

        if (e.Source is TextBox { DataContext: SolutionTreeNodeModel nodeModel } && nodeModel.IsEditing)
        {
            CommitEditMvp(nodeModel);
        }
    }

    private void OnEditTextBoxTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (e.Source is not TextBox textBox)
            return;

        if (textBox.DataContext is SolutionTreeNodeModel nodeModel && nodeModel.IsEditing)
        {
            var parentPath = nodeModel.Parent?.IsProject == true
                ? Path.GetDirectoryName(nodeModel.Parent.FilePath)!
                : nodeModel.Parent?.FilePath ?? string.Empty;
            nodeModel.ValidateEditingName(parentPath, textBox.Text);
        }
    }

    private void OnEditTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            e.Handled = true;
        }
    }

    private void OnTreeViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not SolutionExplorerModel model)
            return;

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
