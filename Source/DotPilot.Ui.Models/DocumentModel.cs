using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Models;

public class DocumentModel : ObservableModel
{
    private string _filePath = string.Empty;
    private string _fileName = string.Empty;
    private bool _isDirty;
    private int _caretLine = 1;
    private int _caretColumn = 1;
    private int _scrollLine;
    private int _scrollColumn;

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (SetProperty(ref _filePath, value))
                FileName = Path.GetFileName(value);
        }
    }

    public string FileName
    {
        get => _fileName;
        private set => SetProperty(ref _fileName, value);
    }

    public bool IsDirty
    {
        get => _isDirty;
        set => SetProperty(ref _isDirty, value);
    }

    public int CaretLine
    {
        get => _caretLine;
        set => SetProperty(ref _caretLine, value);
    }

    public int CaretColumn
    {
        get => _caretColumn;
        set => SetProperty(ref _caretColumn, value);
    }

    public int ScrollLine
    {
        get => _scrollLine;
        set => SetProperty(ref _scrollLine, value);
    }

    public int ScrollColumn
    {
        get => _scrollColumn;
        set => SetProperty(ref _scrollColumn, value);
    }
}
