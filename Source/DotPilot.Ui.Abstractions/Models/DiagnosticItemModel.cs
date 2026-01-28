using DotPilot.Abstractions;
using DotPilot.Abstractions.Models;
using Material.Icons;

namespace DotPilot.Ui.Abstractions.Models;

public class DiagnosticItemModel : ObservableModel
{
    private bool _isVisible = true;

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

    public string SeverityColor => Severity switch
    {
        DiagnosticSeverity.Error => "#F14C4C",
        DiagnosticSeverity.Warning => "#CCA700",
        _ => "#3794FF"
    };

    public MaterialIconKind SeverityIcon => Severity switch
    {
        DiagnosticSeverity.Error => MaterialIconKind.AlertCircle,
        DiagnosticSeverity.Warning => MaterialIconKind.Alert,
        _ => MaterialIconKind.Information
    };

    public bool IsVisible
    {
        get => _isVisible;
        set => SetProperty(ref _isVisible, value);
    }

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
