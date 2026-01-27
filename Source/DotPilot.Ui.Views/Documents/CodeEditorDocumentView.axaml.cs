using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DotPilot.Abstractions.Models;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Views;
using DotPilot.Core.Messaging;
using DotPilot.Ui.Views.Editor;
using DotPilot.Infrastructure.LanguageServices.Queue;
using DotPilot.Ui.Presenters.Dock;
using DotPilot.Infrastructure.Workspace;
using Microsoft.Extensions.DependencyInjection;
using Location = DotPilot.Abstractions.Models.Location;
using EditorBreakpointToggledEventArgs = DotPilot.Ui.Views.Editor.BreakpointToggledEventArgs;
using EditorZoomRequestedEventArgs = DotPilot.Ui.Views.Editor.ZoomRequestedEventArgs;
using EditorTextContentChangedEventArgs = DotPilot.Ui.Views.Editor.TextContentChangedEventArgs;
using EditorNavigationRequestedEventArgs = DotPilot.Ui.Views.Editor.NavigationRequestedEventArgs;

namespace DotPilot.Ui.Views.Documents;

public partial class CodeEditorDocumentView : UserControl, IServiceConsumer
{
    private IServiceProvider? _services;
    private IDebugService? _debugService;
    private IDiagnosticsService? _diagnosticsService;
    private IRoslynBackgroundWorkService? _roslynBackgroundWorkService;
    private IBreakpointService? _breakpointService;
    private IMessenger? _messenger;
    private WorkspaceManager? _workspaceManager;
    private TextEditorBase? _editor;
    private string? _editorFilePath;
    private Timer? _textChangeTimer;
    private Microsoft.CodeAnalysis.DocumentId? _pendingDocumentId;
    private string? _pendingText;

    public CodeEditorDocumentView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public void InjectServices(IServiceProvider services)
    {
        _services = services;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not CodeEditorDocumentViewModel vm) return;

        var factory = _services?.GetService<ICodeEditorFactory>()
                      ?? new CodeEditorFactory();
        _editor = factory.Create(vm.DocumentKind);

        _editor.Bind(TextEditorBase.DocumentProperty, new Binding("Document"));
        _editor.Bind(TextEditorBase.FilePathProperty, new Binding("FilePath"));
        _editor.Bind(TextEditorBase.CaretLineProperty, new Binding("CaretLine") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.CaretColumnProperty, new Binding("CaretColumn") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.ScrollLineProperty, new Binding("ScrollLine") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.ScrollColumnProperty, new Binding("ScrollColumn") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.NavigateToProperty, new Binding("NavigateTo"));
        _editor.Bind(TextEditorBase.IsModifiedProperty, new Binding("IsDirty") { Mode = BindingMode.TwoWay });
        _editor.Bind(TextEditorBase.FontSizeProperty, new Binding("FontSize"));
        _editor.DataContext = vm;

        var container = this.FindControl<Grid>("EditorContainer");
        container?.Children.Add(_editor);

        _editorFilePath = vm.FilePath;
        _editor.BreakpointToggled += OnBreakpointToggled;
        _editor.ZoomRequested += OnZoomRequested;
        _editor.TextContentChanged += OnTextContentChanged;

        _workspaceManager = _services?.GetService<WorkspaceManager>();
        _messenger = _services?.GetService<IMessenger>();

        _breakpointService = _services?.GetService<IBreakpointService>();
        if (_breakpointService is not null)
        {
            _breakpointService.BreakpointChanged += OnBreakpointChanged;
        }
        SyncBreakpointsToMargin(_editor);

