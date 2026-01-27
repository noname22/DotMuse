using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Views.Editor;

public class CodeEditorFactory : ICodeEditorFactory
{
    public TextEditorBase Create(DocumentKind kind)
    {
        return kind switch
        {
            DocumentKind.CSharp => new CSharpCodeEditor(),
            DocumentKind.Razor => new CSharpCodeEditor(),
            _ => new TextEditorBase()
        };
    }
}
