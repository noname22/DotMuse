using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace DotPilot.Ui.Views.Editor;

public class CurrentLineHighlighter : IBackgroundRenderer
{
    private readonly TextView _textView;
    private int? _currentLine;

    public CurrentLineHighlighter(TextView textView)
    {
        _textView = textView;
    }

    public KnownLayer Layer => KnownLayer.Background;

    public void SetCurrentLine(int? line)
    {
        _currentLine = line;
        _textView.InvalidateLayer(Layer);
    }

    public int? CurrentLine => _currentLine;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_currentLine is null) return;

        foreach (var line in textView.VisualLines)
        {
            if (line.FirstDocumentLine.LineNumber == _currentLine)
            {
                var y = line.VisualTop - textView.ScrollOffset.Y;
                var height = line.Height;

                drawingContext.DrawRectangle(
                    new SolidColorBrush(Color.FromArgb(60, 255, 238, 0)),
                    null,
                    new Rect(0, y, textView.Bounds.Width, height));

                break;
            }
        }
    }
}
