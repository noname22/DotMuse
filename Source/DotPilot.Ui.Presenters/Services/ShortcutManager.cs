using System.Timers;
using Avalonia.Input;
using DotPilot.Abstractions.Services;
using DotPilot.Abstractions.Threading;
using DotPilot.Ui.Abstractions.Services;

namespace DotPilot.Ui.Presenters.Services;

public sealed class ShortcutManager : IShortcutManager, IDisposable
{
    private const double ChordTimeoutMs = 2500;

    private readonly object _lock = new();
    private readonly Dictionary<ShortcutKey, RegisteredShortcut> _singleGestureShortcuts = [];
    private readonly Dictionary<ShortcutKey, Dictionary<ShortcutKey, RegisteredShortcut>> _chordShortcuts = [];
    private readonly System.Timers.Timer _chordTimer;
    private readonly IDispatcher _dispatcher;

    private KeyGesture? _pendingFirstGesture;

    public ChordState CurrentChordState { get; private set; } = ChordState.None;

    // Global shortcuts
    public event EventHandler? BuildSolutionRequested;
    public event EventHandler? BuildProjectRequested;
    public event EventHandler? StartDebuggingRequested;
    public event EventHandler? StopDebuggingRequested;
    public event EventHandler? StepOverRequested;
    public event EventHandler? StepIntoRequested;
    public event EventHandler? StepOutRequested;
    public event EventHandler? SaveRequested;
    public event EventHandler? SaveAllRequested;
    public event EventHandler? ShowSolutionExplorerRequested;
    public event EventHandler? ShowErrorListRequested;
    public event EventHandler? ShowBuildOutputRequested;
    public event EventHandler<ZoomEventArgs>? ZoomRequested;
    public event EventHandler? NavigateBackRequested;
    public event EventHandler? NavigateForwardRequested;

    // Editor shortcuts
    public event EventHandler? GoToDefinitionRequested;
    public event EventHandler? GoToImplementationRequested;
    public event EventHandler? FindReferencesRequested;
    public event EventHandler? ToggleBreakpointRequested;
    public event EventHandler? CommentSelectionRequested;
    public event EventHandler? UncommentSelectionRequested;

    // Chord feedback
    public event EventHandler<ChordStateChangedEventArgs>? ChordStateChanged;

    public ShortcutManager(IDispatcher dispatcher, IPreferencesService preferencesService)
    {
        _dispatcher = dispatcher;
        _chordTimer = new System.Timers.Timer(ChordTimeoutMs);
        _chordTimer.AutoReset = false;
        _chordTimer.Elapsed += OnChordTimeout;

        RegisterShortcuts(preferencesService.Current.KeyboardShortcuts);
    }

