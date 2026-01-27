using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DotPilot.Infrastructure.LanguageServices.Queue;

namespace DotPilot.Ui.Views.Editor;

public sealed class SymbolHighlightRenderer : HighlightRenderer
{
    public SymbolHighlightRenderer(TextView textView, TextEditor textEditor)
        : base(textView, textEditor) { }

    public void SetHighlights(IReadOnlyList<DocumentHighlight> highlights, TextDocument document)
    {
        Segments.Clear();

        foreach (var highlight in highlights)
        {
            try
            {
                var startLine = document.GetLineByNumber(highlight.StartLine);
                var endLine = document.GetLineByNumber(highlight.EndLine);

                var startOffset = startLine.Offset + highlight.StartColumn - 1;
                var endOffset = endLine.Offset + highlight.EndColumn - 1;

                if (startOffset >= 0 && endOffset <= document.TextLength && startOffset < endOffset)
                {
                    Segments.Add(new TextSegment
                    {
                        StartOffset = startOffset,
                        EndOffset = endOffset
                    });
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // Document changed, ignore this highlight
            }
        }

        InvalidateLayer();
    }
}
