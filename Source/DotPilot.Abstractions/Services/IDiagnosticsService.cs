using DotPilot.Abstractions.Models;

namespace DotPilot.Abstractions.Services;

public interface IDiagnosticsService
{
    IReadOnlyList<DiagnosticInfo> CurrentDiagnostics { get; }
    bool IsBuildActive { get; }

    Task<IReadOnlyList<DiagnosticInfo>> GetDiagnosticsAsync(string filePath, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiagnosticInfo>> GetAllDiagnosticsAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<DiagnosticInfo> GetDiagnosticsForFile(string filePath);
    void InvalidateDocument(string filePath);
}
