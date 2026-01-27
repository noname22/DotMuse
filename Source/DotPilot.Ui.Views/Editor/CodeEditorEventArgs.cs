namespace DotPilot.Ui.Views.Editor;

public sealed class CaretPositionChangedEventArgs(int line, int column) : EventArgs
{
    public int Line { get; } = line;
    public int Column { get; } = column;
}

public sealed class BreakpointToggledEventArgs(string filePath, int line) : EventArgs
{
    public string FilePath { get; } = filePath;
    public int Line { get; } = line;
}

public sealed class ZoomRequestedEventArgs(int delta) : EventArgs
{
    public int Delta { get; } = delta;
}

public sealed class TextContentChangedEventArgs(
    string text,
    int offset,
    int removalLength,
    string insertedText) : EventArgs
{
    public string Text { get; } = text;
    public int Offset { get; } = offset;
    public int RemovalLength { get; } = removalLength;
    public string InsertedText { get; } = insertedText;
}

public sealed class NavigationRequestedEventArgs(string filePath, int line, int column) : EventArgs
{
    public string FilePath { get; } = filePath;
    public int Line { get; } = line;
    public int Column { get; } = column;
}