    private void RegisterShortcuts(DotPilot.Abstractions.Models.KeyboardShortcutsPreferences shortcuts)
    {
        // Global shortcuts
        RegisterShortcut(shortcuts.BuildSolution, ShortcutContext.Global, ShortcutAction.BuildSolution);
        RegisterShortcut(shortcuts.BuildProject, ShortcutContext.Global, ShortcutAction.BuildProject);
        RegisterShortcut(shortcuts.StartDebugging, ShortcutContext.Global, ShortcutAction.StartDebugging);
        RegisterShortcut(shortcuts.StopDebugging, ShortcutContext.Global, ShortcutAction.StopDebugging);
        RegisterShortcut(shortcuts.StepOver, ShortcutContext.Global, ShortcutAction.StepOver);
        RegisterShortcut(shortcuts.StepInto, ShortcutContext.Global, ShortcutAction.StepInto);
        RegisterShortcut(shortcuts.StepOut, ShortcutContext.Global, ShortcutAction.StepOut);
        RegisterShortcut(shortcuts.Save, ShortcutContext.Global, ShortcutAction.Save);
        RegisterShortcut(shortcuts.SaveAll, ShortcutContext.Global, ShortcutAction.SaveAll);
        RegisterShortcut(shortcuts.ShowSolutionExplorer, ShortcutContext.Global, ShortcutAction.ShowSolutionExplorer);
        RegisterShortcut(shortcuts.ShowErrorList, ShortcutContext.Global, ShortcutAction.ShowErrorList);
        RegisterShortcut(shortcuts.ShowBuildOutput, ShortcutContext.Global, ShortcutAction.ShowBuildOutput);
        RegisterShortcut(shortcuts.ZoomIn, ShortcutContext.Global, ShortcutAction.ZoomIn);
        RegisterShortcut(shortcuts.ZoomOut, ShortcutContext.Global, ShortcutAction.ZoomOut);
        RegisterShortcut(shortcuts.NavigateBack, ShortcutContext.Global, ShortcutAction.NavigateBack);
        RegisterShortcut(shortcuts.NavigateForward, ShortcutContext.Global, ShortcutAction.NavigateForward);

        // Editor shortcuts (can also be triggered from global context)
        RegisterShortcut(shortcuts.GoToDefinition, ShortcutContext.Editor, ShortcutAction.GoToDefinition);
        RegisterShortcut(shortcuts.GoToImplementation, ShortcutContext.Editor, ShortcutAction.GoToImplementation);
        RegisterShortcut(shortcuts.FindReferences, ShortcutContext.Editor, ShortcutAction.FindReferences);
        RegisterShortcut(shortcuts.ToggleBreakpoint, ShortcutContext.Editor, ShortcutAction.ToggleBreakpoint);
        RegisterShortcut(shortcuts.CommentSelection, ShortcutContext.Editor, ShortcutAction.CommentSelection);
        RegisterShortcut(shortcuts.UncommentSelection, ShortcutContext.Editor, ShortcutAction.UncommentSelection);
    }

    private void RegisterShortcut(string shortcutString, ShortcutContext context, ShortcutAction action)
    {
        var binding = ChordParser.Parse(shortcutString);
        if (binding is null)
            return;

        var registered = new RegisteredShortcut(context, action);

        if (binding.Value.IsChord)
        {
            var firstGesture = binding.Value.Gestures[0];
            var secondGesture = binding.Value.Gestures[1];
            var firstKey = new ShortcutKey(firstGesture.Key, firstGesture.KeyModifiers);
            var secondKey = new ShortcutKey(secondGesture.Key, secondGesture.KeyModifiers);

            if (!_chordShortcuts.TryGetValue(firstKey, out var secondMap))
            {
                secondMap = [];
                _chordShortcuts[firstKey] = secondMap;
            }
            secondMap[secondKey] = registered;
        }
        else
        {
            var gesture = binding.Value.Gestures[0];
            var key = new ShortcutKey(gesture.Key, gesture.KeyModifiers);
            _singleGestureShortcuts[key] = registered;
        }
    }

    public bool ProcessKeyDown(Key key, KeyModifiers modifiers, ShortcutContext context)
    {
        lock (_lock)
        {
            var shortcutKey = new ShortcutKey(key, modifiers);

            // Handle Escape to cancel chord
            if (key == Key.Escape && _pendingFirstGesture is not null)
            {
                ResetChordStateInternal();
                return true;
            }

            // If waiting for second key of chord
            if (_pendingFirstGesture is not null)
            {
                _chordTimer.Stop();
                var firstKey = new ShortcutKey(_pendingFirstGesture.Key, _pendingFirstGesture.KeyModifiers);

                if (_chordShortcuts.TryGetValue(firstKey, out var secondMap) &&
                    secondMap.TryGetValue(shortcutKey, out var chordShortcut))
                {
                    ResetChordStateInternal();
                    if (ContextMatches(chordShortcut.Context, context))
                    {
                        RaiseEvent(chordShortcut.Action);
                        return true;
                    }
                }

                // Second key didn't match any chord - reset and try as single gesture
                ResetChordStateInternal();
            }

            // Check if this key starts a chord
            if (_chordShortcuts.ContainsKey(shortcutKey))
            {
                _pendingFirstGesture = new KeyGesture(key, modifiers);
                _chordTimer.Start();
                var gestureString = ChordParser.GestureToString(_pendingFirstGesture);
                CurrentChordState = new ChordState(gestureString, true);
                NotifyChordStateChanged();
                return true;
            }

            // Check single gesture shortcuts
            if (_singleGestureShortcuts.TryGetValue(shortcutKey, out var singleShortcut))
            {
                if (ContextMatches(singleShortcut.Context, context))
                {
                    RaiseEvent(singleShortcut.Action);
                    return true;
                }
            }

            return false;
        }
    }

