# MVVM to MVP Migration Plan

This document outlines the complete migration strategy for converting DotPilot from MVVM to MVP architecture. The migration is designed to be incremental, allowing both patterns to coexist during the transition.

See [ARCHITECTURE.md](ARCHITECTURE.md) for the target architecture specification.

---

## Overview

### Current State
- **Pattern:** MVVM with CommunityToolkit.Mvvm
- **ViewModels:** 18+ classes, largest being MainWindowViewModel (880 lines)
- **Views:** 11+ classes with code-behind, largest being SolutionExplorerView (763 lines)
- **Models:** Records and immutable data structures in Core.Abstractions

### Target State
- **Pattern:** MVP with direct model binding
- **Presenters:** Business logic in presenter classes
- **Views:** Thin UI wrappers with interfaces
- **Models:** Observable data containers using C# 13 `field` keyword

### Migration Approach
1. Create foundation infrastructure (factories, base classes)
2. Migrate components from simplest to most complex
3. Both patterns coexist during migration
4. Final cleanup: rename projects, remove MVVM dependencies

---

## Phase 1: Foundation Infrastructure

**Goal:** Create the base infrastructure for MVP architecture.

### New Files to Create

| File | Purpose |
|------|---------|
| `Core/DotPilot.Core.Abstractions/Mvp/ObservableModel.cs` | Base class with C# 13 `field` keyword |
| `Core/DotPilot.Core.Abstractions/Mvp/IPresenter.cs` | Marker interface for presenters |
| `Core/DotPilot.Core.Abstractions/Mvp/IView.cs` | Base view interface |
| `Core/DotPilot.Core.Abstractions/Mvp/IDockableView.cs` | Dockable view abstraction |
| `Core/DotPilot.Core.Abstractions/Mvp/IDockView.cs` | Dock management interface |
| `Presentation/DotPilot.Views/Mvp/IViewFactory.cs` | View creation interface |
| `Presentation/DotPilot.Views/Mvp/AvaloniaViewFactory.cs` | Avalonia implementation |
| `Presentation/DotPilot.Views/Mvp/AvaloniaDockView.cs` | Wraps Dock.Avalonia |
| `Presentation/DotPilot.ViewModels/Presenters/IPresenterFactory.cs` | Presenter creation interface |
| `Presentation/DotPilot.ViewModels/Presenters/PresenterFactory.cs` | DI-based implementation |

### Implementation Details

**ObservableModel.cs:**
```csharp
public abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
```

**IView.cs:**
```csharp
public interface IView
{
    object? DataContext { get; set; }
}
```

**IDockableView.cs:**
```csharp
public interface IDockableView : IView
{
    string Title { get; set; }
    bool CanClose { get; }
    bool CanFloat { get; }
}
```

**IDockView.cs:**
```csharp
public interface IDockView
{
    void AddDocument(IDockableView view);
    void AddTool(IDockableView view, DockPosition position);
    void CloseDocument(IDockableView view);
    void ActivateDocument(IDockableView view);
    IDockableView? ActiveDocument { get; }

    event EventHandler<DockableEventArgs>? DocumentActivated;
    event EventHandler<DockableEventArgs>? DocumentClosed;
}

public enum DockPosition { Left, Right, Bottom, Top }
```

### Files to Modify

| File | Change |
|------|--------|
| `ServiceConfiguration.cs` | Register MVP infrastructure services |
| `ViewLocator.cs` | Support both presenters and ViewModels |

### Verification
- `dotnet build Source/DotPilot.slnx` - 0 warnings
- All existing functionality continues to work

---

## Phase 2: Pilot Migration - Simple Tool Windows

**Goal:** Validate the pattern with the simplest components.

### Target Components (in order of complexity)

1. **CallStackToolViewModel** (110 lines) → CallStackPresenter
2. **LocalsToolViewModel** (similar) → LocalsPresenter
3. **BuildOutputToolViewModel** → BuildOutputPresenter
4. **DebugOutputToolViewModel** → DebugOutputPresenter

### Pattern for Each Component

**Model:**
```csharp
public class CallStackModel : ObservableModel
{
    public ObservableCollection<StackFrameModel> Frames { get; } = new();
    public StackFrameModel? SelectedFrame { get; set => SetProperty(ref field, value); }
}
```

**View Interface:**
```csharp
public interface ICallStackView : IDockableView
{
    event EventHandler<StackFrameModel>? FrameDoubleClicked;
}
```

