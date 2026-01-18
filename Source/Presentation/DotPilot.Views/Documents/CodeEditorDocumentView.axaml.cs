using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DotPilot.Core.Abstractions.Services;
using DotPilot.Editor;
using DotPilot.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace DotPilot.Views.Documents;

public partial class CodeEditorDocumentView : UserControl
{
    private IDebugService? _debugService;
    private CodeEditor? _editor;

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
            editor.BreakpointToggled += OnBreakpointToggled;
            SyncBreakpointsToMargin(editor);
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
}
