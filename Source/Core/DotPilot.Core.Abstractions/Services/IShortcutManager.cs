using Avalonia.Input;

namespace DotPilot.Core.Abstractions.Services;

public interface IShortcutManager
{
    bool ProcessKeyDown(Key key, KeyModifiers modifiers, ShortcutContext context);
    void ResetChordState();
    ChordState CurrentChordState { get; }

    // Global shortcuts
    event EventHandler? BuildSolutionRequested;
    event EventHandler? BuildProjectRequested;
    event EventHandler? StartDebuggingRequested;
    event EventHandler? StopDebuggingRequested;
    event EventHandler? StepOverRequested;
    event EventHandler? StepIntoRequested;
    event EventHandler? StepOutRequested;
    event EventHandler? SaveRequested;
    event EventHandler? SaveAllRequested;
    event EventHandler? ShowSolutionExplorerRequested;
    event EventHandler? ShowErrorListRequested;
    event EventHandler? ShowBuildOutputRequested;
    event EventHandler<ZoomEventArgs>? ZoomRequested;
    event EventHandler? NavigateBackRequested;
    event EventHandler? NavigateForwardRequested;

    // Editor shortcuts
    event EventHandler? GoToDefinitionRequested;
    event EventHandler? GoToImplementationRequested;
    event EventHandler? FindReferencesRequested;
    event EventHandler? ToggleBreakpointRequested;
    event EventHandler? CommentSelectionRequested;
    event EventHandler? UncommentSelectionRequested;

    // Chord feedback
    event EventHandler<ChordStateChangedEventArgs>? ChordStateChanged;
}

public enum ShortcutContext
{
    Global,
    Editor
}

public sealed class ChordState
{
    public static ChordState None { get; } = new(null, false);

    public string? PendingChord { get; }
    public bool IsWaitingForNextKey { get; }

    public ChordState(string? pendingChord, bool isWaitingForNextKey)
    {
        PendingChord = pendingChord;
        IsWaitingForNextKey = isWaitingForNextKey;
    }
}

public sealed class ChordStateChangedEventArgs : EventArgs
{
    public ChordState State { get; }

    public ChordStateChangedEventArgs(ChordState state)
    {
        State = state;
    }
}

public sealed class ZoomEventArgs : EventArgs
{
    public int Delta { get; }

    public ZoomEventArgs(int delta)
    {
        Delta = delta;
    }
}
