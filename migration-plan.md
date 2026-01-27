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

### Step 1: Delete Old ViewModels

Delete all `*ViewModel` classes that have been replaced by presenters:
- `MainWindowViewModel.cs`
- `SolutionExplorerToolViewModel.cs`
- `ErrorListToolViewModel.cs`
- `CallStackToolViewModel.cs`
- `LocalsToolViewModel.cs`
- `BuildOutputToolViewModel.cs`
- `DebugOutputToolViewModel.cs`
- `CodeEditorDocumentViewModel.cs`
- `WelcomeDocumentViewModel.cs`
- `DebugToolViewModel.cs`

### Step 2: Remove MVVM Dependencies

**DotPilot.ViewModels.csproj:**
```xml
<!-- Remove -->
<PackageReference Include="CommunityToolkit.Mvvm" Version="..." />
```

Note: Keep `CommunityToolkit.Mvvm` if using `ObservableCollection` from it, or switch to `System.Collections.ObjectModel.ObservableCollection`.

### Step 3: Rename Projects

| Old Name | New Name |
|----------|----------|
| `DotPilot.ViewModels` | `DotPilot.Presenters` |

Update in:
- `.csproj` file names
- `<RootNamespace>` and `<AssemblyName>` in csproj
- All `using` statements
- Solution file references
- `ServiceConfiguration.cs`

### Step 4: Update ViewLocator

Update `ViewLocator.cs` to only handle presenters (remove ViewModel support).

### Step 5: Update Documentation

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

### Phase 5: Code Editor
- [x] Create IEditorView interface
- [x] Create EditorPresenter
- [x] Completions work
- [x] Diagnostics work
- [x] Navigation works
- [x] No UI freezes

### Phase 6: Solution Explorer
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

### Phase 8: Cleanup
- [ ] Delete all old ViewModels
- [ ] Remove CommunityToolkit.Mvvm (if not needed)
- [ ] Rename DotPilot.ViewModels to DotPilot.Presenters
- [ ] Update all references
- [ ] Update documentation
- [ ] Final full testing pass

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
