using AvaloniaEdit.Document;
using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Presenters.Dock;

public class CodeEditorDocumentViewModel : DocumentViewModelBase
{
    private int _caretLine = 1;
    private int _caretColumn = 1;
    private int _scrollLine;
    private int _scrollColumn;
    private TextLocation _navigateTo;
    private DocumentKind _documentKind = DocumentKind.Unknown;
    private double _fontSize = 14.0;

    public int CaretLine
    {
        get => _caretLine;
        set
        {
            if (_caretLine == value) return;
            _caretLine = value;
            OnPropertyChanged();
        }
    }

    public int CaretColumn
    {
        get => _caretColumn;
        set
        {
            if (_caretColumn == value) return;
            _caretColumn = value;
            OnPropertyChanged();
        }
    }

    public int ScrollLine
    {
        get => _scrollLine;
        set
        {
            if (_scrollLine == value) return;
            _scrollLine = value;
            OnPropertyChanged();
        }
    }

    public int ScrollColumn
    {
        get => _scrollColumn;
        set
        {
            if (_scrollColumn == value) return;
            _scrollColumn = value;
            OnPropertyChanged();
        }
    }

    public TextLocation NavigateTo
    {
        get => _navigateTo;
        set
        {
            if (_navigateTo == value) return;
            _navigateTo = value;
            OnPropertyChanged();
        }
    }

    public DocumentKind DocumentKind
    {
        get => _documentKind;
        set
        {
            if (_documentKind == value) return;
            _documentKind = value;
            OnPropertyChanged();
        }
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

    public CodeEditorDocumentViewModel()
    {
        Id = $"document_{Guid.NewGuid():N}";
        Document = new TextDocument();
    }

    public CodeEditorDocumentViewModel(string filePath, string initialContent) : this()
    {
        FilePath = filePath;
        Document = new TextDocument(initialContent);
        DocumentKind = GetDocumentKind(filePath);
        Title = Path.GetFileName(filePath);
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
