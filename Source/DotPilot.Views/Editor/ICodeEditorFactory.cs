using DotPilot.Models;

namespace DotPilot.Views.Editor;

public interface ICodeEditorFactory
{
    TextEditorBase Create(DocumentKind kind);
}
