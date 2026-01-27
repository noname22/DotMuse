using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Mvp.Models;

public class StackFrameModel : ObservableModel
{
    public int Id { get; }
    public string Name { get; }
    public string? FilePath { get; }
    public string? FileName { get; }
    public int? Line { get; }
    public int? Column { get; }
    public string? ModuleName { get; }
    public string DisplayText { get; }

    public StackFrameModel(StackFrame frame)
    {
        Id = frame.Id;
        Name = frame.Name;
        FilePath = frame.FilePath;
        FileName = frame.FilePath is not null ? Path.GetFileName(frame.FilePath) : null;
        Line = frame.Line;
        Column = frame.Column;
        ModuleName = frame.ModuleName;
        DisplayText = FilePath is not null && Line is not null
            ? $"{Name} at {FileName}:{Line}"
            : Name;
    }
}