**Presenter:**
```csharp
public class CallStackPresenter : ICallStackPresenter
{
    public ICallStackView View { get; }
    public CallStackModel Model { get; }

    public CallStackPresenter(
        IViewFactory viewFactory,
        IDebugService debugService,
        IMessenger messenger)
    {
        Model = new CallStackModel();
        View = viewFactory.CreateCallStackView();
        View.DataContext = Model;

        View.FrameDoubleClicked += OnFrameDoubleClicked;
        debugService.Stopped += OnDebuggerStopped;
    }

    private void OnFrameDoubleClicked(object? sender, StackFrameModel frame)
    {
        // Navigate to source location
    }

    private void OnDebuggerStopped(object? sender, StoppedEventArgs e)
    {
        // Update Model.Frames from debugger state
    }
}
```

### New Files per Component

| Component | Files |
|-----------|-------|
| CallStack | `Models/Mvp/CallStackModel.cs`, `Views/Tools/ICallStackView.cs`, `Presenters/CallStackPresenter.cs` |
| Locals | `Models/Mvp/LocalsModel.cs`, `Views/Tools/ILocalsView.cs`, `Presenters/LocalsPresenter.cs` |
| BuildOutput | `Models/Mvp/BuildOutputModel.cs`, `Views/Tools/IBuildOutputView.cs`, `Presenters/BuildOutputPresenter.cs` |
| DebugOutput | `Models/Mvp/DebugOutputModel.cs`, `Views/Tools/IDebugOutputView.cs`, `Presenters/DebugOutputPresenter.cs` |

### Verification
- Debug tools show stack frames and local variables during debugging
- Output windows display build/debug output correctly
- Tool window docking still works

---

## Phase 3: Error List Migration

**Goal:** Migrate a medium-complexity component with filtering logic.

### Current State
- `ErrorListToolViewModel.cs` - 225 lines
- Filtering by errors/warnings/messages
- Navigation to source locations
- Grouping and sorting

### New Files

| File | Purpose |
|------|---------|
| `Models/Mvp/ErrorListModel.cs` | Observable model with diagnostics and filter flags |
| `Views/Tools/IErrorListView.cs` | View interface with events |
| `Presenters/ErrorListPresenter.cs` | Filter logic, navigation handling |

### ErrorListModel

```csharp
public class ErrorListModel : ObservableModel
{
    public ObservableCollection<DiagnosticItem> AllDiagnostics { get; } = new();
    public ObservableCollection<DiagnosticItem> FilteredDiagnostics { get; } = new();

    public bool ShowErrors { get; set => SetProperty(ref field, value); } = true;
    public bool ShowWarnings { get; set => SetProperty(ref field, value); } = true;
    public bool ShowMessages { get; set => SetProperty(ref field, value); } = true;

    public int ErrorCount { get; set => SetProperty(ref field, value); }
    public int WarningCount { get; set => SetProperty(ref field, value); }
    public int MessageCount { get; set => SetProperty(ref field, value); }
}
```

### IErrorListView

```csharp
public interface IErrorListView : IDockableView
{
    event EventHandler<DiagnosticItem>? DiagnosticDoubleClicked;
    event EventHandler? ShowErrorsToggled;
    event EventHandler? ShowWarningsToggled;
    event EventHandler? ShowMessagesToggled;
}
```

### Verification
- Filter toggles work correctly
- Counts update properly
- Double-click navigates to source location
- Diagnostics update when documents change

---

## Phase 4: AppModel and Shared State

**Goal:** Create central state management that presenters share.

### AppModel Structure

```csharp
public class AppModel : ObservableModel
{
    public WorkspaceModel? Workspace { get; set => SetProperty(ref field, value); }
    public PreferencesModel Preferences { get; } = new();
}

public class WorkspaceModel : ObservableModel
{
    public SolutionModel? Solution { get; set => SetProperty(ref field, value); }
    public ObservableCollection<DocumentModel> OpenDocuments { get; } = new();
    public DocumentModel? ActiveDocument { get; set => SetProperty(ref field, value); }
    public BuildModel Build { get; } = new();
    public DebugModel Debug { get; } = new();
}

public class SolutionModel : ObservableModel
{
    public string Name { get; set => SetProperty(ref field, value); }
    public string FilePath { get; set => SetProperty(ref field, value); }
    public ObservableCollection<ProjectModel> Projects { get; } = new();
    public ObservableCollection<SolutionFolderModel> Folders { get; } = new();
}

public class DocumentModel : ObservableModel
{
    public string FilePath { get; set => SetProperty(ref field, value); }
    public string FileName { get; set => SetProperty(ref field, value); }
    public bool IsDirty { get; set => SetProperty(ref field, value); }
    public int CaretLine { get; set => SetProperty(ref field, value); }
    public int CaretColumn { get; set => SetProperty(ref field, value); }
}
```

