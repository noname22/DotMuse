namespace DotPilot.Core.Abstractions.Models;

public sealed class CodeEditorPreferences
{
    public bool ShowColumnRuler { get; set; } = true;
    public int ColumnRulerPosition { get; set; } = 150;
    public bool ConvertTabsToSpaces { get; set; } = true;
    public bool HighlightCurrentLine { get; set; } = true;
    public string CodeEditorTheme { get; set; } = "DarkPlus";
}

public sealed class KeyboardShortcutsPreferences
{
    // Navigation
    public string GoToDefinition { get; set; } = "F12";
    public string GoToImplementation { get; set; } = "Ctrl+F12";
    public string FindReferences { get; set; } = "Shift+F12";

    // Editing
    public string CommentSelection { get; set; } = "Ctrl+K, Ctrl+C";
    public string UncommentSelection { get; set; } = "Ctrl+K, Ctrl+U";

    // Build
    public string BuildSolution { get; set; } = "Ctrl+Shift+B";
    public string BuildProject { get; set; } = "Ctrl+B";

    // Debug
    public string StartDebugging { get; set; } = "F5";
    public string StopDebugging { get; set; } = "Shift+F5";
    public string ToggleBreakpoint { get; set; } = "F9";
    public string StepOver { get; set; } = "F10";
    public string StepInto { get; set; } = "F11";
    public string StepOut { get; set; } = "Shift+F11";

    // Zoom (changed from Ctrl+Plus/Minus to avoid conflict with navigation)
    public string ZoomIn { get; set; } = "Ctrl+Shift+OemPeriod";
    public string ZoomOut { get; set; } = "Ctrl+Shift+OemComma";

    // Navigation History
    public string NavigateBack { get; set; } = "Ctrl+OemMinus";
    public string NavigateForward { get; set; } = "Ctrl+Shift+OemMinus";

    // File
    public string Save { get; set; } = "Ctrl+S";
    public string SaveAll { get; set; } = "Ctrl+Shift+S";

    // View Panels
    public string ShowSolutionExplorer { get; set; } = "Ctrl+Alt+L";
    public string ShowErrorList { get; set; } = "Ctrl+Alt+E";
    public string ShowBuildOutput { get; set; } = "Ctrl+Alt+O";
}

public sealed class Preferences
{
    public CodeEditorPreferences CodeEditor { get; set; } = new();
    public KeyboardShortcutsPreferences KeyboardShortcuts { get; set; } = new();
}
