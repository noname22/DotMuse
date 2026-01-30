namespace DotPilot.Models.Extensions;

public static class EditorModelExtensions
{
    public static void DetermineDocumentKind(this EditorModel model)
    {
        var ext = Path.GetExtension(model.FilePath).ToLowerInvariant();
        model.DocumentKind = ext switch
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
