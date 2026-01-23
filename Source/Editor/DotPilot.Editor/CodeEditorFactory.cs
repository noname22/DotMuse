using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Editor;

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