        if (_editor is CSharpCodeEditor csharpEditor)
        {
            csharpEditor.GoToDefinitionRequested += OnGoToDefinitionRequested;
            csharpEditor.GoToImplementationRequested += OnGoToImplementationRequested;
            csharpEditor.FindReferencesRequested += OnFindReferencesRequested;
            csharpEditor.NavigationLocationSelected += OnNavigationLocationSelected;

            _roslynBackgroundWorkService = _services?.GetService<IRoslynBackgroundWorkService>();
            if (_roslynBackgroundWorkService is not null)
            {
                csharpEditor.RoslynBackgroundWorkService = _roslynBackgroundWorkService;
                _roslynBackgroundWorkService.GoToDefinitionReceived += OnGoToDefinitionReceived;
                _roslynBackgroundWorkService.FindImplementationsReceived += OnFindImplementationsReceived;
                _roslynBackgroundWorkService.FindReferencesReceived += OnFindReferencesReceived;
            }
            else
            {
                var completionService = _services?.GetService<ICompletionService>();
                if (completionService is not null)
                {
                    csharpEditor.SignatureHelpProvider = completionService.GetSignatureHelpAsync;
                    csharpEditor.CompletionProvider = completionService.GetCompletionsAsync;
                }
            }
        }

        _debugService = _services?.GetService<IDebugService>();
        if (_debugService is not null)
        {
            _debugService.Stopped += OnDebugStopped;
            _debugService.StateChanged += OnDebugStateChanged;

            if (_debugService.State == DebugState.Paused)
            {
                _ = UpdateExecutionLineAsync();
            }
        }

        _diagnosticsService = _services?.GetService<IDiagnosticsService>();
        if (_diagnosticsService is not null)
        {
            _diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;
            _diagnosticsService.DiagnosticAdded += OnDiagnosticAdded;
            _diagnosticsService.DiagnosticsCleared += OnDiagnosticsCleared;
            UpdateDiagnostics();

            if (_editorFilePath is not null)
            {
                _diagnosticsService.InvalidateDocument(_editorFilePath);
            }
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _textChangeTimer?.Dispose();
        _textChangeTimer = null;

        if (_editor is { } editor)
        {
            editor.BreakpointToggled -= OnBreakpointToggled;
            editor.ZoomRequested -= OnZoomRequested;
            editor.TextContentChanged -= OnTextContentChanged;

            if (editor is CSharpCodeEditor csharpEditor)
            {
                csharpEditor.GoToDefinitionRequested -= OnGoToDefinitionRequested;
                csharpEditor.GoToImplementationRequested -= OnGoToImplementationRequested;
                csharpEditor.FindReferencesRequested -= OnFindReferencesRequested;
                csharpEditor.NavigationLocationSelected -= OnNavigationLocationSelected;
                csharpEditor.RoslynBackgroundWorkService = null;
            }
        }

        if (_roslynBackgroundWorkService is not null)
        {
            _roslynBackgroundWorkService.GoToDefinitionReceived -= OnGoToDefinitionReceived;
            _roslynBackgroundWorkService.FindImplementationsReceived -= OnFindImplementationsReceived;
            _roslynBackgroundWorkService.FindReferencesReceived -= OnFindReferencesReceived;
        }

        if (_debugService is not null)
        {
            _debugService.Stopped -= OnDebugStopped;
            _debugService.StateChanged -= OnDebugStateChanged;
        }

        if (_diagnosticsService is not null)
        {
            _diagnosticsService.DiagnosticsChanged -= OnDiagnosticsChanged;
            _diagnosticsService.DiagnosticAdded -= OnDiagnosticAdded;
            _diagnosticsService.DiagnosticsCleared -= OnDiagnosticsCleared;
        }

        if (_breakpointService is not null)
        {
            _breakpointService.BreakpointChanged -= OnBreakpointChanged;
        }
    }

    private void OnBreakpointToggled(object? sender, EditorBreakpointToggledEventArgs e)
    {
        _breakpointService?.ToggleBreakpoint(e.FilePath, e.Line);
    }

    private void OnBreakpointChanged(object? sender, BreakpointChangedEventArgs e)
    {
        if (_editor is null || _editorFilePath is null) return;
        if (!string.Equals(e.Breakpoint.FilePath, _editorFilePath, StringComparison.OrdinalIgnoreCase)) return;

        Dispatcher.UIThread.Post(() =>
        {
            var enabled = e.ChangeKind is BreakpointChangeKind.Added or BreakpointChangeKind.Verified
                          || (e.ChangeKind == BreakpointChangeKind.Modified && e.Breakpoint.IsEnabled);
            _editor.SetBreakpoint(e.Breakpoint.Line, enabled);
        });
    }

