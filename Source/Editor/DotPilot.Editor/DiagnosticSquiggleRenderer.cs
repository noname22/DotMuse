using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Editor;

public class DiagnosticSquiggleRenderer : IBackgroundRenderer
{
    private readonly TextView _textView;
    private readonly HashSet<int> _dirtyLines = [];
    private IReadOnlyList<DiagnosticInfo> _diagnostics = [];

    private static readonly Color ErrorColor = Color.Parse("#F14C4C");
    private static readonly Color WarningColor = Color.Parse("#CCA700");
    private static readonly Color InfoColor = Color.Parse("#3794FF");

    public DiagnosticSquiggleRenderer(TextView textView)
    {
        _textView = textView;
    }

    public KnownLayer Layer => KnownLayer.Text;

    public void MarkLinesAsDirty(int offset, int removalLength, string insertedText)
    {
        var document = _textView.Document;
        if (document is null) return;

        try
        {
            var startLine = document.GetLineByOffset(offset).LineNumber;
            var endLine = startLine;

            if (insertedText.Length > 0)
            {
                var endOffset = Math.Min(offset + insertedText.Length, document.TextLength);
                endLine = document.GetLineByOffset(endOffset).LineNumber;
            }

            for (var line = startLine; line <= endLine; line++)
            {
                _dirtyLines.Add(line);
            }

            _textView.InvalidateLayer(Layer);
        }
        catch (ArgumentOutOfRangeException)
        {
            // Document state inconsistent, ignore
        }
    }

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _diagnostics = diagnostics;
        _dirtyLines.Clear();
        _textView.InvalidateLayer(Layer);
    }

    public DiagnosticInfo? GetDiagnosticAtPosition(int line, int column)
    {
        if (_dirtyLines.Contains(line)) return null;

        foreach (var diagnostic in _diagnostics)
        {
            if (diagnostic.Severity == DiagnosticSeverity.Hidden) continue;

            if (line < diagnostic.StartLine || line > diagnostic.EndLine) continue;

            if (line == diagnostic.StartLine && column < diagnostic.StartColumn) continue;
            if (line == diagnostic.EndLine && column > diagnostic.EndColumn) continue;

            return diagnostic;
        }
        return null;
    }

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_diagnostics.Count == 0) return;

        var document = textView.Document;
        if (document is null) return;

        foreach (var visualLine in textView.VisualLines)
        {
            var lineNumber = visualLine.FirstDocumentLine.LineNumber;

            if (_dirtyLines.Contains(lineNumber)) continue;

            foreach (var diagnostic in _diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Hidden) continue;
                if (diagnostic.StartLine > lineNumber || diagnostic.EndLine < lineNumber) continue;

                try
                {
                    var color = GetColorForSeverity(diagnostic.Severity);
                    DrawDiagnosticOnLine(textView, drawingContext, visualLine, diagnostic, color);
                }
                catch (ArgumentOutOfRangeException)
                {
                    // Document changed since diagnostics were computed
                }
            }
        }
    }

    private static Color GetColorForSeverity(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Error => ErrorColor,
        DiagnosticSeverity.Warning => WarningColor,
        _ => InfoColor
    };

    private static void DrawDiagnosticOnLine(
        TextView textView,
        DrawingContext context,
        VisualLine visualLine,
        DiagnosticInfo diagnostic,
        Color color)
    {
        var document = textView.Document;
        var lineNumber = visualLine.FirstDocumentLine.LineNumber;
        var docLine = document.GetLineByNumber(lineNumber);

        // Calculate start column for this line
        int startCol;
        if (diagnostic.StartLine == lineNumber)
        {
            startCol = Math.Max(1, diagnostic.StartColumn);
        }
        else
        {
            startCol = 1;
        }

        // Calculate end column for this line
        int endCol;
        if (diagnostic.EndLine == lineNumber)
        {
            endCol = Math.Min(docLine.Length + 1, diagnostic.EndColumn);
        }
        else
        {
            endCol = docLine.Length + 1;
        }

        // Handle zero-width diagnostics by extending to at least one character
        if (endCol <= startCol)
        {
            endCol = Math.Min(startCol + 1, docLine.Length + 1);
        }

        if (startCol > docLine.Length) return;

        var startOffset = docLine.Offset + startCol - 1;
        var endOffset = docLine.Offset + endCol - 1;

        var segment = new TextSegment { StartOffset = startOffset, EndOffset = endOffset };

        foreach (var rect in BackgroundGeometryBuilder.GetRectsForSegment(textView, segment))
        {
            DrawWavyLine(context, rect, color);
        }
    }

    private static void DrawWavyLine(DrawingContext context, Rect rect, Color color)
    {
        const double waveHeight = 1.5;
        const double waveLength = 6.0;

        var y = rect.Bottom - 1;
        var startX = rect.Left;
        var endX = rect.Right;

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(startX, y), false);
            var x = startX;
            var up = true;

            while (x < endX)
            {
                var nextX = Math.Min(x + waveLength / 2, endX);
                var nextY = up ? y - waveHeight : y + waveHeight;
                ctx.LineTo(new Point(nextX, nextY));
                x = nextX;
                up = !up;
            }
            ctx.EndFigure(false);
        }

        var pen = new Pen(new SolidColorBrush(color), 1.5);
        context.DrawGeometry(null, pen, geometry);
    }
}
