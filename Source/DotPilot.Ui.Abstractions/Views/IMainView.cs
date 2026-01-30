using Avalonia.Input;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Abstractions.Views;

public interface IMainView : IView
{
    void SetTitle(string title);
    void UpdateMenuGestures(KeyboardShortcutsPreferences shortcuts);
    void UpdateToolbarTooltips(KeyboardShortcutsPreferences shortcuts);
    void Close();
    Task ShowFatalErrorAsync(string message);

    event EventHandler? WindowOpened;
    event EventHandler? WindowClosing;
    event EventHandler<KeyEventArgs>? KeyDown;

    // File menu events
    event EventHandler? OpenSolutionRequested;
    event EventHandler<string>? OpenRecentSolutionRequested;
    event EventHandler? SaveRequested;
    event EventHandler? SaveAllRequested;
    event EventHandler? CloseSolutionRequested;
    event EventHandler? ExitRequested;

    // Build menu events
    event EventHandler? BuildSolutionRequested;
    event EventHandler? RebuildSolutionRequested;
    event EventHandler? CleanSolutionRequested;
    event EventHandler? PublishSolutionRequested;
    event EventHandler? BuildProjectRequested;
    event EventHandler? CancelBuildRequested;

    // Debug menu events
    event EventHandler? StartDebuggingRequested;
    event EventHandler? StopDebuggingRequested;
    event EventHandler? PauseRequested;
    event EventHandler? ContinueRequested;
    event EventHandler? StepOverRequested;
    event EventHandler? StepIntoRequested;
    event EventHandler? StepOutRequested;
    event EventHandler? ToggleBreakpointRequested;

    // View menu events
    event EventHandler? ShowSolutionExplorerRequested;
    event EventHandler? ShowErrorListRequested;
    event EventHandler? ShowBuildOutputRequested;
    event EventHandler? ShowDebugOutputRequested;
    event EventHandler? ToggleThemeRequested;
    event EventHandler<int>? SetZoomRequested;

    // Navigation events
    event EventHandler? NavigateBackRequested;
    event EventHandler? NavigateForwardRequested;
}
