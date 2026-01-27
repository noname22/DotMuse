using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;


namespace DotPilot.Ui.Models;

public class PreferencesModel : ObservableModel
{
    private double _fontSize = 14;
    private string _fontFamily = "Cascadia Code";
    private bool _wordWrap;
    private bool _showLineNumbers = true;
    private int _tabSize = 4;
    private bool _insertSpaces = true;

    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    public string FontFamily
    {
        get => _fontFamily;
        set => SetProperty(ref _fontFamily, value);
    }

    public bool WordWrap
    {
        get => _wordWrap;
        set => SetProperty(ref _wordWrap, value);
    }

    public bool ShowLineNumbers
    {
        get => _showLineNumbers;
        set => SetProperty(ref _showLineNumbers, value);
    }

    public int TabSize
    {
        get => _tabSize;
        set => SetProperty(ref _tabSize, value);
    }

    public bool InsertSpaces
    {
        get => _insertSpaces;
        set => SetProperty(ref _insertSpaces, value);
    }

    public void ApplyFrom(Preferences prefs)
    {
        TabSize = prefs.CodeEditor.ConvertTabsToSpaces ? 4 : 8;
        InsertSpaces = prefs.CodeEditor.ConvertTabsToSpaces;
        ShowLineNumbers = true;
    }
}
