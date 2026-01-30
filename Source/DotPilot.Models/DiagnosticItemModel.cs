namespace DotPilot.Models;

public class DiagnosticItemModel : ObservableModel
{
    public string Id { get; }
    public string Message { get; }
    public DiagnosticSeverity Severity { get; }
    public string FilePath { get; }
    public string FileName { get; }
    public int StartLine { get; }
    public int StartColumn { get; }
    public int EndLine { get; }
    public int EndColumn { get; }
    public string? ProjectName { get; }
    public string OriginalLine { get; }
    public long SequenceNumber { get; }

    public bool IsVisible { get; set => SetProperty(ref field, value); } = true;

    public DiagnosticItemModel(DiagnosticInfo diagnostic)
    {
        Id = diagnostic.Id;
        Message = diagnostic.Message;
        Severity = diagnostic.Severity;
        FilePath = diagnostic.FilePath;
        FileName = Path.GetFileName(diagnostic.FilePath);
        StartLine = diagnostic.StartLine;
        StartColumn = diagnostic.StartColumn;
        EndLine = diagnostic.EndLine;
        EndColumn = diagnostic.EndColumn;
        ProjectName = diagnostic.ProjectName;
        OriginalLine = diagnostic.OriginalLine
            ?? $"{FilePath}({StartLine},{StartColumn}): {Severity.ToString().ToLowerInvariant()} {Id}: {Message}";
        SequenceNumber = diagnostic.SequenceNumber;
    }
}
