using AvaloniaEdit.Document;

namespace DotPilot.Models;

public class CodeEditorDocumentModel : ObservableModel
{
    public string Id { get; }
    public TextDocument Document { get; }

    public string FilePath { get; set => SetProperty(ref field, value); } = string.Empty;
    public string FileName { get; set => SetProperty(ref field, value); } = string.Empty;
    public string Title { get; set => SetProperty(ref field, value); } = string.Empty;
    public bool IsDirty { get; set => SetProperty(ref field, value); }
    public int CaretLine { get; set => SetProperty(ref field, value); } = 1;
    public int CaretColumn { get; set => SetProperty(ref field, value); } = 1;
    public int ScrollLine { get; set => SetProperty(ref field, value); }
    public int ScrollColumn { get; set => SetProperty(ref field, value); }
    public TextLocation NavigateTo { get; set => SetProperty(ref field, value); }
    public DocumentKind DocumentKind { get; set => SetProperty(ref field, value); } = DocumentKind.Unknown;
    public double FontSize { get; set => SetProperty(ref field, value); } = 14.0;

    public CodeEditorDocumentModel()
    {
        Id = $"document_{Guid.NewGuid():N}";
        Document = new TextDocument();
    }

    public CodeEditorDocumentModel(string filePath, string initialContent) : this()
    {
        FilePath = filePath;
        FileName = Path.GetFileName(filePath);
        Title = FileName;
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
