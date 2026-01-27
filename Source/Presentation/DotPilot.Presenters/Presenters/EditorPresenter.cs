using Avalonia.Threading;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Mvp;
using DotPilot.Core.Abstractions.Mvp.Models;
using DotPilot.Core.Abstractions.Mvp.Views;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Core.Messaging;
using DotPilot.LanguageServices.Queue;
using DotPilot.Workspace;
using Microsoft.CodeAnalysis;
using Location = DotPilot.Core.Abstractions.Models.Location;

namespace DotPilot.Presenters.Presenters;

public class EditorPresenter : IPresenter<IEditorView, EditorModel>
{
    private readonly IDebugService _debugService;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly IRoslynBackgroundWorkService _roslynBackgroundWorkService;
    private readonly IBreakpointService _breakpointService;
    private readonly IMessenger _messenger;
    private readonly WorkspaceManager _workspaceManager;
    private readonly AppModel _appModel;

    private Timer? _textChangeTimer;
    private DocumentId? _pendingDocumentId;
    private string? _pendingText;
    private bool _isDisposed;

    public IEditorView View { get; }
    public EditorModel Model { get; }
    IView IPresenter.View => View;

    public EditorPresenter(
        IViewFactory viewFactory,
        EditorModel model,
        IDebugService debugService,
        IDiagnosticsService diagnosticsService,
        IRoslynBackgroundWorkService roslynBackgroundWorkService,
        IBreakpointService breakpointService,
        IMessenger messenger,
        WorkspaceManager workspaceManager,
        AppModel appModel)
    {
        Model = model;
        _debugService = debugService;
        _diagnosticsService = diagnosticsService;
        _roslynBackgroundWorkService = roslynBackgroundWorkService;
        _breakpointService = breakpointService;
        _messenger = messenger;
        _workspaceManager = workspaceManager;
        _appModel = appModel;

        View = viewFactory.Create<IEditorView>();
        View.DataContext = Model;
        View.Title = Model.FileName;
        View.Id = $"editor_{Guid.NewGuid():N}";

        SubscribeToViewEvents();
        SubscribeToServiceEvents();

        SyncBreakpointsToView();

        if (_debugService.State == DebugState.Paused)
        {
            _ = UpdateExecutionLineAsync();
        }

        UpdateDiagnostics();
        _diagnosticsService.InvalidateDocument(Model.FilePath);
    }

    private void SubscribeToViewEvents()
    {
        View.BreakpointToggled += OnBreakpointToggled;
        View.ZoomRequested += OnZoomRequested;
        View.TextContentChanged += OnTextContentChanged;
        View.GoToDefinitionRequested += OnGoToDefinitionRequested;
        View.GoToImplementationRequested += OnGoToImplementationRequested;
        View.FindReferencesRequested += OnFindReferencesRequested;
        View.NavigationLocationSelected += OnNavigationLocationSelected;
        View.Unloaded += OnViewUnloaded;
    }

    private void SubscribeToServiceEvents()
    {
        _debugService.Stopped += OnDebugStopped;
        _debugService.StateChanged += OnDebugStateChanged;

        _diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;
        _diagnosticsService.DiagnosticAdded += OnDiagnosticAdded;
        _diagnosticsService.DiagnosticsCleared += OnDiagnosticsCleared;

        _breakpointService.BreakpointChanged += OnBreakpointChanged;

        _roslynBackgroundWorkService.GoToDefinitionReceived += OnGoToDefinitionReceived;
        _roslynBackgroundWorkService.FindImplementationsReceived += OnFindImplementationsReceived;
        _roslynBackgroundWorkService.FindReferencesReceived += OnFindReferencesReceived;
    }

    private void UnsubscribeFromServiceEvents()
    {
        _debugService.Stopped -= OnDebugStopped;
        _debugService.StateChanged -= OnDebugStateChanged;

        _diagnosticsService.DiagnosticsChanged -= OnDiagnosticsChanged;
        _diagnosticsService.DiagnosticAdded -= OnDiagnosticAdded;
        _diagnosticsService.DiagnosticsCleared -= OnDiagnosticsCleared;

        _breakpointService.BreakpointChanged -= OnBreakpointChanged;

        _roslynBackgroundWorkService.GoToDefinitionReceived -= OnGoToDefinitionReceived;
        _roslynBackgroundWorkService.FindImplementationsReceived -= OnFindImplementationsReceived;
        _roslynBackgroundWorkService.FindReferencesReceived -= OnFindReferencesReceived;
    }

    private void OnViewUnloaded(object? sender, EventArgs e)
    {
        Dispose();
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _textChangeTimer?.Dispose();
        _textChangeTimer = null;

        UnsubscribeFromServiceEvents();
    }

    private void OnBreakpointToggled(object? sender, BreakpointToggledEventArgs e)
    {
        _breakpointService.ToggleBreakpoint(e.FilePath, e.Line);
    }

    private void OnBreakpointChanged(object? sender, BreakpointChangedEventArgs e)
    {
        if (!string.Equals(e.Breakpoint.FilePath, Model.FilePath, StringComparison.OrdinalIgnoreCase)) return;

        Dispatcher.UIThread.Post(() =>
        {
            var enabled = e.ChangeKind is BreakpointChangeKind.Added or BreakpointChangeKind.Verified
                          || (e.ChangeKind == BreakpointChangeKind.Modified && e.Breakpoint.IsEnabled);
            View.SetBreakpoint(e.Breakpoint.Line, enabled);
        });
    }

