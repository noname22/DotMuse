namespace DotPilot.Models.Extensions;

public static class CodeEditorDocumentModelExtensions
{
    extension(CodeEditorDocumentModel)
    {
        public static DocumentKind GetDocumentKind(string filePath)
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
}