    private void OnZoomRequested(object? sender, EditorZoomRequestedEventArgs e)
    {
        _messenger?.Send(new ZoomRequestedMessage(e.Delta));
    }

    private void OnGoToDefinitionRequested(object? sender, EditorNavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService?.Request(new GoToDefinitionRequest(e.FilePath, e.Line, e.Column));
    }

    private void OnGoToImplementationRequested(object? sender, EditorNavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService?.Request(new FindImplementationsRequest(e.FilePath, e.Line, e.Column));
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

    private void OnFindReferencesRequested(object? sender, EditorNavigationRequestedEventArgs e)
    {
        _roslynBackgroundWorkService?.Request(new FindReferencesRequest(e.FilePath, e.Line, e.Column));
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
            _messenger?.Send(new NavigateToLocationMessage(locations[0]));
        }
        else if (_editor is CSharpCodeEditor csharpEditor)
        {
            csharpEditor.ShowNavigationPopup(locations);
        }
    }

    private void OnNavigationLocationSelected(object? sender, Location location)
    {
        _messenger?.Send(new NavigateToLocationMessage(location));
    }

    private void OnTextContentChanged(object? sender, EditorTextContentChangedEventArgs e)
    {
        if (_workspaceManager is null || _editorFilePath is null) return;

        var documentId = _workspaceManager.GetDocumentId(_editorFilePath);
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
        if (documentId is null || text is null || _workspaceManager is null) return;

        _pendingText = null;

        _ = _workspaceManager.UpdateDocumentAsync(documentId, text);
    }

    private void SyncBreakpointsToMargin(TextEditorBase editor)
    {
        if (_breakpointService is null) return;

        var breakpoints = _breakpointService.GetBreakpointsForFile(editor.FilePath);
        foreach (var bp in breakpoints.Where(b => b.IsEnabled))
        {
            editor.SetBreakpoint(bp.Line, true);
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
            Dispatcher.UIThread.Post(() => _editor?.SetCurrentExecutionLine(null));
        }
    }

    private async Task UpdateExecutionLineAsync(int? threadId = null)
    {
        if (_debugService is null || _editor is null) return;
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
            var normalizedEditorPath = Path.GetFullPath(_editor.FilePath);

            if (!string.Equals(normalizedFramePath, normalizedEditorPath, StringComparison.OrdinalIgnoreCase))
            {
                Dispatcher.UIThread.Post(() => _editor.SetCurrentExecutionLine(null));
                return;
            }

            Dispatcher.UIThread.Post(() => _editor.SetCurrentExecutionLine(topFrame.Line));
        }
        catch
        {
            Dispatcher.UIThread.Post(() => _editor?.SetCurrentExecutionLine(null));
        }
    }

    private void OnDiagnosticsCleared(object? sender, DiagnosticsClearedEventArgs e)
    {
        var cachedPath = _editorFilePath;
        if (cachedPath is null) return;

        if (e.FilePath is null || string.Equals(e.FilePath, cachedPath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_editor is CSharpCodeEditor csharpEditor)
                {
                    csharpEditor.SetDiagnostics([]);
                }
            });
        }
    }

    private void OnDiagnosticAdded(object? sender, DiagnosticAddedEventArgs e)
    {
        var cachedPath = _editorFilePath;
        if (cachedPath is null) return;

        if (string.Equals(e.Diagnostic.FilePath, cachedPath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(UpdateDiagnostics);
        }
    }

    private void OnDiagnosticsChanged(object? sender, DiagnosticsChangedEventArgs e)
    {
        var cachedPath = _editorFilePath;
        if (cachedPath is null) return;

        if (e.FilePath is null || string.Equals(e.FilePath, cachedPath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(UpdateDiagnostics);
        }
    }

    private void UpdateDiagnostics()
    {
        if (_editor is not CSharpCodeEditor csharpEditor || _diagnosticsService is null || _editorFilePath is null) return;

        var diagnostics = _diagnosticsService.GetDiagnosticsForFile(_editorFilePath);
        csharpEditor.SetDiagnostics(diagnostics.ToList());
    }
}
