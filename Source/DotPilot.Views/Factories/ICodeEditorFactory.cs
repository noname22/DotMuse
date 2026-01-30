using DotPilot.Models;

namespace DotPilot.Views.Factories;

public interface ICodeEditorFactory
{
    TextEditorBaseView Create(DocumentKind kind);
}
