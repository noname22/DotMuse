using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Editor;

public interface ICodeEditorFactory
{
    TextEditorBase Create(DocumentKind kind);
}
