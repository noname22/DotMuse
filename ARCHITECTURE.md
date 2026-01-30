# DotPilot Architecture

DotPilot uses an MVP+ (Model-View-Presenter Plus) architecture. This is a strict variant of MVP where views are passive—they bind to the model and execute commands from the presenter, but have no reference back to the presenter. This document describes the pattern and its conventions.

## Overview

```
┌─────────────────────────────────────────────────────────────────────┐
│                        AppModel (singleton)                         │
│  - Workspace: WorkspaceModel?                                       │
│  - Preferences: PreferencesModel                                    │
└─────────────────────────────────────────────────────────────────────┘
                              ▲
                              │ observes/modifies
                              │
┌─────────────┐        ┌──────┴──────┐        ┌─────────────┐
│    View     │◄───────│  Presenter  │───────►│   Service   │
│  (IView)    │  owns  │(IPresenter) │        │ (IService)  │
└──────┬──────┘        └─────────────┘        └─────────────┘
       │                      │
       │ binds                │ creates
       ▼                      ▼
┌─────────────┐        ┌─────────────┐
│    Model    │◄───────│    Model    │
│(Observable) │        │  (ad-hoc)   │
└─────────────┘        └─────────────┘

Note: Arrows show ownership/references. The View does NOT have a
reference back to the Presenter. The Presenter calls View methods
and subscribes to View events.
```

## Layers

### Model