    public void ResetChordState()
    {
        lock (_lock)
        {
            ResetChordStateInternal();
        }
    }

    private void ResetChordStateInternal()
    {
        _chordTimer.Stop();
        _pendingFirstGesture = null;
        CurrentChordState = ChordState.None;
        NotifyChordStateChanged();
    }

    private void OnChordTimeout(object? sender, ElapsedEventArgs e)
    {
        lock (_lock)
        {
            ResetChordStateInternal();
        }
    }

    private void NotifyChordStateChanged()
    {
        var state = CurrentChordState;
        _dispatcher.Post(() => ChordStateChanged?.Invoke(this, new ChordStateChangedEventArgs(state)));
    }

    private static bool ContextMatches(ShortcutContext shortcutContext, ShortcutContext callingContext)
    {
        // Global shortcuts can be triggered from any context
        // Editor shortcuts can only be triggered from editor context
        return shortcutContext == ShortcutContext.Global || shortcutContext == callingContext;
    }

    private void RaiseEvent(ShortcutAction action)
    {
        _dispatcher.Post(() =>
        {
            switch (action)
            {
                case ShortcutAction.BuildSolution:
                    BuildSolutionRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.BuildProject:
                    BuildProjectRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.StartDebugging:
                    StartDebuggingRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.StopDebugging:
                    StopDebuggingRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.StepOver:
                    StepOverRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.StepInto:
                    StepIntoRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.StepOut:
                    StepOutRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.Save:
                    SaveRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.SaveAll:
                    SaveAllRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.ShowSolutionExplorer:
                    ShowSolutionExplorerRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.ShowErrorList:
                    ShowErrorListRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.ShowBuildOutput:
                    ShowBuildOutputRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.ZoomIn:
                    ZoomRequested?.Invoke(this, new ZoomEventArgs(5));
                    break;
                case ShortcutAction.ZoomOut:
                    ZoomRequested?.Invoke(this, new ZoomEventArgs(-5));
                    break;
                case ShortcutAction.NavigateBack:
                    NavigateBackRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.NavigateForward:
                    NavigateForwardRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.GoToDefinition:
                    GoToDefinitionRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.GoToImplementation:
                    GoToImplementationRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.FindReferences:
                    FindReferencesRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.ToggleBreakpoint:
                    ToggleBreakpointRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.CommentSelection:
                    CommentSelectionRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case ShortcutAction.UncommentSelection:
                    UncommentSelectionRequested?.Invoke(this, EventArgs.Empty);
                    break;
            }
        });
    }

    public void Dispose()
    {
        _chordTimer.Dispose();
    }

    private readonly record struct ShortcutKey(Key Key, KeyModifiers Modifiers);

    private sealed record RegisteredShortcut(ShortcutContext Context, ShortcutAction Action);

    private enum ShortcutAction
    {
        BuildSolution,
        BuildProject,
        StartDebugging,
        StopDebugging,
        StepOver,
        StepInto,
        StepOut,
        Save,
        SaveAll,
        ShowSolutionExplorer,
        ShowErrorList,
        ShowBuildOutput,
        ZoomIn,
        ZoomOut,
        NavigateBack,
        NavigateForward,
        GoToDefinition,
        GoToImplementation,
        FindReferences,
        ToggleBreakpoint,
        CommentSelection,
        UncommentSelection
    }
}
