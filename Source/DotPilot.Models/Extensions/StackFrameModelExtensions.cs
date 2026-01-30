namespace DotPilot.Models.Extensions;

public static class StackFrameModelExtensions
{
    extension(StackFrameModel model)
    {
        public string? FileName => model.FilePath is not null ? Path.GetFileName(model.FilePath) : null;

        public string DisplayText => model.FilePath is not null && model.Line is not null
            ? $"{model.Name} at {Path.GetFileName(model.FilePath)}:{model.Line}"
            : model.Name;
    }

    public static StackFrameModel FromStackFrame(StackFrame frame) =>
        new(frame.Id, frame.Name, frame.FilePath, frame.Line, frame.Column, frame.ModuleName);
}
