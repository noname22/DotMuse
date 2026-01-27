using System.Diagnostics;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Views.Editor;

public class DiagnosticSquiggleRenderer : IBackgroundRenderer
{
    private readonly TextView _textView;
    private readonly HashSet<int> _dirtyLines = [];
    private readonly List<AdjustedDiagnostic> _diagnostics = [];
    private readonly Stopwatch _timeSinceLastEdit = new();

    private static readonly Color ErrorColor = Color.Parse("#F14C4C");
    private static readonly Color WarningColor = Color.Parse("#CCA700");
    private static readonly Color InfoColor = Color.Parse("#3794FF");

    public DiagnosticSquiggleRenderer(TextView textView)
    {
        _textView = textView;
    }

    public KnownLayer Layer => KnownLayer.Text;

    public void OnLinesChanged(int lineNumber, int delta)
    {
        _dirtyLines.Add(lineNumber);
        _timeSinceLastEdit.Restart();

        // Shift all diagnostics on subsequent lines
        foreach (var diagnostic in _diagnostics)
        {
            if (diagnostic.StartLine > lineNumber)
            {
                diagnostic.StartLine += delta;
                diagnostic.EndLine += delta;
            }
        }

        _textView.InvalidateLayer(Layer);
    }

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _diagnostics.Clear();
        foreach (var d in diagnostics)
        {
            _diagnostics.Add(new AdjustedDiagnostic(d));
        }

        // Only clear dirty lines if enough time has passed since last edit.
        // This prevents stale diagnostics (from analysis that started before
        // recent edits) from showing on recently edited lines.
        // 600ms accounts for 500ms debounce + some analysis time.
        if (!_timeSinceLastEdit.IsRunning || _timeSinceLastEdit.ElapsedMilliseconds > 600)
        {
            _dirtyLines.Clear();
        }

        _textView.InvalidateLayer(Layer);
    }

    public DiagnosticInfo? GetDiagnosticAtPosition(int line, int column)
    {
        if (_dirtyLines.Contains(line)) return null;

        foreach (var diagnostic in _diagnostics)
        {
            if (diagnostic.Original.Severity == DiagnosticSeverity.Hidden) continue;

            if (line < diagnostic.StartLine || line > diagnostic.EndLine) continue;

            if (line == diagnostic.StartLine && column < diagnostic.Original.StartColumn) continue;
            if (line == diagnostic.EndLine && column > diagnostic.Original.EndColumn) continue;

            return diagnostic.Original;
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
                if (diagnostic.Original.Severity == DiagnosticSeverity.Hidden) continue;
                if (diagnostic.StartLine > lineNumber || diagnostic.EndLine < lineNumber) continue;

                try
                {
                    var color = GetColorForSeverity(diagnostic.Original.Severity);
                    DrawDiagnosticOnLine(textView, drawingContext, visualLine, diagnostic, lineNumber, color);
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
        AdjustedDiagnostic diagnostic,
        int lineNumber,
        Color color)
    {
        var document = textView.Document;
        var docLine = document.GetLineByNumber(lineNumber);

        // Calculate start column for this line
        int startCol;
        if (diagnostic.StartLine == lineNumber)
        {
            startCol = Math.Max(1, diagnostic.Original.StartColumn);
        }
        else
        {
            startCol = 1;
        }

        // Calculate end column for this line
        int endCol;
        if (diagnostic.EndLine == lineNumber)
        {
            endCol = Math.Min(docLine.Length + 1, diagnostic.Original.EndColumn);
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

    private sealed class AdjustedDiagnostic(DiagnosticInfo original)
    {
        public DiagnosticInfo Original { get; } = original;
        public int StartLine { get; set; } = original.StartLine;
        public int EndLine { get; set; } = original.EndLine;
    }
}
