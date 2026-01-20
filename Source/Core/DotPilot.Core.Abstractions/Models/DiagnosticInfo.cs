namespace DotPilot.Core.Abstractions.Models;

public sealed record DiagnosticInfo(
    string Id,
    string Message,
    DiagnosticSeverity Severity,
    string FilePath,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    string? ProjectName = null,
    string? OriginalLine = null);

public enum DiagnosticSeverity
{
    Hidden,
    Info,
    Warning,
    Error
}
