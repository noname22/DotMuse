using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace DotPilot.Ui.Views.Editor;

public class HighlightRenderer : IBackgroundRenderer
{
    private readonly TextView _textView;
    private readonly TextEditor _textEditor;
    protected readonly List<TextSegment> _segments = [];

    public KnownLayer Layer => KnownLayer.Background;

    public HighlightRenderer(TextView textView, TextEditor textEditor)
    {
        _textView = textView;
        _textEditor = textEditor;
    }

    protected virtual IBrush GetHighlightBrush()
    {
        if (_textEditor.SearchResultsBrush is SolidColorBrush solidBrush)
        {
            var color = solidBrush.Color;
            return new SolidColorBrush(Color.FromArgb(191, color.R, color.G, color.B)); // 75% alpha
        }

        return _textEditor.SearchResultsBrush ?? new SolidColorBrush(Color.FromArgb(191, 81, 92, 106));
    }

    public void SetSegments(params (int start, int end)[] ranges)
    {
        _segments.Clear();
        foreach (var (start, end) in ranges)
        {
            if (start >= 0 && end > start)
                _segments.Add(new TextSegment { StartOffset = start, EndOffset = end });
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

    protected void InvalidateLayer() => _textView.InvalidateLayer(Layer);
}
