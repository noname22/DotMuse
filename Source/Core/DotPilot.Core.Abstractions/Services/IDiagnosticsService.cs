using DotPilot.Core.Abstractions.Models;

namespace DotPilot.Core.Abstractions.Services;

public interface IDiagnosticsService
{
    IReadOnlyList<DiagnosticInfo> CurrentDiagnostics { get; }

    Task<IReadOnlyList<DiagnosticInfo>> GetDiagnosticsAsync(string filePath, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiagnosticInfo>> GetAllDiagnosticsAsync(CancellationToken cancellationToken = default);
    void InvalidateDocument(string filePath);

    event EventHandler<DiagnosticsChangedEventArgs>? DiagnosticsChanged;
}

public sealed class DiagnosticsChangedEventArgs(IReadOnlyList<DiagnosticInfo> diagnostics, string? filePath = null) : EventArgs
{
    public IReadOnlyList<DiagnosticInfo> Diagnostics { get; } = diagnostics;
    public string? FilePath { get; } = filePath;
}
