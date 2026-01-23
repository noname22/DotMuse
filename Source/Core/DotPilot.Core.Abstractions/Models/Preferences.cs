namespace DotPilot.Core.Abstractions.Models;

public sealed class CodeEditorPreferences
{
    public bool ShowColumnRuler { get; set; } = true;
    public int ColumnRulerPosition { get; set; } = 150;
    public bool ConvertTabsToSpaces { get; set; } = true;
    public bool HighlightCurrentLine { get; set; } = true;
    public string CodeEditorTheme { get; set; } = "DarkPlus";
}

public sealed class Preferences
{
    public CodeEditorPreferences CodeEditor { get; set; } = new();
}
