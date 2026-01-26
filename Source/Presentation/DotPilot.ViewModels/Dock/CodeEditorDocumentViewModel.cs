using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;
using DotPilot.Core.Abstractions.Models;

namespace DotPilot.ViewModels.Dock;

public partial class CodeEditorDocumentViewModel : DocumentViewModelBase
{
    [ObservableProperty]
    private int _caretLine = 1;

    [ObservableProperty]
    private int _caretColumn = 1;

    [ObservableProperty]
    private int _scrollLine;

    [ObservableProperty]
    private int _scrollColumn;

    [ObservableProperty]
    private TextLocation _navigateTo;

    [ObservableProperty]
    private DocumentKind _documentKind = DocumentKind.Unknown;

    [ObservableProperty]
    private double _fontSize = 14.0;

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
