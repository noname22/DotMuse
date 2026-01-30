namespace DotPilot.Models.Extensions;

public static class PreferencesModelExtensions
{
    public static void ApplyFrom(this PreferencesModel model, Preferences prefs)
    {
        model.TabSize = prefs.CodeEditor.ConvertTabsToSpaces ? 4 : 8;
        model.InsertSpaces = prefs.CodeEditor.ConvertTabsToSpaces;
        model.ShowLineNumbers = true;
    }
}
