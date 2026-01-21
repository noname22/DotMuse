using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DotPilot.Core.Abstractions.Models;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Editor;
using DotPilot.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views.Documents;

public partial class CodeEditorDocumentView : UserControl
{
    private IDebugService? _debugService;
    private IDiagnosticsService? _diagnosticsService;
    private IBuildService? _buildService;
    private CodeEditor? _editor;
    private string? _editorFilePath;
    private readonly List<DiagnosticInfo> _buildDiagnostics = [];
    private bool _isBuildActive;

    public CodeEditorDocumentView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _editor = this.FindControl<CodeEditor>("Editor");
        if (_editor is { } editor)
        {
            _editorFilePath = editor.FilePath;
            editor.BreakpointToggled += OnBreakpointToggled;
            SyncBreakpointsToMargin(editor);

            var completionService = ServiceLocator.Services?.GetService<ICompletionService>();
            if (completionService is not null)
            {
                editor.SignatureHelpProvider = completionService.GetSignatureHelpAsync;
            }
        }

        _debugService = ServiceLocator.Services?.GetService<IDebugService>();
        if (_debugService is not null)
        {
            _debugService.Stopped += OnDebugStopped;
            _debugService.StateChanged += OnDebugStateChanged;

            if (_debugService.State == DebugState.Paused)
            {
                _ = UpdateExecutionLineAsync();
            }
        }

        _diagnosticsService = ServiceLocator.Services?.GetService<IDiagnosticsService>();
        if (_diagnosticsService is not null)
        {
            _diagnosticsService.DiagnosticsChanged += OnDiagnosticsChanged;
            UpdateDiagnostics();
        }

        _buildService = ServiceLocator.Services?.GetService<IBuildService>();
        if (_buildService is not null)
        {
            _buildService.BuildStarted += OnBuildStarted;
            _buildService.DiagnosticReceived += OnBuildDiagnosticReceived;
            _buildService.BuildCompleted += OnBuildCompleted;
        }
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        if (_editor is { } editor)
        {
            editor.BreakpointToggled -= OnBreakpointToggled;
        }

        if (_debugService is not null)
        {
            _debugService.Stopped -= OnDebugStopped;
            _debugService.StateChanged -= OnDebugStateChanged;
        }

        if (_diagnosticsService is not null)
        {
            _diagnosticsService.DiagnosticsChanged -= OnDiagnosticsChanged;
        }

        if (_buildService is not null)
        {
            _buildService.BuildStarted -= OnBuildStarted;
            _buildService.DiagnosticReceived -= OnBuildDiagnosticReceived;
            _buildService.BuildCompleted -= OnBuildCompleted;
        }
    }

    private void OnBreakpointToggled(object? sender, BreakpointToggledEventArgs e)
    {
        var breakpointService = ServiceLocator.Services?.GetService<IBreakpointService>();
        breakpointService?.ToggleBreakpoint(e.FilePath, e.Line);
    }

    private void SyncBreakpointsToMargin(CodeEditor editor)
    {
        var breakpointService = ServiceLocator.Services?.GetService<IBreakpointService>();
        if (breakpointService is null) return;

        var breakpoints = breakpointService.GetBreakpointsForFile(editor.FilePath);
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

    private void OnBuildStarted(object? sender, BuildStartedEventArgs e)
    {
        _isBuildActive = true;
        _buildDiagnostics.Clear();
        Dispatcher.UIThread.Post(() => _editor?.SetDiagnostics([]));
    }

    private void OnBuildDiagnosticReceived(object? sender, DiagnosticReceivedEventArgs e)
    {
        var cachedPath = _editorFilePath;
        if (cachedPath is null) return;

        if (string.Equals(e.Diagnostic.FilePath, cachedPath, StringComparison.OrdinalIgnoreCase))
        {
            _buildDiagnostics.Add(e.Diagnostic);
            Dispatcher.UIThread.Post(() => _editor?.SetDiagnostics(_buildDiagnostics.ToList()));
        }
    }

    private void OnBuildCompleted(object? sender, BuildCompletedEventArgs e)
    {
        _isBuildActive = false;
    }

    private void OnDiagnosticsChanged(object? sender, DiagnosticsChangedEventArgs e)
    {
        var cachedPath = _editorFilePath;
        if (cachedPath is null) return;

        if (_isBuildActive) return;

        if (e.FilePath is null || string.Equals(e.FilePath, cachedPath, StringComparison.OrdinalIgnoreCase))
        {
            Dispatcher.UIThread.Post(UpdateDiagnostics);
        }
    }

    private void UpdateDiagnostics()
    {
        if (_editor is null || _diagnosticsService is null || _editorFilePath is null) return;

        _buildDiagnostics.Clear();

        var diagnostics = _diagnosticsService.CurrentDiagnostics
            .Where(d => string.Equals(d.FilePath, _editorFilePath, StringComparison.OrdinalIgnoreCase))
            .ToList();

        _editor.SetDiagnostics(diagnostics);
    }
}