### New Files

| File | Purpose |
|------|---------|
| `Models/Mvp/AppModel.cs` | Root application model |
| `Models/Mvp/WorkspaceModel.cs` | Workspace state |
| `Models/Mvp/SolutionModel.cs` | Solution structure |
| `Models/Mvp/ProjectModel.cs` | Project structure |
| `Models/Mvp/DocumentModel.cs` | Open document state |
| `Models/Mvp/BuildModel.cs` | Build state |
| `Models/Mvp/DebugModel.cs` | Debug session state |

### Registration

```csharp
services.AddSingleton<AppModel>();
```

### Migration of Existing Presenters
- Update Phase 2-3 presenters to inject `AppModel`
- Replace local state with references to shared models

### Verification
- State is properly shared between presenters
- Opening/closing documents updates `WorkspaceModel.OpenDocuments`
- Active document tracking works correctly

---

## Phase 5: Code Editor Migration

**Goal:** Migrate the most critical component with heavy service integration.

### Current State
- `CodeEditorDocumentView.axaml.cs` - 392 lines
- `CodeEditorDocumentViewModel.cs` - Complex service coordination
- Roslyn integration for completions, diagnostics, navigation
- Heavy async/await usage

### Key Changes

1. Move service subscriptions from View code-behind to Presenter
2. Use background worker pattern for Roslyn operations
3. View becomes thin wrapper for AvaloniaEdit
4. Use existing `IRoslynBackgroundWorkService` pattern

### New Files

| File | Purpose |
|------|---------|
| `Views/Documents/IEditorView.cs` | Editor view interface |
| `Presenters/EditorPresenter.cs` | All editor business logic |

### IEditorView Interface

```csharp
public interface IEditorView : IDockableView
{
    void SetContent(string text);
    string GetContent();
    void NavigateTo(int line, int column);
    Point GetCaretPosition();
    int CaretOffset { get; }

    void ShowCompletionPopup(IReadOnlyList<CompletionItem> items, Point position);
    void CloseCompletionPopup();
    void ShowSignatureHelp(SignatureHelpResult result, Point position);
    void CloseSignatureHelp();

    void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics);
    void HighlightReferences(IReadOnlyList<DocumentHighlight> highlights);
    void ClearHighlights();

    event EventHandler<TextChangedEventArgs>? TextChanged;
    event EventHandler<CaretPositionChangedEventArgs>? CaretPositionChanged;
    event EventHandler<KeyEventArgs>? KeyPressed;
    event EventHandler? CompletionItemSelected;
    event EventHandler? GoToDefinitionRequested;
    event EventHandler? GoToImplementationRequested;
    event EventHandler? FindReferencesRequested;
}
```

### EditorPresenter Pattern

```csharp
public class EditorPresenter : IEditorPresenter
{
    private readonly IEditorView _view;
    private readonly DocumentModel _model;
    private readonly IRoslynBackgroundWorkService _roslynService;
    private readonly AppModel _appModel;

    private Guid? _pendingCompletionRequest;
    private Guid? _pendingDiagnosticsRequest;

    public IEditorView View => _view;
    public DocumentModel Model => _model;

    public EditorPresenter(
        IViewFactory viewFactory,
        DocumentModel model,
        IRoslynBackgroundWorkService roslynService,
        AppModel appModel)
    {
        _model = model;
        _roslynService = roslynService;
        _appModel = appModel;

        _view = viewFactory.CreateEditorView();
        _view.DataContext = _model;

        // Subscribe to view events
        _view.TextChanged += OnTextChanged;
        _view.CaretPositionChanged += OnCaretPositionChanged;
        _view.KeyPressed += OnKeyPressed;
        _view.GoToDefinitionRequested += OnGoToDefinitionRequested;

        // Subscribe to background service events
        _roslynService.CompletionReceived += OnCompletionReceived;
        _roslynService.DiagnosticsReceived += OnDiagnosticsReceived;
        _roslynService.GoToDefinitionReceived += OnGoToDefinitionReceived;
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        _model.IsDirty = true;
        RequestDiagnostics();
    }

    private void OnKeyPressed(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && e.Modifiers == KeyModifiers.Control)
        {
            var request = new CompletionRequest(
                _model.FilePath,
                _model.CaretLine,
                _model.CaretColumn,
                _view.GetContent(),
                CompletionTriggerKind.Invoked,
                triggerChar: null,
                filterText: "",
                startOffset: _view.CaretOffset);

            _pendingCompletionRequest = _roslynService.Request(request);
        }
    }

    private void OnCompletionReceived(object? sender, CompletionResult result)
    {
        if (result.RequestId != _pendingCompletionRequest) return;
        if (!result.Success || result.Items is null) return;

        _view.ShowCompletionPopup(result.Items, _view.GetCaretPosition());
    }

    // ... more event handlers
}
```

