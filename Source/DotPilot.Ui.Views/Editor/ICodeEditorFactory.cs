using DotPilot.Models;

namespace DotPilot.Ui.Views.Editor;

public interface ICodeEditorFactory
{
    TextEditorBase Create(DocumentKind kind);
}
