using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace DotPilot.Ui.Views.Editor;

public class BreakpointMargin : AbstractMargin
{
    private const double MarginWidth = 20;
    private readonly TextEditorBase _editorBase;
    private readonly HashSet<int> _breakpointLines = [];

    public BreakpointMargin(TextEditorBase editorBase)
    {
        _editorBase = editorBase;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(MarginWidth, 0);
    }

    public override void Render(DrawingContext context)
    {
        var textView = TextView;
        if (textView is null) return;

        context.DrawRectangle(
            new SolidColorBrush(Color.Parse("#333333")),
            null,
            new Rect(0, 0, Bounds.Width, Bounds.Height));

        foreach (var line in textView.VisualLines)
        {
            var lineNumber = line.FirstDocumentLine.LineNumber;

            if (_breakpointLines.Contains(lineNumber))
            {
                var y = line.VisualTop - textView.ScrollOffset.Y;
                var height = line.Height;

                var centerX = MarginWidth / 2;
                var centerY = y + height / 2;
                var radius = Math.Min(MarginWidth, height) / 2 - 2;

                context.DrawEllipse(
                    new SolidColorBrush(Color.Parse("#E51400")),
                    null,
                    new Point(centerX, centerY),
                    radius,
                    radius);
            }
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var textView = TextView;
        if (textView is null) return;

        var position = e.GetPosition(this);
        var line = GetLineFromPosition(position);

        if (line > 0)
        {
            ToggleBreakpoint(line);
            _editorBase.ToggleBreakpoint(line);
        }

        e.Handled = true;
    }

    private int GetLineFromPosition(Point position)
    {
        var textView = TextView;
        if (textView is null) return 0;

        var visualLine = textView.GetVisualLineFromVisualTop(position.Y + textView.ScrollOffset.Y);
        return visualLine?.FirstDocumentLine.LineNumber ?? 0;
    }

    public void ToggleBreakpoint(int line)
    {
        if (_breakpointLines.Contains(line))
        {
            _breakpointLines.Remove(line);
        }
        else
        {
            _breakpointLines.Add(line);
        }

        InvalidateVisual();
    }

    public void SetBreakpoint(int line, bool enabled)
    {
        if (enabled)
        {
            _breakpointLines.Add(line);
        }
        else
        {
            _breakpointLines.Remove(line);
        }

        InvalidateVisual();
    }

    public void ClearBreakpoints()
    {
        _breakpointLines.Clear();
        InvalidateVisual();
    }

    public IReadOnlySet<int> BreakpointLines => _breakpointLines;

    protected override void OnTextViewChanged(TextView? oldTextView, TextView? newTextView)
    {
        if (oldTextView is not null)
        {
            oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
        }

        base.OnTextViewChanged(oldTextView, newTextView);

        if (newTextView is not null)
        {
            newTextView.VisualLinesChanged += OnVisualLinesChanged;
        }
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e)
    {
        InvalidateVisual();
    }
}
