using AvaloniaEdit.Document;
using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Models.Documents;

public class CodeEditorDocumentModel : ObservableModel
{
    private string _filePath = string.Empty;
    private bool _isDirty;
    private int _caretLine = 1;
    private int _caretColumn = 1;
    private int _scrollLine;
    private int _scrollColumn;
    private TextLocation _navigateTo;
    private DocumentKind _documentKind = DocumentKind.Unknown;
    private double _fontSize = 14.0;

    public string Id { get; }

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (SetProperty(ref _filePath, value))
                OnPropertyChanged(nameof(Title));
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        set
        {
            if (SetProperty(ref _isDirty, value))
                OnPropertyChanged(nameof(Title));
        }
    }

    public string Title => IsDirty ? $"{FileName}*" : FileName;

    public string FileName => Path.GetFileName(FilePath);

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

    public TextLocation NavigateTo
    {
        get => _navigateTo;
        set => SetProperty(ref _navigateTo, value);
    }

    public DocumentKind DocumentKind
    {
        get => _documentKind;
        set => SetProperty(ref _documentKind, value);
    }

    public double FontSize
    {
        get => _fontSize;
        set
        {
            if (Math.Abs(_fontSize - value) < 0.001) return;
            _fontSize = value;
            OnPropertyChanged();
        }
    }

    public TextDocument Document { get; }

    public CodeEditorDocumentModel()
    {
        Id = $"document_{Guid.NewGuid():N}";
        Document = new TextDocument();
    }

    public CodeEditorDocumentModel(string filePath, string initialContent) : this()
    {
        FilePath = filePath;
        Document = new TextDocument(initialContent);
        DocumentKind = GetDocumentKind(filePath);
    }

    private static DocumentKind GetDocumentKind(string filePath)
    {
        var extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".cs" => DocumentKind.CSharp,
            ".razor" or ".cshtml" => DocumentKind.Razor,
            ".xaml" or ".axaml" => DocumentKind.Xaml,
            ".json" => DocumentKind.Json,
            ".xml" or ".csproj" or ".props" or ".targets" or ".slnx" => DocumentKind.Xml,
            ".md" or ".markdown" => DocumentKind.Markdown,
            _ => DocumentKind.Text
        };
    }
}
