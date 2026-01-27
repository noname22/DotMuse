using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;

using AvaloniaEdit.Document;

namespace DotPilot.Ui.Models;

public class EditorModel : DocumentModel
{
    private DocumentKind _documentKind = DocumentKind.Unknown;
    private TextDocument? _document;
    private double _fontSize = 14.0;
    private TextLocation _navigateTo;

    public DocumentKind DocumentKind
    {
        get => _documentKind;
        set => SetProperty(ref _documentKind, value);
    }

    public TextDocument? Document
    {
        get => _document;
        set => SetProperty(ref _document, value);
    }

    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    public TextLocation NavigateTo
    {
        get => _navigateTo;
        set => SetProperty(ref _navigateTo, value);
    }

    public void DetermineDocumentKind()
    {
        var ext = Path.GetExtension(FilePath).ToLowerInvariant();
        DocumentKind = ext switch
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
