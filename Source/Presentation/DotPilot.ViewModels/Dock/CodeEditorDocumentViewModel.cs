using CommunityToolkit.Mvvm.ComponentModel;
using DotPilot.Core.Abstractions.Models;

namespace DotPilot.ViewModels.Dock;

public partial class CodeEditorDocumentViewModel : DocumentViewModelBase
{
    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private int _caretLine = 1;

    [ObservableProperty]
    private int _caretColumn = 1;

    [ObservableProperty]
    private DocumentKind _documentKind = DocumentKind.Unknown;

    public CodeEditorDocumentViewModel()
    {
        Id = $"document_{Guid.NewGuid():N}";
    }

    public CodeEditorDocumentViewModel(string filePath, string content) : this()
    {
        FilePath = filePath;
        Content = content;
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
            ".xml" or ".csproj" or ".props" or ".targets" => DocumentKind.Xml,
            ".md" or ".markdown" => DocumentKind.Markdown,
            _ => DocumentKind.Text
        };
    }
}