### Verification
- Code completion works (Ctrl+Space)
- Diagnostics appear in editor
- Go to definition (F12) works
- Find references (Shift+F12) works
- Document dirty state tracks correctly
- No UI freezes during Roslyn operations

---

## Phase 6: Solution Explorer Migration

**Goal:** Migrate the most complex tool window.

### Current State
- `SolutionExplorerToolViewModel.cs` - 943 lines
- `SolutionExplorerView.axaml.cs` - 763 lines
- Tree management logic
- Inline editing coordination
- Context menus and clipboard operations
- File system operations

### Key Challenges

1. **Tree management** - Complex expand/collapse state
2. **Inline editing** - Rename coordination between view and presenter
3. **Context menus** - Dynamic menu generation
4. **Clipboard** - Copy/paste file operations
5. **File system** - Create, delete, move files/folders

### Strategy

- All business logic moves to presenter
- View handles only UI mechanics (TreeView rendering, context menu display, inline edit textbox)
- Presenter coordinates inline editing via view methods

### New Files

| File | Purpose |
|------|---------|
| `Models/Mvp/SolutionTreeModel.cs` | Tree structure model |
| `Models/Mvp/SolutionTreeItemModel.cs` | Individual tree item |
| `Views/Tools/ISolutionExplorerView.cs` | View interface |
| `Presenters/SolutionExplorerPresenter.cs` | All tree logic |

### ISolutionExplorerView

```csharp
public interface ISolutionExplorerView : IDockableView
{
    void ExpandItem(SolutionTreeItemModel item);
    void CollapseItem(SolutionTreeItemModel item);
    void ScrollToItem(SolutionTreeItemModel item);
    void BeginInlineEdit(SolutionTreeItemModel item);
    void EndInlineEdit();

    void ShowContextMenu(IReadOnlyList<ContextMenuItem> items, Point position);

    event EventHandler<SolutionTreeItemModel>? ItemDoubleClicked;
    event EventHandler<SolutionTreeItemModel>? ItemSelected;
    event EventHandler<ExpandedChangedEventArgs>? ItemExpandedChanged;
    event EventHandler<InlineEditEventArgs>? InlineEditCompleted;
    event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;
    event EventHandler<DragDropEventArgs>? ItemDropped;
}
```

### Verification
- Tree displays solution structure correctly
- Expand/collapse state preserved
- Double-click opens files
- Right-click context menu works
- Rename (F2) inline editing works
- Add/delete files and folders works
- Copy/paste works
- Drag and drop works (if previously supported)

---

## Phase 7: Main Window Migration

**Goal:** Migrate the application orchestrator.

### Current State
- `MainWindowViewModel.cs` - 880 lines
- Application lifecycle management
- Menu commands
- Toolbar commands
- Shortcut handling
- Document management
- Tool window management

### New Structure

