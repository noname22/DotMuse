using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;
using DotPilot.Abstractions.Models;

namespace DotPilot.Ui.Views.Editor;

public class UnusedCodeDimmer : DocumentColorizingTransformer
{
    private const byte DimmedAlpha = 128;

    private IReadOnlyList<DiagnosticInfo> _diagnostics = [];

    public void SetDiagnostics(IReadOnlyList<DiagnosticInfo> diagnostics)
    {
        _diagnostics = diagnostics;
    }

    protected override void ColorizeLine(DocumentLine line)
    {
        var lineNumber = line.LineNumber;

        foreach (var diagnostic in _diagnostics)
        {
            if (diagnostic.Id is not ("CS8019" or "CS8933")) continue;
            if (diagnostic.StartLine > lineNumber || diagnostic.EndLine < lineNumber) continue;

            var startCol = diagnostic.StartLine == lineNumber ? diagnostic.StartColumn : 1;
            var endCol = diagnostic.EndLine == lineNumber ? diagnostic.EndColumn : line.Length + 1;

            var startOffset = line.Offset + Math.Max(0, startCol - 1);
            var endOffset = line.Offset + Math.Min(line.Length, endCol - 1);

            if (startOffset >= endOffset) continue;

            ChangeLinePart(startOffset, endOffset, element =>
            {
                if (element.TextRunProperties.ForegroundBrush is ISolidColorBrush existingBrush)
                {
                    var color = existingBrush.Color;
                    var dimmedColor = Color.FromArgb(DimmedAlpha, color.R, color.G, color.B);
                    element.TextRunProperties.SetForegroundBrush(new SolidColorBrush(dimmedColor));
                }
            });
        }
    }
}
