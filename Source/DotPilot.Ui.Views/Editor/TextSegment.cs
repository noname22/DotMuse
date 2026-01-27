using AvaloniaEdit.Document;

namespace DotPilot.Ui.Views.Editor;

public sealed class TextSegment : ISegment
{
    public int StartOffset { get; init; }
    public int EndOffset { get; init; }
    public int Offset => StartOffset;
    public int Length => EndOffset - StartOffset;
}