```csharp
public class MainPresenter : IMainPresenter
{
    private readonly AppModel _appModel;
    private readonly IMainView _view;
    private readonly IDockView _dockView;
    private readonly IPresenterFactory _presenterFactory;
    private readonly IShortcutManager _shortcutManager;

    private readonly Dictionary<string, IEditorPresenter> _editorPresenters = new();

    // Tool presenters
    private readonly ISolutionExplorerPresenter _solutionExplorer;
    private readonly IErrorListPresenter _errorList;
    // ...

    public MainPresenter(
        AppModel appModel,
        IViewFactory viewFactory,
        IPresenterFactory presenterFactory,
        IShortcutManager shortcutManager,
        ISolutionService solutionService,
        IBuildService buildService,
        IDebugService debugService)
    {
        _appModel = appModel;
        _presenterFactory = presenterFactory;
        _shortcutManager = shortcutManager;

        _view = viewFactory.CreateMainView();
        _dockView = _view.DockView;

        // Initialize tool presenters
        _solutionExplorer = _presenterFactory.CreateSolutionExplorerPresenter();
        _dockView.AddTool(_solutionExplorer.View, DockPosition.Right);

        _errorList = _presenterFactory.CreateErrorListPresenter();
        _dockView.AddTool(_errorList.View, DockPosition.Bottom);

        // Subscribe to events
        _view.OpenSolutionRequested += OnOpenSolutionRequested;
        _view.NewProjectRequested += OnNewProjectRequested;
        _shortcutManager.BuildSolutionRequested += OnBuildSolutionRequested;
        _shortcutManager.StartDebuggingRequested += OnStartDebuggingRequested;

        _dockView.DocumentActivated += OnDocumentActivated;
        _dockView.DocumentClosed += OnDocumentClosed;
    }

    private void OnOpenDocumentRequested(object? sender, string filePath)
    {
        // Check if already open
        var existing = _appModel.Workspace?.OpenDocuments
            .FirstOrDefault(d => d.FilePath == filePath);

        if (existing is not null)
        {
            var presenter = _editorPresenters[filePath];
            _dockView.ActivateDocument(presenter.View);
            return;
        }

        // Create new document
        var model = new DocumentModel { FilePath = filePath };
        var presenter = _presenterFactory.CreateEditorPresenter(model);

        _appModel.Workspace?.OpenDocuments.Add(model);
        _editorPresenters[filePath] = presenter;
        _dockView.AddDocument(presenter.View);
    }
}
```

### IMainView

```csharp
public interface IMainView : IView
{
    IDockView DockView { get; }

    void SetTitle(string title);
    void ShowStatusMessage(string message);
    void ShowChordState(string chord);
    void ClearChordState();

    event EventHandler? OpenSolutionRequested;
    event EventHandler? NewProjectRequested;
    event EventHandler? CloseRequested;
    event EventHandler? PreferencesRequested;
}
```

### Verification
- Application starts and shows main window
- Open solution workflow works
- Menu items trigger correct actions
- Toolbar buttons work
- Keyboard shortcuts work
- Document tab switching works
- Tool windows show/hide correctly
- Status bar updates
- Chord state indicator works

---

## Phase 8: Cleanup and Project Renaming

**Goal:** Remove MVVM artifacts and rename projects.

### Step 1: Replace Dock.Model.Mvvm with Dock.Model.Avalonia ✓