Models are observable data containers with no logic. They use the `field` keyword (C# 13) for clean property definitions.

**Rules:**
- Models inherit from `ObservableModel`
- Properties use `SetProperty` for change notification
- Collections use `ObservableCollection<T>`
- No methods (except property accessors)
- No event subscriptions
- No business logic
- No interfaces (they're pure data, never mocked)

```csharp
public class DocumentModel : ObservableModel
{
    public string FilePath { get; set => SetProperty(ref field, value); }
    public bool IsDirty { get; set => SetProperty(ref field, value); }
    public int CaretLine { get; set => SetProperty(ref field, value); }
    public int CaretColumn { get; set => SetProperty(ref field, value); }
}
```

**Base class:**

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

### View

Views are the UI layer. They are passive—they display the model, update it through binding, and do what they're told by the presenter. Views have **no reference to the presenter**; they only know about the model.

**Rules:**
- Views implement an interface (e.g., `IEditorView`)
- Views bind directly to model properties (one-way or two-way)
- Views have **no reference** to the presenter or any services
- Views expose methods that the presenter calls to command the view
- Views expose events that the presenter subscribes to for user interactions
- Views contain **no business logic**—they don't decide what to do, they just report what happened
- Dockable views also implement `IDockableView` and Avalonia's `IDockable`

**Key principle:** The view is "dumb". It displays data from the model, may update the model through binding, raises events when the user interacts, and executes commands from the presenter. It never makes decisions about what should happen next.

```csharp
public interface IEditorView : IDockableView
{
    void SetContent(string text);
    void NavigateTo(int line, int column);
    void ShowCompletionPopup(IReadOnlyList<CompletionItem> items, Point position);
    void CloseCompletionPopup();

    event EventHandler<TextChangedEventArgs>? TextChanged;
    event EventHandler<KeyEventArgs>? KeyPressed;
    event EventHandler? CompletionItemSelected;
}

// Concrete implementation
public partial class EditorView : UserControl, IEditorView, IDockable
{
    public string Title { get; set; }
    public bool CanClose => true;

    public void NavigateTo(int line, int column)
    {
        _editor.ScrollTo(line, column);
        _editor.CaretOffset = _editor.Document.GetOffset(line, column);
    }

    // Event wiring in code-behind
    private void OnTextChanged(object? sender, EventArgs e)
    {
        TextChanged?.Invoke(this, new TextChangedEventArgs(...));
    }
}
```

### View vs Presenter Boundary

Views are responsible for *displaying* the model. Different view implementations (e.g., Avalonia GUI, TUI) would render the same model differently, but the logic is purely presentational.

Presenters are responsible for:
- **Business logic** — operations that affect application state
- **Coordination** — anything involving multiple services or systems

**The rule:** If an operation just changes how data is displayed or performs a trivial UI convenience (like clearing a filter text field), it belongs in the view. If it does meaningful work or coordinates between multiple systems, it belongs in the presenter.

**Example:** Deleting a project requires a confirmation dialog, calling the solution service, updating the file system, and refreshing the tree. That's coordination across multiple systems — presenter logic. Clearing a filter input is just resetting a bound property — the view can handle that directly.

### Presenter

Presenters contain UI business logic. They create views via a factory, bind models to views, and orchestrate interactions.

**Rules:**
- Presenters have interfaces for testability
- Presenters receive models via constructor
- Presenters create views via `IViewFactory`
- Presenters subscribe to view and model events
- Presenters call view methods to update UI
- Presenters modify models based on user actions

```csharp
public interface IEditorPresenter
{
    IEditorView View { get; }
    DocumentModel Model { get; }
}

public class EditorPresenter : IEditorPresenter
{
    private readonly IEditorView _view;
    private readonly DocumentModel _model;
    private readonly IRoslynBackgroundWorkService _roslynBackgroundWorkService;
    private Guid? _pendingCompletionRequest;

    public IEditorView View => _view;
    public DocumentModel Model => _model;

    public EditorPresenter(
        IViewFactory viewFactory,
        DocumentModel model,
        IRoslynBackgroundWorkService roslynBackgroundWorkService)
    {
        _model = model;
        _roslynBackgroundWorkService = roslynBackgroundWorkService;

        _view = viewFactory.CreateEditorView();
        _view.DataContext = _model;

        _view.TextChanged += OnTextChanged;
        _view.KeyPressed += OnKeyPressed;
        _roslynBackgroundWorkService.CompletionReceived += OnCompletionReceived;
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        _model.IsDirty = true;
    }

    private void OnKeyPressed(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && e.Modifiers == KeyModifiers.Control)
        {
            // Request completion via background work service
            var request = new CompletionRequest(
                _model.FilePath,
                _model.CaretLine,
                _model.CaretColumn,
                _view.GetDocumentText(),
                CompletionTriggerKind.Invoked,
                triggerChar: null,
                filterText: "",
                startOffset: _view.CaretOffset);

            _pendingCompletionRequest = _roslynBackgroundWorkService.Request(request);
        }
    }

    // Response comes via event
    private void OnCompletionReceived(object? sender, CompletionResult result)
    {
        if (result.RequestId != _pendingCompletionRequest) return;
        if (!result.Success || result.Items is null) return;

        _view.ShowCompletionPopup(result.Items, _view.GetCaretPosition());
    }
}
```

### Services

Services contain business logic not tied to a specific view. They operate on models and provide functionality to presenters.

**Rules:**
- Services have interfaces for testability
- Services are typically singletons
- Services may modify models
- Services may raise events for state changes

```csharp
public interface ISolutionService
{
    Task<SolutionModel> LoadAsync(string path);
    Task SaveAsync(SolutionModel solution);
}

public interface IBuildService
{
    Task BuildAsync(SolutionModel solution, string configuration);
    event EventHandler<BuildProgressEventArgs>? BuildProgress;
    event EventHandler<BuildCompletedEventArgs>? BuildCompleted;
}
```

## Background Worker Pattern

UI code should avoid `async/await` as much as possible to prevent any risk of blocking the GUI thread due to locks, IO waits, or heavy computation. Instead, use a request/event pattern with background workers.

### The Problem with Async in UI Code

Even with `async/await`, UI code can suffer from:
- Deadlocks when mixing sync and async code
- UI freezes during the synchronous portion before the first `await`
- Subtle bugs with captured contexts
- Difficulty reasoning about thread safety

### The Solution: Request/Event Pattern

Instead of awaiting results, UI code sends requests to a background service and receives results via events:

```
┌────────────────┐         ┌─────────────────────┐
│   UI Thread    │         │  Background Thread  │
│                │         │                     │
│  1. Request()  │────────►│  2. Process work    │
│     returns Guid         │     (IO, Roslyn,    │
│                │         │      computation)   │
│                │         │                     │
│  4. Handle     │◄────────│  3. Raise event     │
│     event      │ (marshal to UI thread)        │
└────────────────┘         └─────────────────────┘
```

### Example: IRoslynBackgroundWorkService

```csharp
public interface IRoslynBackgroundWorkService
{
    // Fire-and-forget request, returns immediately with request ID
    Guid Request(RoslynWorkRequest request);

    // Results delivered via events (marshaled to UI thread)
    event EventHandler<CompletionResult>? CompletionReceived;
    event EventHandler<DiagnosticsResult>? DiagnosticsReceived;
    event EventHandler<GoToDefinitionResult>? GoToDefinitionReceived;
    // ...
}
```

### Usage in Presenters

```csharp
public class EditorPresenter : IEditorPresenter
{
    private Guid? _pendingRequest;

    public EditorPresenter(IRoslynBackgroundWorkService backgroundService, ...)
    {
        _backgroundService = backgroundService;
        _backgroundService.CompletionReceived += OnCompletionReceived;
    }

    // User action - NO async/await
    private void OnCompletionRequested()
    {
        var request = new CompletionRequest(...);
        _pendingRequest = _backgroundService.Request(request);  // Returns immediately
    }

    // Result arrives via event - already on UI thread
    private void OnCompletionReceived(object? sender, CompletionResult result)
    {
        if (result.RequestId != _pendingRequest) return;  // Ignore stale results

        _view.ShowCompletionPopup(result.Items);
    }
}
```

### Benefits

- **No UI freezes**: Request returns immediately, UI stays responsive
- **No deadlocks**: No mixing of sync/async contexts
- **Cancellation is simple**: Just ignore results with old request IDs
- **Predictable threading**: Events are marshaled to UI thread by the service
- **Testable**: Easy to mock the background service and simulate responses

### When Async is Acceptable

Some operations are acceptable as async in UI code:
- File dialogs (OS handles threading)
- Simple fire-and-forget operations where you don't need the result
- Startup/shutdown sequences

For anything involving Roslyn, heavy computation, or complex IO, use the background worker pattern.

## Application Model Structure

The application has a root model that holds global state:

```csharp
public class AppModel : ObservableModel
{
    public WorkspaceModel? Workspace { get; set => SetProperty(ref field, value); }
    public PreferencesModel Preferences { get; } = new();
}

public class WorkspaceModel : ObservableModel
{
    public SolutionModel Solution { get; set => SetProperty(ref field, value); }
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
```

`AppModel` is registered as a singleton in DI and injected into presenters that need access to global state.

## Dock Integration

Views that can be docked implement both our interface and Avalonia's `IDockable`:

```csharp
public interface IDockableView
{
    string Title { get; set; }
    bool CanClose { get; }
    bool CanFloat { get; }
}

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
```

The concrete `AvaloniaDockView` implementation handles Dock.Avalonia specifics:

```csharp
public class AvaloniaDockView : IDockView
{
    private readonly DockControl _dockControl;

    public void AddDocument(IDockableView view)
    {
        var dockable = (IDockable)view;
        _documentDock.VisibleDockables?.Add(dockable);
    }
}
```

## View Factory

Presenters create views through a factory:

```csharp
public interface IViewFactory
{
    IEditorView CreateEditorView();
    ISolutionExplorerView CreateSolutionExplorerView();
    IErrorListView CreateErrorListView();
    // ...
}

public class AvaloniaViewFactory : IViewFactory
{
    public IEditorView CreateEditorView() => new EditorView();
    public ISolutionExplorerView CreateSolutionExplorerView() => new SolutionExplorerView();
    // ...
}
```

## Presenter Factory

Presenters are created through a factory that handles DI:

```csharp
public interface IPresenterFactory
{
    IEditorPresenter CreateEditorPresenter(DocumentModel model);
    ISolutionExplorerPresenter CreateSolutionExplorerPresenter();
    // ...
}
```

## Typical Flow

Opening a document:

```csharp
public class SolutionExplorerPresenter
{
    private readonly AppModel _app;
    private readonly IDockView _dockView;
    private readonly IPresenterFactory _presenterFactory;

    private void OnFileDoubleClicked(FileNode file)
    {
        // Check if already open
        var existing = _app.Workspace?.OpenDocuments
            .FirstOrDefault(d => d.FilePath == file.Path);

        if (existing is not null)
        {
            _dockView.ActivateDocument(/* find view for model */);
            return;
        }

        // Create new document
        var model = new DocumentModel { FilePath = file.Path };
        var presenter = _presenterFactory.CreateEditorPresenter(model);

        _app.Workspace?.OpenDocuments.Add(model);
        _dockView.AddDocument(presenter.View);
    }
}
```

## Dependency Injection

All DI-registered components must receive their dependencies through constructor injection. Avoid service locator patterns.

**Rules:**
- Dependencies must be injected via constructor parameters
- If a class needs to pass a dependency to another class it creates, inject it in the constructor and pass it explicitly
- Never inject `IServiceProvider` to pull services later
- Never use `GetService()`, `GetRequiredService()`, or similar methods

**Why:** Service locator patterns hide dependencies, make testing harder, and create implicit coupling. Constructor injection makes dependencies explicit and enables proper mocking in tests.

```csharp
// GOOD: Constructor injection
public class EditorPresenter
{
    public EditorPresenter(
        IViewFactory viewFactory,
        IRoslynBackgroundWorkService roslynService,
        DocumentModel model)
    {
        _view = viewFactory.CreateEditorView();
        // ...
    }
}

// BAD: Service locator
public class EditorPresenter
{
    public EditorPresenter(IServiceProvider services)
    {
        var viewFactory = services.GetRequiredService<IViewFactory>();  // Hidden dependency
        var roslynService = services.GetRequiredService<IRoslynBackgroundWorkService>();  // Hidden dependency
        // ...
    }
}
```

## Do's and Don'ts

### Do

- Keep models as pure observable data
- Use `ObservableCollection<T>` for collections that need change tracking
- Create view interfaces for all views
- Create presenter interfaces for all presenters
- Inject dependencies through constructors, never via service locator
- Subscribe to events in presenters, not views
- Test business logic by mocking views and services
- Keep views completely passive—they display and report, nothing more

### Don't

- Add methods to models
- Add business logic to views
- Have views reference presenters or services
- Have views subscribe to events and take actions
- Have views make decisions about what should happen
- Inject `IServiceProvider` to retrieve services later
- Use `GetService()` or `GetRequiredService()` anywhere
- Create view-only properties in models (use view methods instead)
- Bypass presenters for business logic

## Testing

With this architecture, presenters can be tested by mocking views and services:

```csharp
[Fact]
public void TextChanged_SetsModelDirty()
{
    var mockView = new Mock<IEditorView>();
    var mockViewFactory = new Mock<IViewFactory>();
    mockViewFactory.Setup(f => f.CreateEditorView()).Returns(mockView.Object);

    var model = new DocumentModel();
    var presenter = new EditorPresenter(mockViewFactory.Object, model, ...);

    mockView.Raise(v => v.TextChanged += null, new TextChangedEventArgs(...));

    Assert.True(model.IsDirty);
}
```
