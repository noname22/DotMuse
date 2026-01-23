using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DotPilot.LanguageServices.Queue;

namespace DotPilot.Editor;

public sealed class SymbolHighlightRenderer : IBackgroundRenderer
{
    private readonly TextView _textView;
    private readonly TextEditor _textEditor;
    private readonly List<TextSegment> _segments = [];

    public SymbolHighlightRenderer(TextView textView, TextEditor textEditor)
    {
        _textView = textView;
        _textEditor = textEditor;
    }

    private IBrush GetHighlightBrush()
    {
        if (_textEditor.SearchResultsBrush is SolidColorBrush solidBrush)
        {
            var color = solidBrush.Color;
            return new SolidColorBrush(Color.FromArgb(191, color.R, color.G, color.B)); // 75% alpha
        }

        return _textEditor.SearchResultsBrush ?? new SolidColorBrush(Color.FromArgb(191, 81, 92, 106));
    }

    public KnownLayer Layer => KnownLayer.Background;

    public void SetHighlights(IReadOnlyList<DocumentHighlight> highlights, TextDocument document)
    {
        _segments.Clear();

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
                    _segments.Add(new TextSegment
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

        _textView.InvalidateLayer(Layer);
    }

    public void ClearHighlights()
    {
        if (_segments.Count > 0)
        {
            _segments.Clear();
            _textView.InvalidateLayer(Layer);
        }
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_segments.Count == 0) return;

        var document = textView.Document;
        if (document is null) return;

        foreach (var segment in _segments)
        {
            // Skip segments outside the visible area for performance
            if (segment.EndOffset < textView.VisualLines.FirstOrDefault()?.FirstDocumentLine.Offset)
                continue;

            if (segment.StartOffset > textView.VisualLines.LastOrDefault()?.LastDocumentLine.EndOffset)
                continue;

            var builder = new BackgroundGeometryBuilder
            {
                CornerRadius = 2
            };
            builder.AddSegment(textView, segment);

            var geometry = builder.CreateGeometry();
            if (geometry is not null)
            {
                drawingContext.DrawGeometry(GetHighlightBrush(), null, geometry);
            }
        }
    }
}
