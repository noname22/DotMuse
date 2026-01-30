using DotPilot.Models;
using DotPilot.Views.Editor;

namespace DotPilot.Views.Factories;

public class CodeEditorFactory : ICodeEditorFactory
{
    public TextEditorBaseView Create(DocumentKind kind)
    {
        return kind switch
        {
            DocumentKind.CSharp => new CSharpCodeEditor(),
            DocumentKind.Razor => new CSharpCodeEditor(),
            _ => new TextEditorBaseView()
        };
    }
}
