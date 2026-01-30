using AvaloniaEdit.Document;

namespace DotPilot.Models;

public class EditorModel : DocumentModel
{
    public DocumentKind DocumentKind { get; set => SetProperty(ref field, value); } = DocumentKind.Unknown;
    public TextDocument? Document { get; set => SetProperty(ref field, value); }
    public double FontSize { get; set => SetProperty(ref field, value); } = 14.0;
    public TextLocation NavigateTo { get; set => SetProperty(ref field, value); }
}