**Completed:**
- Changed package reference from `Dock.Model.Mvvm` to `Dock.Model.Avalonia` (version 11.3.8)
- Updated imports from `Dock.Model.Mvvm.Controls` to `Dock.Model.Avalonia.Controls`
- Updated `ToolViewModelBase` and `DocumentViewModelBase` to use new base classes
- Implemented manual `INotifyPropertyChanged` (Dock.Model.Avalonia uses Avalonia's property system, not INPC)

**Key difference:** Dock.Model.Avalonia requires explicitly setting the `Content` property on dockables. Added `DocumentViewFactory` delegate to create views for documents.

### Step 2: Delete Tool ViewModels ✓

Deleted tool ViewModels replaced by MVP presenters (~1,445 lines removed):
- [x] `SolutionExplorerToolViewModel.cs` (943 lines)
- [x] `ErrorListToolViewModel.cs` (225 lines)
- [x] `CallStackToolViewModel.cs` (110 lines)
- [x] `LocalsToolViewModel.cs` (95 lines)
- [x] `BuildOutputToolViewModel.cs` (28 lines)
- [x] `DebugOutputToolViewModel.cs` (28 lines)
- [x] `OutputToolViewModelBase.cs` (~50 lines)

### Step 3: Update DotPilotDockFactory ✓

- Factory now uses presenters for tools (gets presenter, sets `Content = presenterView as Control`)
- Added `DocumentViewFactory` delegate for creating document views
- Documents (Welcome, CodeEditor) get their Content set via the view factory

### Step 4: Update ServiceConfiguration ✓

- Removed tool ViewModel registrations
- Made presenters singletons (dock needs same instance)
- Added `DocumentViewFactory` delegate registration

### Step 5: Update Views ✓

- Updated XAML files to use `models:` namespace from `DotPilot.Core.Abstractions.Mvp.Models`
- Removed MVVM code paths from view code-behind files
- Views now bind directly to MVP models

### Remaining Tasks

#### Delete Remaining ViewModels
- [ ] `MainWindowViewModel.cs` - Still in use, needs MainPresenter to fully replace
- [ ] `CodeEditorDocumentViewModel.cs` - Still used as document wrapper
- [ ] `WelcomeDocumentViewModel.cs` - Still used as document wrapper
- [ ] `DebugToolViewModel.cs` - No presenter yet

#### Remove MVVM Dependencies
**DotPilot.ViewModels.csproj:**
```xml
<!-- Remove when no longer needed -->
<PackageReference Include="CommunityToolkit.Mvvm" Version="..." />
```

Note: Currently still needed for `ObservableCollection` usage in some ViewModels.

#### Rename Projects (Future)

| Old Name | New Name |
|----------|----------|
| `DotPilot.ViewModels` | `DotPilot.Presenters` |

Update in:
- `.csproj` file names
- `<RootNamespace>` and `<AssemblyName>` in csproj
- All `using` statements
- Solution file references
- `ServiceConfiguration.cs`

#### Update Documentation
- Update `ARCHITECTURE.md` if needed
- Update `CLAUDE.md` project structure
- Archive or delete this migration plan

### Verification
- `dotnet build Source/DotPilot.slnx` - 0 warnings
- Full application testing:
  - Open solution
  - Navigate code (F12, Shift+F12)
  - Build (Ctrl+Shift+B)
  - Debug (F5, breakpoints, step through)
  - All tool windows functional
  - All keyboard shortcuts work

---

## Phase 9: Final Migration

**Goal:** Complete the MVP migration by switching to MainPresenter as the primary entry point, removing all remaining MVVM ViewModels, and renaming the project.

### Current State Analysis

**Remaining ViewModel Files:**
| File | Lines | Status |
|------|-------|--------|
| `MainWindowViewModel.cs` | 880 | MainPresenter exists with identical functionality |
| `DebugToolViewModel.cs` | 253 | Functionality duplicated in MainPresenter |
| `CodeEditorDocumentViewModel.cs` | 123 | Thin dock wrapper, keep but simplify |
| `WelcomeDocumentViewModel.cs` | 82 | Thin dock wrapper, keep but simplify |
| `ViewModelBase.cs` | ~20 | Delete when MainWindowViewModel removed |
| `ToolViewModelBase.cs` | ~10 | Keep for dock integration |
| `DocumentViewModelBase.cs` | ~40 | Keep for dock integration |

**Dependencies on CommunityToolkit.Mvvm:**
- `MainWindowViewModel` - `[ObservableProperty]`, `[RelayCommand]`, `ObservableObject`
- `ViewModelBase` - extends `ObservableObject`

### Step 1: Switch MainWindow to use MainPresenter

The `MainPresenter` already contains all functionality from `MainWindowViewModel`. The switch requires updating how the main window is initialized.

**Files to modify:**

1. **App.axaml.cs** - Change entry point:
```csharp
// Before:
var mainWindow = new MainWindow
{
    DataContext = Services.GetRequiredService<MainWindowViewModel>()
};

// After:
var presenter = Services.GetRequiredService<MainPresenter>();
var mainWindow = presenter.View as MainWindow;
```

2. **MainWindow.axaml** - Change DataType:
```xml
<!-- Before -->
x:DataType="vm:MainWindowViewModel"

<!-- After -->
xmlns:models="using:DotPilot.Core.Abstractions.Mvp.Models"
x:DataType="models:MainModel"
```

3. **MainWindow.axaml.cs** - Update references:
   - Remove `MainWindowViewModel` casts
   - Use `MainModel` for data context
   - Get presenter instance for method calls

4. **ServiceConfiguration.cs**:
   - Remove `MainWindowViewModel` registration
   - Ensure `MainPresenter` is singleton

### Step 2: Delete MainWindowViewModel

After Step 1 is verified working:
- Delete `Source/Presentation/DotPilot.ViewModels/MainWindowViewModel.cs` (880 lines)

### Step 3: Delete DebugToolViewModel

Analysis shows `DebugToolViewModel` provides:
- Debug state tracking (already in `MainModel.DebugState`)
- Debug commands (already in `MainPresenter`)
- Button enable/disable states (already in `MainModel.CanStart/CanStop/CanStep`)

The functionality is fully duplicated. Delete without replacement:
- Delete `Source/Presentation/DotPilot.ViewModels/Tools/DebugToolViewModel.cs` (253 lines)
- Remove registration from `ServiceConfiguration.cs`
- Remove any view references

### Step 4: Simplify Document ViewModels

`CodeEditorDocumentViewModel` and `WelcomeDocumentViewModel` serve as dock wrappers (extend `Document` from Dock.Model.Avalonia). They should remain but be simplified:

**CodeEditorDocumentViewModel:**
- Keep: File path, caret position, scroll position, font size, document content
- Keep: Extends `DocumentViewModelBase` which extends `Document`
- No MVVM dependencies (already using manual `INotifyPropertyChanged`)

**WelcomeDocumentViewModel:**
- Keep: Recent solutions display, open solution commands
- Keep: Extends `Document`
- Has manual `ICommand` implementations (no MVVM dependency)

Both are already compatible - no changes needed.

### Step 5: Remove CommunityToolkit.Mvvm Dependency

After deleting `MainWindowViewModel`, check remaining usages:

```bash
grep -r "CommunityToolkit.Mvvm" Source/
```

**Expected remaining usages:**
- `ViewModelBase.cs` - Will be deleted
- `DotPilot.ViewModels.csproj` - Package reference to remove

**DotPilot.ViewModels.csproj:**
```xml
<!-- Remove -->
<PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.0" />
```

### Step 6: Clean Up Base Classes

After removing MVVM dependencies:

1. **Delete `ViewModelBase.cs`** - Only used by `MainWindowViewModel`

2. **Keep `ToolViewModelBase.cs`** - Extends `Dock.Model.Avalonia.Controls.Tool`
   - Used by presenters as dock wrapper

3. **Keep `DocumentViewModelBase.cs`** - Extends `Dock.Model.Avalonia.Controls.Document`
   - Used by `CodeEditorDocumentViewModel`

### Step 7: Rename Project

Rename `DotPilot.ViewModels` to `DotPilot.Presenters`:

1. **Rename folder:**
   ```bash
   mv Source/Presentation/DotPilot.ViewModels Source/Presentation/DotPilot.Presenters
   ```

2. **Rename csproj file:**
   ```bash
   mv Source/Presentation/DotPilot.Presenters/DotPilot.ViewModels.csproj \
      Source/Presentation/DotPilot.Presenters/DotPilot.Presenters.csproj
   ```

3. **Update csproj content:**
   ```xml
   <RootNamespace>DotPilot.Presenters</RootNamespace>
   <AssemblyName>DotPilot.Presenters</AssemblyName>
   ```

4. **Update solution file (`DotPilot.slnx`):**
   - Change project path reference

5. **Update all `using` statements:**
   ```csharp
   // Before
   using DotPilot.ViewModels;
   using DotPilot.ViewModels.Dock;
   using DotPilot.ViewModels.Presenters;

   // After
   using DotPilot.Presenters;
   using DotPilot.Presenters.Dock;
   using DotPilot.Presenters;  // Presenters folder becomes root
   ```

6. **Update namespace declarations** in all files under the renamed project

7. **Update project references** in:
   - `DotPilot.App.csproj`
   - `DotPilot.Views.csproj`

### Step 8: Final Testing and Documentation

1. **Build verification:**
   ```bash
   dotnet build Source/DotPilot.slnx
   ```
   - 0 errors, 0 warnings

2. **Functional testing:**
   - Application starts
   - Welcome screen displays
   - Open solution works
   - Code editor opens files
   - IntelliSense works (completions, diagnostics)
   - Build works (Ctrl+Shift+B)
   - Debug works (F5, breakpoints, stepping)
   - All tool windows work (Solution Explorer, Error List, Output, etc.)
   - All keyboard shortcuts work
   - Navigation history works (Ctrl+-, Ctrl+Shift+-)

3. **Documentation updates:**
   - Update `CLAUDE.md` project structure
   - Update `ARCHITECTURE.md` if needed
   - Archive this migration plan (move to `docs/` or delete)

### Summary of Changes

**Files to Delete (~1,153 lines):**
| File | Lines |
|------|-------|
| `MainWindowViewModel.cs` | 880 |
| `DebugToolViewModel.cs` | 253 |
| `ViewModelBase.cs` | ~20 |
| **Total** | ~1,153 |

**Files to Modify:**
- `App.axaml.cs` - Entry point
- `MainWindow.axaml` - DataType binding
- `MainWindow.axaml.cs` - Remove ViewModel references
- `ServiceConfiguration.cs` - Remove registrations
- `DotPilot.ViewModels.csproj` - Remove MVVM package, rename
- `DotPilot.slnx` - Update project path
- All files with `using DotPilot.ViewModels` - Update namespace

**Files to Keep (dock wrappers):**
- `CodeEditorDocumentViewModel.cs`
- `WelcomeDocumentViewModel.cs`
- `ToolViewModelBase.cs`
- `DocumentViewModelBase.cs`
- `DotPilotDockFactory.cs`

### Post-Migration State

After Phase 9:
- **No MVVM dependencies** - CommunityToolkit.Mvvm removed
- **Clean MVP architecture** - Presenters contain all business logic
- **Project renamed** - `DotPilot.Presenters` reflects actual purpose
- **~2,600 lines deleted** total across Phase 8 and 9
- **Architecture matches ARCHITECTURE.md specification**

---

## Migration Checklist

### Phase 1: Foundation ✓
- [x] Create `ObservableModel` base class
- [x] Create `IView`, `IDockableView`, `IDockView` interfaces
- [x] Create `IViewFactory` and `AvaloniaViewFactory`
- [x] Create `AvaloniaDockView` wrapper
- [x] Create `IPresenterFactory` and `PresenterFactory`
- [x] Register services in DI
- [x] Build succeeds with 0 warnings

### Phase 2: Simple Tool Windows ✓
- [x] Migrate CallStackToolViewModel
- [x] Migrate LocalsToolViewModel
- [x] Migrate BuildOutputToolViewModel
- [x] Migrate DebugOutputToolViewModel
- [x] All debug tools work correctly

### Phase 3: Error List ✓
- [x] Create ErrorListModel
- [x] Create IErrorListView
- [x] Create ErrorListPresenter
- [x] Filtering and navigation work

### Phase 4: AppModel ✓
- [x] Create AppModel and child models
- [x] Register as singleton
- [x] Update existing presenters to use AppModel
- [x] Shared state works correctly

### Phase 5: Code Editor ✓
- [x] Create IEditorView interface
- [x] Create EditorPresenter
- [x] Completions work
- [x] Diagnostics work
- [x] Navigation works
- [x] No UI freezes

### Phase 6: Solution Explorer ✓
- [x] Create ISolutionExplorerView
- [x] Create SolutionExplorerPresenter
- [x] Tree operations work
- [x] Inline editing works
- [x] Context menus work
- [x] File operations work

### Phase 7: Main Window ✓
- [x] Create IMainView
- [x] Create MainPresenter
- [x] Application lifecycle works
- [x] All menus work
- [x] All shortcuts work
- [x] Document management works

### Phase 8: Cleanup ✓
- [x] Replace Dock.Model.Mvvm with Dock.Model.Avalonia
- [x] Delete tool ViewModels (7 files, ~1,445 lines)
- [x] Update DotPilotDockFactory to use presenters
- [x] Update ServiceConfiguration
- [x] Update view XAML and code-behind files
- [x] Complete Phase 9 below

### Phase 9: Final Migration ✓
- [x] Switch MainWindow to use MainPresenter (Step 1)
- [x] Delete MainWindowViewModel (Step 2)
- [x] Delete DebugToolViewModel (Step 3)
- [x] Simplify document ViewModels (Step 4)
- [x] Remove CommunityToolkit.Mvvm dependency (Step 5)
- [x] Clean up base classes (Step 6)
- [x] Rename project to DotPilot.Presenters (Step 7)
- [x] Final testing and documentation (Step 8)

## Migration Complete

The MVVM to MVP migration has been successfully completed:

- **CommunityToolkit.Mvvm dependency removed** from all projects
- **Project renamed** from `DotPilot.ViewModels` to `DotPilot.Presenters`
- **~2,600 lines deleted** across Phase 8 and 9
- **Clean MVP architecture** with presenters containing all business logic
- **MainWindow uses MainPresenter** with event-based communication
- **All view commands converted** to Click handlers that raise events
- **Build succeeds** with 0 errors, 0 warnings

---

## Risk Mitigation

| Risk | Mitigation |
|------|------------|
| Dock.Avalonia compatibility | Views implement both IView and IDockable |
| Feature regression | Test each phase thoroughly before moving on |
| C# 13 `field` keyword issues | Can fall back to explicit backing fields |
| Async operations in UI | Use background worker pattern consistently |
| Large file migrations | Break into smaller commits, one component at a time |

---

## Notes

- Each phase should be a separate set of commits
- Do not proceed to next phase until current phase is fully working
- Keep both patterns working during migration (no big-bang switch)
- Run full test suite (when available) after each phase