    private void OnZoomRequested(object? sender, ZoomRequestedEventArgs e)
    {
        _messenger.Send(new ZoomRequestedMessage(e.Delta));
    }

    private void OnTextContentChanged(object? sender, TextContentChangedEventArgs e)
    {
        var documentId = _workspaceManager.GetDocumentId(Model.FilePath);
        if (documentId is null) return;

        _pendingDocumentId = documentId;
        _pendingText = e.Text;

        if (_textChangeTimer is null)
        {
            _textChangeTimer = new Timer(OnTextChangeTimerElapsed, null, 500, Timeout.Infinite);
        }
        else
        {
            _textChangeTimer.Change(500, Timeout.Infinite);
        }
    }

    private void OnTextChangeTimerElapsed(object? state)
    {
        var documentId = _pendingDocumentId;
        var text = _pendingText;
        if (documentId is null || text is null) return;

        _pendingText = null;

        _ = _workspaceManager.UpdateDocumentAsync(documentId, text);
    }

    private void OnGoToDefinitionRequested(object? sender, NavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService.Request(new GoToDefinitionRequest(e.FilePath, e.Line, e.Column));
    }

    private void OnGoToImplementationRequested(object? sender, NavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService.Request(new FindImplementationsRequest(e.FilePath, e.Line, e.Column));
    }

    private void OnFindReferencesRequested(object? sender, NavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService.Request(new FindReferencesRequest(e.FilePath, e.Line, e.Column));
    }

    private void OnGoToDefinitionReceived(object? sender, GoToDefinitionResult e)
    {
        if (e.Success && e.Locations is { Count: > 0 })
        {
            NavigateToLocations(e.Locations);
        }
    }

    private void OnFindImplementationsReceived(object? sender, FindImplementationsResult e)
    {
        if (e.Success && e.Locations is { Count: > 0 })
        {
            NavigateToLocations(e.Locations);
        }
    }

    private void OnFindReferencesReceived(object? sender, FindReferencesResult e)
    {
        if (e.Success && e.Locations is { Count: > 0 })
        {
            NavigateToLocations(e.Locations, alwaysShowPopup: true);
        }
    }

    private void NavigateToLocations(IReadOnlyList<Location> locations, bool alwaysShowPopup = false)
    {
        if (locations.Count == 1 && !alwaysShowPopup)
        {
            _messenger.Send(new NavigateToLocationMessage(locations[0]));
        }
        else
        {
            Dispatcher.UIThread.Post(() => View.ShowNavigationPopup(locations));
        }
    }

    private void OnNavigationLocationSelected(object? sender, Location location)
    {
        _messenger.Send(new NavigateToLocationMessage(location));
    }

    private void SyncBreakpointsToView()
    {
        var breakpoints = _breakpointService.GetBreakpointsForFile(Model.FilePath);
        foreach (var bp in breakpoints.Where(b => b.IsEnabled))
        {
            View.SetBreakpoint(bp.Line, true);
        }
    }

    private void OnDebugStopped(object? sender, DebugStoppedEventArgs e)
    {
        _ = UpdateExecutionLineAsync(e.ThreadId);
    }

    private void OnDebugStateChanged(object? sender, DebugStateChangedEventArgs e)
    {
        if (e.NewState is DebugState.Running or DebugState.Idle)
        {
            Dispatcher.UIThread.Post(() => View.SetCurrentExecutionLine(null));
        }
    }

    private async Task UpdateExecutionLineAsync(int? threadId = null)
    {
        if (_debugService.State != DebugState.Paused) return;

        var tid = threadId ?? _debugService.CurrentThreadId;
        if (tid is null) return;

        try
        {
            var frames = await _debugService.GetStackFramesAsync(tid.Value);
            if (frames.Count == 0) return;

            var topFrame = frames[0];
            if (topFrame.FilePath is null || topFrame.Line is null) return;

            var normalizedFramePath = Path.GetFullPath(topFrame.FilePath);
            var normalizedEditorPath = Path.GetFullPath(Model.FilePath);

            if (!string.Equals(normalizedFramePath, normalizedEditorPath, StringComparison.OrdinalIgnoreCase))
            {
                Dispatcher.UIThread.Post(() => View.SetCurrentExecutionLine(null));
                return;
            }

            Dispatcher.UIThread.Post(() => View.SetCurrentExecutionLine(topFrame.Line));
        }
        catch
        {
            Dispatcher.UIThread.Post(() => View.SetCurrentExecutionLine(null));
        }
    }

    private void OnDiagnosticsCleared(object? sender, DiagnosticsClearedEventArgs e)
    {
        if (e.FilePath is null || string.Equals(e.FilePath, Model.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(() => View.SetDiagnostics([]));
        }
    }

    private void OnDiagnosticAdded(object? sender, DiagnosticAddedEventArgs e)
    {
        if (string.Equals(e.Diagnostic.FilePath, Model.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(UpdateDiagnostics);
        }
    }

    private void OnDiagnosticsChanged(object? sender, DiagnosticsChangedEventArgs e)
    {
        if (e.FilePath is null || string.Equals(e.FilePath, Model.FilePath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(UpdateDiagnostics);
        }
    }

    private void UpdateDiagnostics()
    {
        var diagnostics = _diagnosticsService.GetDiagnosticsForFile(Model.FilePath);
        View.SetDiagnostics(diagnostics.ToList());
    }
}
